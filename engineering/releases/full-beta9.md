ORMA 1.2.0-beta.9 fixes first-render Windows caption initialization and scanner reconnection.

- Recalculates the native caption after initial DPI/content layout; keeps Urdu mirroring inside the app.
- Supports multiple paired phones with independent credentials and scan epochs. Reconnecting, renewing or removing one phone preserves its peers.
- Migrates existing encrypted scanner pairing; preserves the pinned HTTPS identity.
- Lists phones with individual Unpair actions. Connect/Disconnect preserves pairing. A removed phone clears its pairing on its next contact.
- POS Scannar 1.9 renews expired access, preserves pairing on transient failures, and notifies Windows when unpairing. Update both Windows and Android.
- Preserves bounded duplicate detection, rejects busy scans without queuing, and never automatically replays uncertain delivery.

Verification: 11 focused HTTPS/session tests; 58 WPF caption/migration/device-list assertions in each Windows edition, covering English/Urdu and 100%/200% text sizes; fresh ORMA executable startup without new diagnostic reports. Physical camera, Wi-Fi/USB/Bluetooth devices and first render on another PC still require hardware verification. Saved-address discovery remains unchanged; reserve the PC address in the router for stable Wi-Fi reconnection.

ORMA's existing business setup and licensing policy are retained. This release publishes source and the Android test APK, not a new commercial Windows installer.
