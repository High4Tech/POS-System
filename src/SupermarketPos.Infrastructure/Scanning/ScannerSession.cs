using System.Security.Cryptography;

namespace SupermarketPos.Infrastructure.Scanning;

public enum ScanMode { Idle, Scanning, Unknown, ProductEntry, Checkout, Away, ProductCapture, Purchasing, Receiving }

public sealed record ScanRequest(Guid EventId, string? Barcode, Guid Epoch, string? Format, int Version = 1,
    string? Symbology = null, SupermarketPos.Domain.Common.Gs1Barcode? Gs1 = null);
public sealed record ScanOutcome(string Outcome, string? Product = null, decimal? RemainingStock = null);
public sealed record ScannerReply(string State, Guid Epoch, string Register, string? Outcome = null, string? Product = null,
    Guid? EventId = null, bool Received = false, decimal? RemainingStock = null);
public sealed record ScannerPairing(string Code, DateTimeOffset ExpiresAt);
public sealed record ScannerAuthorization(string Token, string? RefreshToken, DateTimeOffset ExpiresAt, ScannerReply Scanner);
public sealed record ScannerTrust(string DeviceName, byte[] RefreshHash, byte[] AccessHash, DateTimeOffset ExpiresAt,
    Guid DeviceId = default, Guid ClientId = default);
public sealed record ScannerDevice(Guid DeviceId, string Name, bool Connected);
public sealed class ScannerAlreadyPairedException : Exception { }

public interface IScannerTrustStore
{
    IReadOnlyList<ScannerTrust> LoadAll();
    void SaveAll(IReadOnlyList<ScannerTrust> trusted);
}

public interface IScannerIdentityStore
{
    byte[]? LoadCertificate();
    void SaveCertificate(byte[] pfx);
}

public sealed class ScannerSession
{
    private static readonly TimeSpan HeartbeatTimeout = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan DefaultDuration = TimeSpan.FromHours(24);
    private readonly object _sync = new();
    private readonly TimeProvider _clock;
    private readonly IScannerTrustStore? _store;
    private readonly TimeSpan _duration;
    private readonly SemaphoreSlim _delivery = new(1);
    private readonly Dictionary<(Guid Device, Guid Event), ScanOutcome> _handled = new();
    private readonly Queue<(Guid Device, Guid Event)> _order = new();
    private readonly List<DeviceSession> _devices = new();
    private ScannerPairing? _pairing;
    private ScanMode _mode;
    private string _register = "POS";
    private long _duplicatePairings;
    public long DuplicatePairings { get { lock (_sync) return _duplicatePairings; } }

    private sealed class DeviceSession(ScannerTrust trust)
    {
        public ScannerTrust Trust = trust;
        public DateTimeOffset LastSeen;
        public Guid Epoch = Guid.NewGuid();
    }

    public ScannerSession(TimeProvider? clock = null, IScannerTrustStore? store = null, TimeSpan? duration = null)
    {
        _clock = clock ?? TimeProvider.System;
        _store = store;
        _duration = duration ?? DefaultDuration;
        if (_duration <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(duration));
        foreach (var trust in store?.LoadAll() ?? Array.Empty<ScannerTrust>())
            _devices.Add(new(trust.DeviceId == Guid.Empty ? trust with { DeviceId = Guid.NewGuid() } : trust));
        if (_devices.Count > 0) Persist(_devices.Select(device => device.Trust).ToArray());
    }

    public (bool Paired, bool Connected, ScanMode Mode) Status
    {
        get
        {
            lock (_sync)
                return (_devices.Count > 0, _devices.Any(IsConnected), _mode);
        }
    }

    public string? DeviceName
    {
        get { lock (_sync) return _devices.Count == 0 ? null : string.Join(", ", _devices.Select(device => device.Trust.DeviceName)); }
    }

    public IReadOnlyList<ScannerDevice> Devices
    {
        get { lock (_sync) return _devices.Select(device => new ScannerDevice(device.Trust.DeviceId, device.Trust.DeviceName, IsConnected(device))).ToArray(); }
    }

    public bool HasPendingPairing
    {
        get { lock (_sync) return _pairing is { } pairing && pairing.ExpiresAt > _clock.GetUtcNow(); }
    }

