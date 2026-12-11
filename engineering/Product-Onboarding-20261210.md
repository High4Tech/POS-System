# ORMA product entry and workspace update

Scope: the existing main/full ORMA application. Keep the independent Retail installation, installer and update feed unchanged. Cloud backup, licensing/FBR work and a new distribution installer remain outside this update.

## Changes

- Open the main window and first-run setup maximized.
- Cover the workspace under navigation with modal backdrops; remove the page-margin inset. Keep navigation inactive while a shared modal is open.
- Present keyboard help as plain, non-selectable rows with one scroll area. Wheel scrolling also works over its heading, footer and card padding.
- Preserve Sales product-type and sort selections when localized dropdown options refresh, preventing an empty catalog caused by a transient null selection.
- Remove nested catalog/cart/table frames, keep existing colors and two-pixel corners, and group business feature switches beneath the fields.
- Reuse the existing product editor, reference catalogs, product-save transaction, stock movements, packaging, receiving and serial ledger.
- Add inventory-first product autocomplete, bounded spelling suggestions, reference metadata snapshots, barcode associations, internal SKU generation, category defaults and explicit product tax overrides.
- Make Enter save and continue during ordinary Inventory creation. Scanner/Purchases entry still returns to its caller. Save & Next retains category, supplier and location without a page reload.
- Provide a virtualized entry sheet, catalog multi-selection, per-row search, paste/copy-down, shared defaults, CSV/XLSX mapping and preview, inline row errors and correction of failed rows. Each successful row commits through the existing product-save rules.
- Protect entry drafts with the existing Windows protected store. Stable registration IDs prevent duplicate product/stock creation when a saved row is retried after recovery.
- Keep unknown stock separate from a verified zero. Require actual batch/expiry or per-device identifiers for the stock being registered, rather than inventing them.
- Expose optional warehousing for other store types, retain active shelf selection during entry/receiving, and keep historical placements when disabled. Place Register location information beneath the product name. Allocate eligible recorded locations transactionally, including quantities spanning shelves; retain explicit-source shortage checks.
- Preserve sales, purchase confirmation, batch/expiry eligibility, FEFO ordering, medicine tablet/strip/pack conversion, returns, financial reports, scanner pairing and historical tax snapshots.

## Data changes

Migration 20261210100000_ProductOnboarding adds:

- ProductBarcodes, a unique code index, product foreign key, and guards against cross-product primary/package/alias conflicts.
- Nullable Products.RegistrationId with a unique index, and Products.CatalogDetails.
- Optional category tax, expiry, serial and minimum-stock defaults.
- A catalog identity/name/model index that permits distinct named variants of a reference model.

Business-level default product tax and the optional warehousing switch live in the existing business-profile JSON. No existing product prices, stock, invoice tax fields, identities or historical movements are backfilled.

## Catalog limits

The supplied catalogs are references, not shop inventory. Manufacturer barcodes, reliable packaging quantities, serial numbers and current shop prices are not universally present. Missing values remain manual; historical reference prices are not silently applied. Spelling suggestions require an operator selection and never merge products.

## Verification

The complete backend suite passed: **284 passed, 0 failed, 0 skipped**. It covers the new barcode aliases/units, migration preservation/conflicts, registration retry keys, catalog lookup and spelling, CSV quoting and Excel shared/sparse/date cells, plus the existing sales/purchasing/returns/expiry/digital/scanner suites.

Focused desktop checks passed: 41 product-entry/layout, 139 shortcut/workflow audit, 58 scanner/caption and 57 theme/table/report assertions. English and Urdu layouts were rendered at 100% and 200% text size. A known barcode lookup measured 27.9 ms in the isolated run; this is one local measurement, not a hardware guarantee. Draft recovery was exercised by closing and reopening the entry sheet, correcting an unnamed row and checking that it saves exactly once.

The published payload and installed copy passed the verification recorded below.

Hardware limits: the Android phone and physical receipt printer were not exercised in this update. Low-spec timing goals need representative hardware. Location assignments retain the existing product/batch placement model; this update does not add a separate serial-by-serial shelf-transfer model. Multiple batches retain the existing separate batch selections/cart rows. Catalog attributes absent from the supplied databases remain manual.

## Main ORMA beta.14 installation — 2026-12-11

- Installed version: `1.2.0-beta.14+g612eca1.b98aced1eb1e` from source commit `612eca1617b513ae7caecb14d9694b53b25ee332`.
- Built with `engineering/Build-LocalDesktop.ps1`; installed with `engineering/Update-LocalDesktop.ps1` into `D:\SupermarketPos\App`.
- The exact published application assemblies passed **815 existing desktop assertions** and **41 product-onboarding assertions**. The final barcode correction also passed its 14 focused backend checks; the full backend suite passed 284/284 with no skipped tests.
- All **439 installed files** matched the verified payload. All **439 files in the previous-application archive** matched hashes recorded before installation.
- The actual store backup was restored with the application's restore service and migrated in an isolated folder. All original columns and rows were preserved in **37 existing tables**; SQLite integrity and the EF model snapshot passed.
- The automatically launched process was verified against the existing ORMA desktop shortcut, including its target and icon. The real window was maximized and retained native minimize/maximize/close controls.
- No separate Retail payload, installer or feed was changed. No distribution installer was generated.

Recovery pair (application and data should be restored together when reverting this schema):

- Data: `D:\SupermarketPos\Backups\Before-update-20261211-115112009.zip`
- Application: `D:\SupermarketPos\Backups\Previous-application-20261211-115112009.zip`

Published and installed checksums:

- Executable SHA-256: `EA3BC22AB3AD60902A79D6387CC43FF1B86A9E9F7EE87D7A41FC66532D7A0BAB`
- Main assembly SHA-256: `506759B73286D16A8592AF8BB5C9FBAB9E6EB94ABE29C83D5F1BEAA09C978519`

The release tag identifies the exact application source commit. This verification document is recorded separately afterward; it does not change the published application source fingerprint.
