# Main ORMA color and rectangular UI correction

Preserve beta.12's runtime, reports, data and table behavior. Restore the existing blue brand gradient, green/blue payment actions, colored categories and dashboard/status accents while retaining neutral grey canvas and shadow-free surfaces.

1. Update shared `Theme.xaml` and `DataEntry.xaml`, dashboard/catalog/status callers and local/programmatic container corners. Cap app container/control radii at 2 px; preserve radio/check indicators and native Windows chrome.
2. Restyle shared tables with restrained blue headers, subtle alternating rows, blue hover/selection/focus, lighter separators and flat scrollbars. Preserve column resizing/reordering rules, row details, editing, keyboard navigation and virtualization.
3. Extend existing usability checks for restored color/contrast, rectangular corners, table states and screenshots in English/Urdu at 100/200%. Build a main-only Release using the existing script; install only after current saved-work/closure confirmation, then verify backups, all installed hashes and the launched shortcut/process. No Retail installer or cloud/licensing/FBR work.

## Verified payload

- Main-only Release `1.2.0-beta.13+g02477be.0f57b8465152`, source fingerprint `0F57B8465152D1B42C62471EE332D1F2162DA1AF3D00E855C46893718765E0E6`. Application-source hashes rechecked against the published manifest. The existing .NET 10 runtime, database schema, business rules and reports are unchanged.
- 57 theme/table/report assertions passed, including blue brand-gradient and restored semantic colors, stock-label and scrollbar contrast, 2 px rendered corners, alternating rows, custom scrollbar behavior, table fitting, fixed actions and money alignment. Dashboard and report screenshots inspected; English/Urdu at 100/200% exercised.
- 269 existing digital-service/keyboard assertions passed against the actual Release payload. The actual executable opened full Business setup on fresh isolated data, with no new diagnostics. No backend logic changed; the beta.12 backend suite was not unnecessarily repeated.
- UI harness built with zero warnings/errors. Release build had no errors; the unchanged ModelTools helper reports its two existing EF1001 design-time API warnings. Build processor count stayed capped at two; only owned build/helper processes were given Normal priority to avoid starvation.
- User confirmed saved work and ORMA closure before installation. No distribution installer, Retail update or cloud/licensing/FBR work is included.

Executable SHA256: `6C485E3909D2BBF91155F57329708977AF07127C26B97D9AC2C1F492670282D0`.

Assembly SHA256: `B2A719076E1EBF1261A89E6C7291B049593D7DE4CC22FE2E4A85D7595B7E34BB`.

Physical printer and phone hardware were not retested for this visual-only change. Automated contrast checks cover the listed shared surfaces and states, not a complete application-wide WCAG certification.

## Installed main desktop

Updated `D:/SupermarketPos/App` from beta.12 with `Update-LocalDesktop.ps1`. All 439 installed files match the tested payload. The automatically launched process and existing ORMA desktop shortcut resolve to `D:/SupermarketPos/App/SupermarketPos.exe`; the shortcut uses `App/Assets/app.ico`. Process priority is Normal, the build-only processor cap was cleared before launch, and no new startup diagnostics were generated.

- Data checkpoint: `D:/SupermarketPos/Backups/Before-update-20261210-073424040.zip`. Verified and restored with the application's restore service into isolated storage. All original columns/rows across 37 tables survived the migration check; current EF snapshot and SQLite integrity passed.
- Application checkpoint: `D:/SupermarketPos/Backups/Previous-application-20261210-073424040.zip`. Every one of the 439 archived files matches the hashes captured before replacement.
- Retail repository remains at `185610bf300d5974541a168e0a99adf6df2ba035`; its installed app, release installer and feed were not changed. Store data and verification/backup files remain outside Git.