    public void SetWorkflow(ScanMode mode, string register)
    {
        lock (_sync)
        {
            _register = register;
            if (_mode == mode) return;
            _mode = mode;
            foreach (var device in _devices) device.Epoch = Guid.NewGuid();
        }
    }

    public ScannerPairing CreatePairing()
    {
        lock (_sync)
        {
            return _pairing = new ScannerPairing(NewSecret(24), _clock.GetUtcNow().AddMinutes(5));
        }
    }

    // Kept for in-process callers of the existing pairing API.
    public (string Token, ScannerReply State)? Pair(string? code)
    {
        var result = PairTrusted(code, null);
        return result is null ? null : (result.Token, result.Scanner);
    }

    public ScannerAuthorization? PairTrusted(string? code, string? deviceName, Guid clientId = default, string? existingCredential = null)
    {
        lock (_sync)
        {
            if (_pairing is null || _clock.GetUtcNow() >= _pairing.ExpiresAt ||
                !ExactSecret(_pairing.Code, code)) return null;

            var existing = _devices.FirstOrDefault(device =>
                clientId != Guid.Empty && device.Trust.ClientId == clientId ||
                Matches(device.Trust.RefreshHash, existingCredential) || Matches(device.Trust.AccessHash, existingCredential));
            if (existing is not null)
            {
                BindClient(existing, clientId);
                _duplicatePairings++;
                throw new ScannerAlreadyPairedException();
            }

            var name = new string((deviceName ?? "").Where(ch => !char.IsControl(ch)).Take(60).ToArray()).Trim();
            var refresh = NewSecret(32);
            var device = new DeviceSession(new(name.Length == 0 ? "Android" : name, Hash(refresh), Array.Empty<byte>(), default, Guid.NewGuid(), clientId));
            var result = Authorize(device, refresh);
            _pairing = null;
            return result;
        }
    }

    public ScannerAuthorization? Renew(string? refreshCredential, Guid clientId = default)
    {
        lock (_sync)
        {
            var device = _devices.FirstOrDefault(device => Matches(device.Trust.RefreshHash, refreshCredential));
            if (device is null) return null;
            BindClient(device, clientId);
            return Authorize(device, null);
        }
    }

    private void BindClient(DeviceSession device, Guid clientId)
    {
        if (clientId == Guid.Empty || device.Trust.ClientId == clientId) return;
        if (_devices.Any(other => other != device && other.Trust.ClientId == clientId))
            throw new ScannerAlreadyPairedException();
        var trust = device.Trust with { ClientId = clientId };
        Persist(_devices.Select(other => other == device ? trust : other.Trust).ToArray());
        device.Trust = trust;
    }

    public void Forget()
    {
        lock (_sync)
        {
            Persist(Array.Empty<ScannerTrust>());
            _devices.Clear();
            _pairing = null;
            _handled.Clear();
            _order.Clear();
        }
    }

    public bool Unpair(Guid deviceId)
    {
        lock (_sync)
        {
            var device = _devices.FirstOrDefault(item => item.Trust.DeviceId == deviceId);
            if (device is null) return false;
            Persist(_devices.Where(item => item != device).Select(item => item.Trust).ToArray());
            _devices.Remove(device);
            return true;
        }
    }

    public void UnpairCredential(string? credential)
    {
        lock (_sync)
        {
            var device = _devices.FirstOrDefault(item => Matches(item.Trust.RefreshHash, credential) || Matches(item.Trust.AccessHash, credential));
            if (device is not null) Unpair(device.Trust.DeviceId);
        }
    }

    public void Disconnect()
    {
        lock (_sync)
        {
            _pairing = null;
            foreach (var device in _devices)
            {
                device.LastSeen = default;
                device.Epoch = Guid.NewGuid();
            }
        }
    }

    public ScannerReply? Ping(string? credential)
    {
        lock (_sync)
        {
            var device = Authorized(credential);
            if (device is null) return null;
            MarkSeen(device);
            return Reply(device);
        }
    }

