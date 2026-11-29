# ORMA Retail update

Extend the current application and preserve both editions' identities and existing data.

1. Scanner: add a saved app-install identifier and existing-pairing proof to Android pairing/renewal and the encrypted Windows trust record. Reject repeat pairing with an Already paired response and warning beep; never deduplicate different phones just because their model names match. Cover duplicate/restart/legacy credential binding and peer isolation.
2. Retail recovery: reuse the existing owner recovery service, password hashing, lockout counters, forms and recovery-code fallback. Add nullable question/answer-hash storage with an additive migration. Add question setup during Retail onboarding and authenticated Settings; Forgot password resets only after the saved answer is verified. Keep this UI out of Full/ORMA.
3. Retail update: preserve WijganduRetailApp identity and separate data folder; apply the newly requested ORMA name/icon. Produce a one-click offline update installer and signed package; verify a prior-version installation upgraded in an isolated custom install folder and that store data remains untouched. Preserve backups and avoid interrupting pending sales/purchases.
4. Android updates: keep the current 1.9 package identity and signing certificate, increment its version, and pin/verify the signer in the build workflow. Protect a local backup of this known signing key outside Git. Verify the new APK can replace 1.9 without uninstalling; never access unrelated project keys.
5. Run focused backend/WPF/Android checks, verify edition branding and package/feed hashes, publish both source histories and share the Retail update installer plus scanner APK. No new Full/ORMA installer.

Latest user instruction: Retail display name and logo now ORMA. Preserve WijganduRetailApp package identity, Wijgandu.exe and WijganduRetail data directory for upgrades. Product barcode limit matches scanner input (512); SQLite TEXT storage needs no destructive column rebuild.
