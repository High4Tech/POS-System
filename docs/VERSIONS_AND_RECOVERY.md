# Source versions and recovery

Main source: [High4Tech/POS-System](https://github.com/High4Tech/POS-System). Standalone Retail distribution: [High4Tech/pos_backup](https://github.com/High4Tech/pos_backup), using the shared source with the documented standalone build flag.

## Source history

- `source-baseline`: oldest source tree available locally.
- `checkpoint-before-ui-restoration-20261121` and `checkpoint-before-business-modules-20261125`: recovered source checkpoints. Files absent from a captured checkpoint were carried forward from beta.5; these are not claimed to reconstruct every earlier binary exactly.
- `v1.1.0-beta.5`, `v1.1.0-beta.6`: earlier Windows source milestones.
- `v1.2.0-beta.1`, `.2`, `.3`, `.6`: maintained retail/digital-service and Wijgandu milestones.
- `v1.2.0-beta.7`: source used for the verified direct-digital checkout and recipient history release; build source commit `d378eb8ee5be51fb25cd452c8f0b80b477f1cb6c`.
- `v1.2.0-beta.8` / `retail-v1.2.0-beta.8`: ORMA main branding and shared financial completion. Main payload source `bdb9d53e374d6f5dd54a2d89da1fa62fd3c8f4aa`; clean standalone Retail payload source `0064d12f27fdd63983b892a59d1dc4dde5acfa9d`. Both have application-source fingerprint `24E9DF233092539BE76F445A1B84383467EA4407570541A086B73B16A9E72F5E`; edition flags and icons differ deliberately. Schema 15 requires a matching pre-update backup when returning to older code.
- `v1.2.0-beta.11`: main ORMA desktop receives the shared Retail fixes and security-question recovery while retaining full business onboarding, licensing and other business types. See [main update verification](../engineering/Main-Desktop-Update-20261206.md) for installed hashes and verified data/application checkpoints. Schema 16 requires a matching pre-update backup when returning to earlier code. Retail's beta.10 signed installer/feed remain unchanged.
- `v1.2.0-beta.12`: main ORMA moves to self-contained .NET 10, flat neutral styling, shared menus and content-aware tables with fixed actions. Adds administrator purchase/stock/cashier reports and posted-return documents; repairs local restore validation for the current schema. See [main usability verification](../engineering/Main-Usability-20261209.md). Database schema remains 16; Retail's separate signed installer/feed are unchanged. Cloud backup and production licensing/FBR remain deferred.
- `v1.2.0-beta.13`: main ORMA restores the established dashboard/category/payment/status colors over neutral surfaces, caps app-control/container corners at 2 px and adds blue-accented tables with flat scrollbars. Existing runtime, reports, schema and table behavior remain. See [visual update verification](../engineering/Main-Visual-20261210.md). The separate Retail release/feed are unchanged.

Use Git commits/tags for source versions, rather than copying whole app/runtime folders into the repository. Keep the working tree clean before switching versions.

## Early compiled versions

Many November 17–21 copies have no exact source snapshot and reused an upstream version string despite local modifications. Their original compiled bytes must not be described as exact-source tags. A dedicated GitHub release archive preserves those app versions with content hashes and a per-version file manifest. Repeated runtime files are stored once; business databases and protected customer/store data are excluded.

`engineering/Archive-DesktopVersions.ps1` creates and verifies this archive. `engineering/Restore-DesktopVersion.ps1` restores an exact version ID into a new directory and verifies every restored file. It never launches an old app or writes into the live store directory. The archive manifest lists all available version IDs.

The [historical version catalog](LEGACY_DESKTOP_VERSIONS.md) lists all 47 preserved copies and their restore IDs. Its 229,372,017-byte archive replaces 12,588,719,082 bytes of repeated local application files. The seven historical data-only backup folders are retained separately.

Cleanup completed on 28 November 2026 after GitHub's asset digest and three real restoration checks passed. Post-cleanup hashes confirmed the live app/recovery pair and all 15 historical business-backup files were unchanged. The [catalog](LEGACY_DESKTOP_VERSIONS.md#cleanup-verified-on-28-november-2026) records the removal totals and retained recovery pair.

Download the archive from the repository's versioned releases, then restore a selected copy:

```powershell
./engineering/Restore-DesktopVersion.ps1 -Archive '<downloaded archive.zip>' -VersionId 'App-before-20261117-135516' -Destination '<new empty directory>'
```

An old app must use a matching database backup; do not launch an obsolete executable against the current live database. Business data backups stay local and are not pushed to either repository. Keep the latest verified data/application recovery pair beside the live app.

Local cleanup is permitted only after the remote archive digest matches its local SHA256, restore checks pass, and each removal target is verified to remain inside the intended POS directory. Live `App`, database, managed media, protected drafts, scanner data and business backup files are retained. In mixed historical backup folders, only manifest-listed application files are removed; their business data remains local.

Run `pwsh -File ./engineering/Test-DesktopVersionRecovery.ps1` with PowerShell 7.2+ to check archive deduplication, exact restore, rejection of an invalid verification receipt, and preservation of the live app, database and newest recovery ZIP. It uses and removes its own temporary test directory. The process guard requires normal host CIM access; restricted sandboxes may block that check.

For future updates, commit/tag the source before publishing and use the existing desktop update script. Do not create new full `App-before-*` runtime folders. Keep one verified local application/data recovery pair; preserve older code as Git versions and archive any binary-only history before pruning redundant app copies. Business-data backup retention is separate from application-version cleanup.

## Verified beta.8 delivery

The main desktop installation is ORMA beta.8 at the existing `D:/SupermarketPos/App`; the desktop shortcut is ORMA. Its latest paired recovery files are `Backups/Before-update-20261128-171318828.zip` and `Backups/Previous-application-20261128-171318828.zip`. The data archive passed a real restore, and all 428 previous-application files matched their verified beta.7 payload.

The separate shareable installer is `D:/Retail POS/Wijgandu-Retail-1.2.0-beta.8-Setup.exe`, also available in the [Retail beta.8 release](https://github.com/High4Tech/pos_backup/releases/tag/retail-v1.2.0-beta.8). Its installer, signed metadata and full update package have matching GitHub/local SHA256 values. The previous beta.7 installer remains preserved in its own release; obsolete local Retail build folders were removed. See the [deployment evidence](../engineering/ORMA-Retail-20261128.md#deployment-completed).
