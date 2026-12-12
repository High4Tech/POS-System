# Main ORMA inventory filter layout

Remove the duplicate Low stock only checkbox; the existing Stock dropdown retains its Low stock option. Place the existing product-count/quantity summary at the right of the filter row instead of on a separate line. Keep horizontal scrolling for filters on narrower displays and wrap long summaries within 320 logical pixels.

Collapse the selection toolbar when no row is selected. Import feedback keeps its spacing only while a message is visible, removing empty space above the table. Bulk actions, filter logic, table/card padding and all database behavior remain unchanged.

The focused `--inventory-filters` UI mode verifies the absent checkbox, summary placement, Low stock/All results and compact table positioning. It reuses the existing setup and product view without running product-entry or other software workflows. Scope is the main installation only; no independent Retail build or distribution installer is produced.

## Verification and installation

- Focused published-file run: 8 assertions passed (5 inventory checks and 3 existing fixture/binding setup checks). The resulting inventory screenshot was visually inspected. No full desktop or backend suite was run, following the user's instruction to run full tests only on explicit request.
- The official Release build passed; the test harness built with zero warnings/errors. The existing ModelTools helper emitted its two EF1001 design-time warnings.
- Installed main `1.2.0-beta.16+g8583e28.aa1e23aa7276`, source `8583e28a7cd95a2819ea48dc4e397c6226ee2479`, using the official local build/update scripts after the user saved work and closed ORMA.
- All 439 installed files matched the published payload. All 439 prior-application archive files matched the preinstallation baseline. The existing ORMA desktop shortcut and updater-launched process (PID 25688 during verification) both target `D:\SupermarketPos\App\SupermarketPos.exe` with the ORMA icon.
- The actual data backup was verified, staged and restored through the application's restore service into an isolated temporary folder. No database migration or application data change was needed for this layout correction.
- Data backup: `D:\SupermarketPos\Backups\Before-update-20261212-090153603.zip`.
- Previous application: `D:\SupermarketPos\Backups\Previous-application-20261212-090153603.zip`.
- Executable SHA-256: `BC1AE60C03F5F7B5B362A520AC662FDCB38E152E3718F8683B79BA9642F33EFB`.
- Assembly SHA-256: `5233111492D162BC2094F56B1484148E95CD94AFC8492B1B8E37664A6B421CD3`.

Build metadata, focused test log/screenshot and installation/backup proofs are retained at `C:\Users\nas\AppData\Local\High4TechPosBuild\artifacts\windows\1.2.0-beta.16-main`. Tag `v1.2.0-beta.16` identifies the exact compiled application source; the focused test-mode refinement and this deployment record are a later engineering-only commit.
