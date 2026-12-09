# Deferred cloud backup design

User asked to retain the December 9 discussion and implement desktop usability fixes first. This document records the proposal, not a completed feature or authorization to provision/upload customer data.

- Reuse verified local SQLite snapshot/restore. Local, customer-owned Google Drive and optional Oracle destinations use one versioned backup format.
- First backup captures database/media/settings; subsequent uploads reuse unchanged content. Preserve immutable dated restore points and deletions. A separate transactionally written local change journal is needed to retain every intermediate record edit, not just the state at backup time.
- Encrypt before upload with a portable customer recovery key. Isolate shops, keep Oracle administration credentials off desktops, securely store Google refresh tokens, resume interrupted uploads, verify integrity before marking success, retain local copies and provide explicit retention/storage limits.
- Manifest identifies format version, store/device, backup/revision, schema version, UTC creation time and verified content hashes. This prepares future evolution; multi-PC synchronization still requires separate conflict/idempotency rules.
- Google connection should request only ORMA-created-file access. Free storage is the user's available shared quota (up to 15 GB on personal accounts); use the no-cost API tier with explicit limits, not an unlimited-free promise.
- Oracle account-specific claim of 500 GB remains unverified. Published standard Always Free limits reviewed were 20 GB object storage and 200 GB block storage; validate the actual tenancy/storage type before offering centralized capacity.

Sources reviewed: https://docs.oracle.com/en-us/iaas/Content/FreeTier/freetier_topic-Always_Free_Resources.htm ; https://support.google.com/accounts/answer/6374270 ; https://developers.google.com/workspace/drive/api/guides/api-specific-auth ; https://developers.google.com/workspace/drive/api/guides/quotas . Licensing and production FBR also remain deferred.
