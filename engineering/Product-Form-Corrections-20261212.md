# Main ORMA — product form and Sales corrections

Scope: the existing main edition. The independent Retail installation and feed are not rebuilt by this change.

## Changes

- Restore padding around the All Products heading and cards. Keep table headers flush with their table containers and remove the cart container border.
- Make the whole product card add one item; retain single additions from the plus button. Focus/commit existing cart input before processing a card click.
- Focus and select the username when the sign-in view loads.
- Keep the product form at its normal text scale. Constrain it to the workspace and scroll the body when Details expands. Apply the same behavior to the existing scanner/purchase product window.
- Use one Details section: brand/model on one row, IMEI guidance behind a native hover info icon, warranty choices and minimum stock. Remove the editable SKU, duplicated category, free-text Details and additional-barcode controls. Existing stored metadata and barcode associations remain intact; SKU generation stays automatic.
- Place selling price (PKR) and unit cost on one row; separate Quantity and Category vertically and show VAT in the primary form.
- Use a full-width Save Product action above Cancel and Save & Next. Keep that action area and validation messages visible on a separate background while the body scrolls.
- Support warranty duration in days, months or years from each sale, or a specific expiry date. Require an explicit duration/date when warranty is enabled. Years retain calendar-month semantics. Capture the actual expiry on both the sale line and serialized device, preserving historical snapshots after product edits.
- Preserve inherited/scanned opening lots. When absent, generate a unique OPEN reference and mark it as internal. This is an internal stock reference, not a fabricated manufacturer's lot. Actual received/GS1 lots remain unchanged. Batch expiry and quantity validation remain active.

## Data compatibility

Migration `20261212010000_ProductFormPolicies` adds `Products.WarrantyDays` (zero), `Products.WarrantyFixedUntil` (null) and `InventoryBatches.IsInternalReference` (false). Existing warranty months, completed sales/device warranty dates, stock, purchase records and barcode/SKU identities are retained. The compatibility schema is 18.

The existing product-save transaction, opening-stock movements, receiving workflow, device ledger, checkout, receipt/history dates, design tokens and tooltip service are reused. No dependency was added.

## Verification

- Backend regression suite: 287 passed, 0 failed, 0 skipped, including day/fixed-date sale/device warranty snapshots and generated versus actual opening references.
- Final published payload: 60 product-entry/layout assertions passed, including username selection, unscaled scrolling, sticky/full-width actions and validation, warranty selectors, card-body/plus quantities, card padding and cart boundaries. English/Urdu at 100%/200% and expanded small-window screenshots were generated; English primary, expanded duration/date and Sales screenshots were visually inspected.
- Full published desktop regression: 811 checks passed in an isolated synthetic store. The UI harness used the local .NET 10 runtime; the desktop payload is self-contained. The Release app built successfully; the existing design-time ModelTools helper emitted its two EF1001 internal-API warnings.
- Preflight and actual installation backups both restored through the application's restore service. Upgrading each restored copy preserved every original column/row across 38 existing tables; current EF snapshot and SQLite integrity checks passed.

## Installed main release

On 12 December 2026, `engineering/Build-LocalDesktop.ps1` produced `1.2.0-beta.15+g94add20.245a576a7e57` from source `94add20066c821771bfa5bdc04b4e6da7effda1f`. `engineering/Update-LocalDesktop.ps1` installed that payload at `D:\SupermarketPos\App` after confirming ORMA was closed. No independent Retail payload or distribution installer was generated.

- All 439 installed files match the published payload; all 439 archived previous-application files match the preinstallation SHA-256 baseline.
- The existing `ORMA.lnk` targets `D:\SupermarketPos\App\SupermarketPos.exe` and its ORMA icon. The updater-launched process was verified at that exact path (PID 19856 during verification).
- The installed window opened maximized, with the native caption, system menu, minimize and maximize styles present.
- Executable SHA-256: `7822A2B66BF436AF1B12B7186C5C25E4D070BD0F3F6BA640BF2137F9E19C97EB`.
- Assembly SHA-256: `419D8862A692B3FAA0C550EFE13BAE7D2B46F10451C6702103D49FE1DC36BFEE`.
- Data recovery archive: `D:\SupermarketPos\Backups\Before-update-20261212-075655740.zip`.
- Previous application archive: `D:\SupermarketPos\Backups\Previous-application-20261212-075655740.zip`.

Build metadata, test logs, rendered screenshots, installation record and hash/startup proofs are retained outside the source checkout at `C:\Users\nas\AppData\Local\High4TechPosBuild\artifacts\windows\1.2.0-beta.15-main`. Git tag `v1.2.0-beta.15` identifies the exact source commit; this verification record is a later documentation-only commit.

Physical scanner/printer and representative low-end hardware are not exercised by these software checks.
