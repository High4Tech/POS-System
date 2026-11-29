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

## Android and publication

- Android `:app:testDebugUnitTest :app:assembleDebug :app:lintDebug` completed successfully. All 11 JVM tests passed, including three new renewal/revocation tests. Lint reported 0 errors and 16 nonfatal warnings (dependency/platform/UI advisories and the intentional pinned-certificate trust manager). Warnings were retained rather than suppressed.
- User's additional request: Single Scan is the default, with matching initial button/armed state. The existing settings store retains an explicit scan-mode choice.
- APK: `POS-Scannar-1.9-fresh-install.apk`, 13,373,952 bytes, package `com.techstore.pos.scanner`, version 1.9/code 11, min SDK 24/target 34. SHA256 `1E26E9C15C6140CD8D257C881B7F23C48AC53D06FFE144146019AE8E23115514`. APK v2 signature verified.
- Signing certificate SHA256: `16964982948376D96044CAB8E133ACB872D33D1D5B261AC8D70A8D205D004C5F`. Earlier 1.8 test APK uses `117BAC0B9236A28AA812E2AA2FFD479F8BEF272B204D417540F8B6C052F1FEE0`. Original signing key was not located. The delivered artifact needs a one-time fresh installation over that older test app; it cannot preserve phone data through an in-place update. No physical phone was attached, installed, unpaired or reset.
- Main Windows source/tag `v1.2.0-beta.9` is at `e1b83d8d4dc9c297a522486dcc2d77083b4153b6`; Retail `retail-v1.2.0-beta.9` at `41adc0264bd2a5d87df8c51fe06d05d5b409e840`. Retail tree differs only in README and retains both prior Retail and main parents. Both release assets' GitHub digests matched local installer/package hashes; the public signed update feed passed 7 actual Retail assertions.
- Removed only the verified obsolete Retail beta.8 stage and root installer after checking package contents, links, active processes, prior source tags and beta.9 remote recovery: 746,272,095 bytes reclaimed. Store data and matching recovery backups remain intact.
