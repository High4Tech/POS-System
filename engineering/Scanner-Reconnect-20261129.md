# Caption and scanner recovery

Extend the existing Windows/Android scanner and both Windows editions. Preserve saved scanner credentials, TLS pinning, store data and scan idempotency.

- Fix native caption initialization in `Common/WindowCaption.cs`; verify caption bounds/buttons on first render before resizing.
- Replace the single trusted-phone slot with independently persisted device sessions in `Scanning/ScannerSession.cs` and `Common/ScannerStorage.cs`. Migrate the existing protected trust record. Preserve workflow gating, bounded duplicate detection and serialized delivery.
- Add authenticated phone-initiated unpair in `MobileScannerHost.cs`. Desktop removes a selected phone without stopping the shared listener; the phone clears revoked pairing automatically when it next contacts the PC.
- Update `ScannerController`, its connection panel and English/Urdu text with a per-device list and consistent Connect/Disconnect/Unpair actions.
- Fix Android `Uploader`/`MainActivity` authentication recovery. Temporary network/access-token failures retain pairing; only explicit renewal rejection means unpaired. Never automatically replay an uncertain scan.
- Run receiver/reconnect/multiple-device tests, native-caption UI checks and Android tests/build. Build verified Windows Release payloads, update the closed main installation with backups, and refresh the previously requested separate Retail installer. Publish source and deliver the Android update needed for phone-side changes.

## Verified Windows result

- 11 focused scanner HTTPS/session tests passed. Covers two devices, independent epochs/renewal, timeout recovery, persistence, scoped/idempotent unpair, busy rejection, deduplication, TLS pinning and acknowledgment during credential rotation.
- 58 WPF caption/migration/device-list assertions passed against each edition's actual Release payload. Native minimize/maximize/close bounds were visible after first render without resizing, in English/Urdu at 100%/200% text sizes. Protected legacy pairing migrated and remained renewable; removing one device retained its peer.
- Fresh ORMA executable reached business setup without new diagnostic reports. Standalone Retail's final signed package passed 6 policy/hash/package assertions.
- Both payloads: `1.2.0-beta.9+g8ecb9ed.a07a56d28c0b`, source fingerprint `A07A56D28C0B032E4C51E8A752EDFA2DF0DBBF6A04BCBAE4B9AB23DEAE414244`. Embedded icon checks retained ORMA in Full and Wijgandu in Retail.
- Main installed with `Update-LocalDesktop.ps1` after the user's saved/closed confirmation. All 428 installed files matched the payload. The ORMA desktop shortcut targets `D:\SupermarketPos\App\SupermarketPos.exe`; the reopened installed process remained running without new diagnostics.
- Recovery pair: `Before-update-20261129-061440415.zip` (SHA256 `337BDAE7426477038D251B2026D3B1A3B8A296B5D8C5C5AF775AC5A91445FD9D`) and `Previous-application-20261129-061440415.zip` (`7ACC23946711CD4D4104DF1D6D1E8E32882B4FD90D1DEA8C05AEE870ED538D3F`). Data archive restore passed in isolated QA; all 428 previous binary files matched beta.8.

Hardware limits: no claim of camera or physical multi-phone Wi-Fi/USB/Bluetooth testing, or first render on another PC. Reconnection still uses the saved local address and selected adapter; DHCP address changes require updating the connection. Offline phones learn revocation on their next contact. The Retail installer remains unsigned testing output.
