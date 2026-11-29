POS Scannar 1.9 — testing APK for ORMA and Wijgandu Retail.

- Multiple phones work with the updated Windows receiver; reconnection/access renewal preserves pairing.
- Unpair on the phone notifies the PC. Unpair on the PC clears the phone's pairing on its next contact. Disconnect retains pairing.
- Single Scan is the default. The chosen Single/Continuous mode is saved.
- Uncertain scans are never automatically replayed; check the cart before rescanning.

Install Windows 1.2.0-beta.9 alongside this companion update. Existing phone apps were not modified during verification.

Important installation compatibility: this test APK's signing certificate differs from the earlier 1.8 test APK. Android requires a one-time uninstall/fresh installation and pairing again for that older test app. First unpair that phone from the updated POS while the old phone app is connected. PC business data stays intact. Ordinary later reconnection keeps pairing. Preserving old phone data through an in-place update requires the original signing key, which was not found; an APK cannot recover its private signing key.

Verification: 11 JVM tests passed; Android build and lint completed with 0 errors and 16 nonfatal warnings; package/version/API levels and APK v2 signature verified. No physical camera or multi-phone transport testing is claimed.

APK SHA256: 1E26E9C15C6140CD8D257C881B7F23C48AC53D06FFE144146019AE8E23115514.
