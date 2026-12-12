using System.Net.Http.Json;
using System.Text.Json;

namespace SupermarketPos.Infrastructure.Commercial;

public record PublisherOptions(string Api, string PublicKeyPem, bool Commercial, string Channel = "stable", int Major = 1, string? Support = null, DateTimeOffset? PublishedAt = null)
{
    public Uri Endpoint(string route)
    {
        if (!Uri.TryCreate(Api, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && !(uri.IsLoopback && !Commercial)))
            throw new CommercialException("License_ServicePending");
        return new Uri(uri.ToString().TrimEnd('/') + route);
    }
}
public sealed class LicenseClient(PublisherOptions options, ProtectedLocalStore storage, string device)
{
    private LicenseClaims? _current;
    private bool _loaded;
    public PublisherOptions Options => options;
    public string Device => device;
    public LicenseClaims? Current
    {
        get
        {
            if(!_loaded)
            {
                var saved = storage.Read("activation");
                _current = saved is null ? null : SignedDocuments.License(JsonSerializer.Deserialize<SignedEnvelope>(saved, SignedDocuments.Json)!, options.PublicKeyPem, device, options.Major);
                _loaded=true;
            }
            if(_current is{Kind:"trial"} trial&&trial.ExpiresAt<=DateTimeOffset.UtcNow)throw new CommercialException("License_Invalid");
            return _current;
        }
    }
    public SignedEnvelope? Certificate => storage.Read("activation") is { } saved ? JsonSerializer.Deserialize<SignedEnvelope>(saved, SignedDocuments.Json) : null;
    public void Import(string json)
    {
        if (json.Length > 64_000) throw new CommercialException("License_Invalid");
        SignedEnvelope envelope;
        try{envelope=JsonSerializer.Deserialize<SignedEnvelope>(json,SignedDocuments.Json)??throw new CommercialException("License_Invalid");}
        catch(JsonException error){throw new CommercialException("License_Invalid",error);}
        var claims = SignedDocuments.License(envelope, options.PublicKeyPem, device, options.Major);
        if(claims.Schema==2&&envelope!=Certificate)
        {
            var pending=storage.Read("activation-request") is{} request?JsonSerializer.Deserialize<PendingActivation>(request,SignedDocuments.Json):null;
            if(pending is null||claims.Challenge!=pending.Nonce||claims.LicenseReference!=pending.Reference)throw new CommercialException("License_ChallengeMismatch");
        }
        storage.Write("activation", JsonSerializer.Serialize(envelope, SignedDocuments.Json));
        _current=claims;_loaded=true;
        storage.Delete("activation-request");
    }
    public static void ValidateActivationInput(string key,string label)
    {
        if(!System.Text.RegularExpressions.Regex.IsMatch(key.Trim(),"^POS-[a-fA-F0-9]{48}$"))throw new CommercialException("Validation_LicenseKey");
        if(string.IsNullOrWhiteSpace(label)||label.Length>100||label.Any(char.IsControl))throw new CommercialException("Validation_DeviceLabel");
    }
    public string OfflineRequest(string key, string label)
    {
        ValidateActivationInput(key,label);
        var nonce=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var reference=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key.Trim()))).ToLowerInvariant();
        storage.Write("activation-request",JsonSerializer.Serialize(new PendingActivation(nonce,reference),SignedDocuments.Json));
        return JsonSerializer.Serialize(new { schema = 2, product = SignedDocuments.Product, key = key.Trim(), device, label = label.Trim(), nonce }, SignedDocuments.Json);
    }
    public async Task ActivateAsync(string key, string label, CancellationToken ct = default)
    {
        ValidateActivationInput(key,label);
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize=65536 };
        using var response = await http.PostAsync(options.Endpoint("/v1/activate"),new StringContent(OfflineRequest(key,label),System.Text.Encoding.UTF8,"application/json"),ct);
        if (!response.IsSuccessStatusCode) throw new CommercialException("License_ActivationFailed");
        var json = await response.Content.ReadAsStringAsync(ct);
        Import(json);
    }
    public async Task RequestTransferAsync(CancellationToken ct = default)
    {
        var certificate = Certificate ?? throw new CommercialException("License_Invalid");
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        using var response = await http.PostAsJsonAsync(options.Endpoint("/v1/transfer-request"), new { certificate }, ct);
        if (!response.IsSuccessStatusCode) throw new CommercialException("License_ActivationFailed");
    }
    public bool Allows(string module)
    {
        if(!options.Commercial)return true;
        try{return Current?.Allows(module)==true;}catch(CommercialException){return false;}
    }
    private sealed record PendingActivation(string Nonce,string Reference);
}
