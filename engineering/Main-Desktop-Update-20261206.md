# Main ORMA desktop update

Reuse the existing shared barcode, scanner, caption, financial and digital-service fixes. Build the full edition; retain its business onboarding, licensing, pharmacy and other business features.

1. Remove the Retail-only visibility/command guards for the existing password-question recovery form in `LoginViewModel`, `SettingsViewModel`, `LoginView` and `SettingsView`.
2. Add the same required recovery question/answer to new-owner creation in `OnboardingWindow`, using the existing `BusinessSetup` validation and atomic account creation. Existing stores set their question in Settings; no password or profile reset.
3. Add focused full-edition UI checks for recovery, owner creation, barcode input and preserved commercial activation/business fields; run existing backend and scanner/caption checks.
4. Publish a full-edition Release payload with `Build-LocalDesktop.ps1`, version `1.2.0-beta.11`. No new distribution installer or Retail rebuild is needed.
5. After confirmed saved work and app closure, use `Update-LocalDesktop.ps1` for `D:\SupermarketPos\App`; verify data/application backups, all installed hashes and the launched process/desktop shortcut. Version and push source to both existing repositories without changing the Retail signed release feed.

User confirmed work saved and ORMA closed on 2026-12-06. Recheck the process state immediately before updating.

## Release verification

- Full-edition payload: `1.2.0-beta.11+g33b4cce.c581b9cdd743`, Release, both Retail flags false. Application-source fingerprint: `C581B9CDD74384C6526DFC81FAB7F4908ECB6627577A768ABBC223D6D788ED5C`.
- 51 focused backend tests passed: recovery and lockout, onboarding validation, scanner pairing and barcode handling.
- 41 main-edition WPF assertions passed: new-owner question/answer validation, existing-owner configuration and password reset, sign-in visibility, 512-character barcode input and preserved full/commercial onboarding. English/Urdu at 100% and 200%; Urdu 200% screenshot visually inspected.
- 58 scanner/native-caption assertions passed. Actual published executable opened the full Business setup window on fresh isolated data with zero new diagnostic reports.
- UI harness compiled without warnings/errors. The Release application build had no errors; the existing ModelTools helper reports two EF1001 warnings for its SQLite design-time API use.
- Missing local SDK/package-cache files were restored using the official SHA512-verified .NET SDK 8.0.428 and original NuGet package versions/content hashes. No dependency upgrades or new application dependencies.
- Physical phone reconnection and real printer output were not exercised during this desktop-only update. Scanner 1.10 remains the compatible Android release; Retail's existing beta.10 installer/feed are unchanged.

Existing main-store owners must sign in and use **Settings → Set recovery question** to choose their own question and answer. The existing owner recovery-code fallback remains available. No question or answer is invented for existing accounts.

## Installed main desktop

Updated `D:/SupermarketPos/App` from beta.9 using `Update-LocalDesktop.ps1`. All 428 installed files match the tested beta.11 payload. The automatically launched process and existing ORMA desktop shortcut both resolve to `D:/SupermarketPos/App/SupermarketPos.exe`, with the ORMA icon and matching version. No new startup diagnostic reports.

- Executable SHA256: `E52BA0CCD3FEFD8233A9E385DDD260239A7D783BDED4445341082439FD1AE318`.
- Assembly SHA256: `C46F6598BCBA4E9AA39308A71237D6BBAE16C7D5604FF300F6EAA0D86F2367F6`.
- Data checkpoint: `D:/SupermarketPos/Backups/Before-update-20261206-084633585.zip`. Restored with the real application restore service into isolated QA storage; migration preserved all original columns/rows in 36 tables, and EF snapshot/SQLite integrity checks passed.
- Application checkpoint: `D:/SupermarketPos/Backups/Previous-application-20261206-084633585.zip`. Every one of its 428 files matches the hashes captured before installation.

No store database, passwords, recovery answers, protected drafts or backup archives are included in Git. No new full-edition distribution installer was generated.
