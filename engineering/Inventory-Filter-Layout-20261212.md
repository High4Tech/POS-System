# Main ORMA inventory filter layout

Remove the duplicate Low stock only checkbox; the existing Stock dropdown retains its Low stock option. Place the existing product-count/quantity summary at the right of the filter row instead of on a separate line. Keep horizontal scrolling for filters on narrower displays and wrap long summaries within 320 logical pixels.

Collapse the selection toolbar when no row is selected. Import feedback keeps its spacing only while a message is visible, removing empty space above the table. Bulk actions, filter logic, table/card padding and all database behavior remain unchanged.

The product-onboarding UI check now verifies the absent checkbox, summary placement, Low stock/All results and compact table positioning. Release and installation verification is recorded after those checks pass. Scope is the main installation only; no independent Retail build or distribution installer is produced.
