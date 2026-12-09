# Main ORMA usability and supported-runtime update

Scope confirmed: main ORMA only. Include the supported-runtime upgrade, remaining report/document gaps, neutral accessible theme, consistent menus/popups, position-aware money alignment, fixed action columns and content-aware first-use table widths. Preserve sales, purchase/scanner workflows, business types and local data. No cloud implementation, licensing/FBR deployment or distribution installer.

Implementation plan:

1. Update existing project target frameworks and matching Microsoft packages to supported .NET 10 LTS. Use a verified official SDK outside the source checkout; keep builds CPU-capped. Review EF model compatibility against a restored store backup.
2. Update `Resources/Theme.xaml`, `Resources/DataEntry.xaml` and the few view-local effects/metric fills: neutral solid backgrounds, legible text/control contrast, blue interaction accents, flat borders instead of shadows. Theme ContextMenu/MenuItem and other uncovered in-app controls; preserve native OS file/print dialogs and window controls.
3. Extend `Common/TableLayout.cs` and shared table styles: keep action columns last and non-draggable, align money to the table except when trailing beside actions, size first-use columns to content within available width and preserve deliberate user layouts. Wrap long data rather than crop it; permit accessible overflow when minimum readable widths physically cannot fit at narrow/200% displays.
4. Reuse Reports, current ledger/entities and document rendering for purchase-period, current inventory valuation/movement and cashier summaries; gate costs to administrators, preserve unknown costs and distinguish cash received from revenue. Add local posted-return receipt/PDF from the immutable original return record, with no FBR certification/credit-note claim.
5. Add focused UI/contrast/column/keyboard checks and report arithmetic/document tests. Run backend regressions, English/Urdu 100/200% UI checks and published executable startup. Measure idle/search performance; no claim of physical low-end-PC or printer acceptance without hardware.
6. Build a full Release payload using `Build-LocalDesktop.ps1`; obtain current saved-work/closure confirmation before `Update-LocalDesktop.ps1`. Verify data/application backups, restored-copy upgrade, every installed hash, launched process and desktop shortcut. Version source in the main repository; keep the separate Retail repository/installer/feed unchanged for this main-only task.

Deferred cloud design is recorded in `docs/DEFERRED_CLOUD_BACKUP.md` and is not part of this change.

## Implementation and checks

- Supported toolchain: official SHA512-verified SDK 10.0.405; .NET/EF Core/Microsoft hosting libraries 10.0.16, pinned references and `global.json`. The app remains self-contained and the full edition; no separate Retail release is being changed.
- Shared surfaces are neutral solid fills. Blue is reserved for interaction/selection, with semantic error text retained. Decorative DropShadowEffect resources were removed; viewport fitting samples at most 32 realized rows and does not poll/render the full catalog.
- Table action columns are pinned after WPF completes its reorder transaction. Saved user widths/orders remain; Fit columns returns to bounded content-aware viewport sizing. Long data wraps; extreme narrow/zoomed views may require overflow rather than unreadable text.
- Business reports provide receiving-period purchases, current stock recorded-cost valuation, stock movement and cashier summaries, with administrator checks at the service boundary. Unknown costs stay unknown; current stock is not presented as historical/FIFO valuation. Receiving payments and subsequent settlements are distinguished. Posted-return receipts reuse saved line amounts/profile and existing preview/print/PDF controls.
- Full backend regression on .NET 10: 268 passed, zero skipped. After adding a batch/device valuation case, all six focused business-report tests passed; the case confirms recorded costs are used instead of later product prices.
- Full regression exposed a pre-existing local restore compatibility cap at an older schema. Restore now accepts only known application migration IDs; tests cover restoration of the current schema and rejection of an unknown future schema, while preserving path-traversal protection. This is a correction to existing local backup, not cloud implementation.
- UI verification caught and corrected enlarged Urdu customer-panel sizing and default tab-header text overriding selected-state colors. Final published-payload verification must pass before installation.
- The onboarding maximize test used the primary monitor's work area even when Windows opened the window on another monitor. It now waits for the native resize and compares physical window bounds with that window's actual monitor; the application was not changed to fit a faulty primary-monitor assumption.
- User confirmed saved work and ORMA closure on 2026-12-09. Captured all 428 beta.11 installation hashes and the existing ORMA desktop shortcut before replacement.

Physical phone/printer operation and a dedicated low-end-PC benchmark are not established by these automated desktop tests. Cloud backup, licensing/FBR deployment and a main distribution installer remain outside this update.

## Published payload verification

- Full-edition Release: `1.2.0-beta.12+gd7c6bcc.91d9f731ec05`; application-source fingerprint `91D9F731EC05B1B44E900B821C6AF8E0B08525409AF930B80297291A5DEA034B`. Runtime includes .NET/WindowsDesktop/ASP.NET 10.0.16 and preserves the main store path. Source-manifest hashes were rechecked after the final test-only harness corrections.
- Published-payload UI checks passed: 37 neutral-theme/table/report assertions, 269 digital-service/keyboard assertions, 41 main recovery/compatibility assertions and 58 scanner/native-caption assertions. English/Urdu layouts were exercised at 100% and 200%; selected report-tab styling was inspected visually.
- The monitor-aware onboarding/settings/shortcut prelude passed. Isolated performance run: 10,068 reference medicines, 101 store fixture products, two logical processors allowed to the harness. Initial catalog import 9.47 s; first query 774 ms, subsequent queries 18–113 ms; register data load 290 ms and first render 823 ms; one known scan/cart render 351 ms. Inventory filter/render samples were 661–1,089 ms. These are local measurements with the existing harness, not a before/after comparison or a low-end-PC guarantee.
- Actual self-contained executable opened the full edition's Business setup window on fresh isolated data with zero new diagnostic reports. UI harness rebuilt with zero warnings/errors.

Executable SHA256: `88EA75AEFC10A1524ECB4DCA1529DA245E9BC85C927955DF71217BE1302261A9`.

Assembly SHA256: `B1210581CF22C83A784D3071D9766AF0C55C0C4D03FA38B1C7668BF13DF202B0`.

## Main desktop installed and recovered-copy verified

Updated `D:/SupermarketPos/App` from beta.11 with `Update-LocalDesktop.ps1` after the user's saved-work/closure confirmation. Every one of the 439 installed files matches the tested payload. The automatically launched process and the existing ORMA desktop shortcut both resolve to `D:/SupermarketPos/App/SupermarketPos.exe`; shortcut icon matches `App/Assets/app.ico`. Process priority is Normal, with the build-only two-core environment limit cleared before launch. No new startup diagnostic reports were generated.

- Data checkpoint: `D:/SupermarketPos/Backups/Before-update-20261209-100052692.zip`. Real restore through the application's restore service passed. Migration of the isolated restored copy preserved all original columns and rows across 36 tables; EF snapshot and SQLite integrity passed.
- Application checkpoint: `D:/SupermarketPos/Backups/Previous-application-20261209-100052692.zip`. All 428 archived files match the hashes captured before installation.
- Installed-app idle sample: 0.26% of total machine CPU over 5.02 seconds on 12 logical processors, approximately 201 MiB working set at the current screen. This is not a sustained-load or whole-PC measurement.
- Separate Retail repository remains at `185610bf300d5974541a168e0a99adf6df2ba035`; its beta.10 installer/feed were not rebuilt or published. No main distribution installer was generated. Business data, protected drafts, backup archives and verification data remain outside Git.
