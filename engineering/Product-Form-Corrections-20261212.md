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
- Focused UI candidate: 59 product-entry/layout assertions passed, including username selection, unscaled scrolling, sticky/full-width actions, warranty selectors, card-body/plus quantities, card padding and cart boundaries.
- Final published payload, full desktop regression and installed-file/backup proofs are recorded after release validation.

Physical scanner/printer and representative low-end hardware are not exercised by these software checks.