    public bool CanApply(Guid epoch)
    {
        lock (_sync)
            return IsAccepting(_mode) && _devices.Any(device => device.Trust.ExpiresAt > _clock.GetUtcNow() && device.Epoch == epoch);
    }

    public async Task<ScannerReply?> ReceiveAsync(string? credential, ScanRequest request,
        Func<ScanRequest, CancellationToken, Task<ScanOutcome>> dispatch, CancellationToken ct = default)
    {
        DeviceSession device;
        lock (_sync)
        {
            if (Authorized(credential) is not { } authorized) return null;
            device = authorized;
            MarkSeen(device);
            if (_handled.TryGetValue((device.Trust.DeviceId, request.EventId), out var prior)) return Reply(device, prior);
            if (!IsAccepting(_mode) || device.Epoch != request.Epoch) return Reply(device, new ScanOutcome("paused"));
            if (!_delivery.Wait(0)) return Reply(device, new ScanOutcome("busy"));
        }

        try
        {
            var outcome = await dispatch(request, ct);
            lock (_sync)
            {
                // A token can renew while this already accepted scan is being applied.
                if (!_devices.Contains(device)) return null;
                var key = (device.Trust.DeviceId, request.EventId);
                _handled[key] = outcome;
                _order.Enqueue(key);
                if (_order.Count > 512) _handled.Remove(_order.Dequeue());
                return Reply(device, outcome);
            }
        }
        finally
        {
            _delivery.Release();
        }
    }

    private ScannerAuthorization Authorize(DeviceSession device, string? refresh)
    {
        var access = NewSecret(32);
        var expires = _clock.GetUtcNow() + _duration;
        var trust = device.Trust with { AccessHash = Hash(access), ExpiresAt = expires };
        Persist(_devices.Where(item => item != device).Select(item => item.Trust).Append(trust).ToArray());
        device.Trust = trust;
        if (!_devices.Contains(device)) _devices.Add(device);
        MarkSeen(device);
        return new ScannerAuthorization(access, refresh, expires, Reply(device));
    }

    private void MarkSeen(DeviceSession device)
    {
        var now = _clock.GetUtcNow();
        if (device.LastSeen == default || now - device.LastSeen >= HeartbeatTimeout) device.Epoch = Guid.NewGuid();
        device.LastSeen = now;
    }

    private bool IsConnected(DeviceSession device) => device.LastSeen > _clock.GetUtcNow() - HeartbeatTimeout && device.Trust.ExpiresAt > _clock.GetUtcNow();

    private DeviceSession? Authorized(string? credential) =>
        _devices.FirstOrDefault(device => device.Trust.ExpiresAt > _clock.GetUtcNow() && Matches(device.Trust.AccessHash, credential));

    private void Persist(IReadOnlyList<ScannerTrust> trusted) => _store?.SaveAll(trusted);

    private static bool IsAccepting(ScanMode mode) => mode is ScanMode.Scanning or ScanMode.ProductCapture or ScanMode.Purchasing;

    private ScannerReply Reply(DeviceSession device, ScanOutcome? outcome = null) =>
        new(_mode switch
        {
            ScanMode.Scanning => "scanning",
            ScanMode.Purchasing => "purchasing",
            ScanMode.ProductCapture => "product_capture",
            ScanMode.Receiving => "receiving",
            ScanMode.Unknown => "unknown",
            ScanMode.ProductEntry => "product_entry",
            ScanMode.Checkout => "checkout",
            ScanMode.Away => "away",
            _ => "idle"
        }, device.Epoch, _register, outcome?.Outcome, outcome?.Product, RemainingStock: outcome?.RemainingStock);

    private static string NewSecret(int count) => Convert.ToHexString(RandomNumberGenerator.GetBytes(count));

    private static byte[] Hash(string value) => SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(value));

    private static bool Matches(byte[] expected, string? offered) =>
        offered?.Length == 64 && offered.All(char.IsAsciiHexDigit) &&
        CryptographicOperations.FixedTimeEquals(expected, Hash(offered));

    private static bool ExactSecret(string expected, string? offered) =>
        offered?.Length == expected.Length && offered.All(char.IsAsciiHexDigit) &&
        CryptographicOperations.FixedTimeEquals(Hash(expected), Hash(offered));
}
