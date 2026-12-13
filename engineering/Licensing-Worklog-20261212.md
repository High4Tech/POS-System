# Licensing implementation worklog

The subsequent [production acceptance report](Licensing-Production-Acceptance-20261212.md) records the two explicitly authorized customer records, real PC activation, QA transfer and revocation, and follow-up fixes. The remaining items below describe the initial rollout checkpoint.

## Scope and checkpoints

Main ORMA only. Extend the existing publisher Worker, signed document verifier, Windows protected storage, business wizard/settings, module boundaries and updater entitlement checks. Existing beta installation remains non-commercial; no new installer or independent Retail build. The cross-platform audit is [read-only](../docs/architecture/AUDIT-20261212.md).

Checkpoint `72a5bfa`: initial licensing backend/client implementation before additional hostname hardening. All private production signing material is outside the repository, Windows-DPAPI protected with a user-only key-file ACL. Signing key ID: `license-20261212-43a45538`; only public verification keys are embedded in the app.

## Confirmed infrastructure

- Existing Worker: `high4tech-pos-license-api`, API `https://high4tech-pos-license-api.high4tech360.workers.dev`.
- Existing D1: `high4tech-pos-licensing`, binding `DB`, UUID `d2e3eb4e-73c9-4bfc-b946-980b1b44b336`; account `25a9a9d64ba3b146eb21946997ab6f8f`.
- Wrangler 4.173.1 authenticated using its existing encrypted Credential Manager-backed OAuth session; no new token, Worker, D1 database or paid service.
- Access originally returned HTTP 403 and no redirects. The user subsequently saved the application and supplied AUD `4c1d7161714351ed55733b3c3db4a17ae781f95d1d9b37a9d2be2386027fee88`. Both `/admin` and `/admin/data` now return HTTP 302 to `soft-salad-8709.cloudflareaccess.com`, whose RSA key endpoint responds. The legacy Access API lists zero apps, but after the user signed in, the scoped dashboard verified application `258f621a-6c99-46bc-a704-c510604a91af`, matching AUD/destination and its sole Allow policy `1f1c75bd-009b-4156-8f13-118665f5d622`: exact administrator email and 24 hours, no bypass/public paths. No Access settings were changed through UI automation.

## Implemented

Versioned P-256 signed certificates with key IDs and retained public-key history; canonical UTF-8 payload bytes; perpetual ownership independent of update dates; device-bound activation; Windows-DPAPI storage; challenge-bound offline export/copy/import/paste; transactional D1 seat allocation and nonce replay protection; idempotent device retries; controlled transfers/history; customer/license/module/update administration; Access JWT verification using JOSE (issuer/audience/expiry/RS256/email), session logout revocation bookkeeping and audit records; CSRF checks; bounded inputs, rate limits, indexed queries and pagination; local-test-only auth constrained to loopback HTTP and disabled on production/preview/alternate hosts; no sensitive operational cloud uploads.

Module guards distinguish signed entitlements from existing business choices and staff authorization. Read-only recovery/export does not delete data. Raw medicine catalog imports receive an explicit authorization boundary. The existing update package trust and licensing backend update endpoints remain; R2 is absent from production configuration.

## Verification so far

- 16 local Worker/D1 licensing tests passed, including production/alternate-host denial and populated legacy migration preservation.
- 20 focused Windows licensing/protected-storage/entitlement tests passed, including product feature write boundaries.
- Production Worker dry run passed: 94.16 KiB uncompressed / 24.65 KiB gzip at that checkpoint; only existing DB binding and production environment, no deployment.
- EN/Urdu resource keys match.
- Synthetic encrypted PKCS#8 key recovery primitive roundtrip passed in PowerShell; no private key printed.
- Isolated dashboard browser: customer creation and perpetual license issuance succeeded, metrics reflected the actual synthetic D1 records and layouts were visually inspected. Minor presentation/draft preservation refinements followed.
- Deployment/key-custody scripts parse successfully. The guarded deploy script rejects missing Access configuration before any cloud operation. Operator/customer/key recovery and rotation procedures are in [publisher README](../publisher/README.md).
- Final Worker dry run passed: 94.32 KiB / 24.72 KiB gzip. Six updater/report backend checks passed again after switching preserved administrative audit events to the verified identity.
- Existing remote D1 export succeeded without mutation; the local snapshot was DPAPI encrypted and its temporary plaintext removed.
- Official main Release payload: `1.2.0-beta.17+g14cf385.6314f6718984`, source `14cf385c8956fa409528deb9dfa33c8220b28701`, fingerprint `6314F6718984ED15BD1381D6C1864CF0771002F30BE8A510A8DBC6D75284958C`. 439 files; no commercial activation requirement was enabled.
- Exact four published app assemblies and Urdu resources were used by the focused Windows harness: **42 licensing/client/UI assertions passed**. Covers actual local Worker online/offline signatures, retries, expired update dates, offline restart, copied-device rejection, raw-SQL catalog denial and localized copy/export/paste/error UI. EN/Urdu screenshots inspected. The first harness compile used a stale non-RID reference; rebuilding with `-r win-x64 -p:BuildProjectReferences=false` corrected it without changing the app.
- Main updater completed: process 12536, `D:\SupermarketPos\App\SupermarketPos.exe`, existing `ORMA.lnk`. Backups: `Before-update-20261212-135638207.zip`, `Previous-application-20261212-135638207.zip`. Final hash and actual restore verification follow below.
- Installation verification passed: **all 439 installed payload hashes**, **all 439 rollback archive entries**, shortcut target/icon and launched process path match. The actual pre-update data archive was staged/restored with the application's restore service into an isolated folder and passed database integrity verification. No full POS test suite was run.
- Guarded production deployment completed after that Access verification. The same 16 focused backend tests passed immediately before deployment; existing D1 was exported to `Signing/D1-backups/before-deploy-20261212-140556.sql.protected`, additive migrations applied, signing secrets uploaded in memory and the reviewed Worker deployed. Health schema 2/production verified. No duplicate Worker/D1, R2 or billing change.
- Cloudflare deployment `5e07ccdf-e957-4b9d-863c-c39e395cda7d`, version `65a47706-d83c-4a26-b860-23a87bbc7ff4`, 100% rollout at 19:06:46 Pakistan time on 12 December 2026. Public production configuration was checkpointed in `4f40362`; the desktop source tag `v1.2.0-beta.17` identifies the exact compiled app source `14cf385`.
- Real administrator SSO sign-in succeeded. Protected dashboard data loaded with zero customers/licenses/assignments and an `admin.authenticated` audit event for `high4tech360@gmail.com`. Eight live signed-out/alternate-route/health/malformed public API checks passed. Public activation/status are not Access-protected; they still validate their own inputs/signatures.
- Corrected the deployment script's public-key binding size comparison to PowerShell `-gt`; a focused self-check accepts 5,000 UTF-8 bytes and rejects 5,001. The actual ring was below the limit. Removed only the resulting numeric temporary file. The published Worker/client code was unaffected.
- Automatic approval review rejected creating a clearly labeled synthetic production customer because persistent production test data was not explicitly authorized. Read-only UI confirmed zero customers/licenses afterwards. No workaround was attempted. Live issuance, valid production online/offline activation and production transfer acceptance await explicit approval; local equivalents passed. The actual temporary store restore copy was removed only after verified containment/integrity; original backups and logs are retained.

## Remaining before completion

Local implementation, Release update, deployment, live admin authentication, focused checks and restore/hash evidence are complete. Checkpoint/push the final deployment evidence and size-guard correction. No final distribution installer or separate Retail build is generated.

Remaining acceptance: explicit approval to create one labeled synthetic customer and controlled test license (two seats, no real customer data), then test valid live activation/offline issuance/transfer. Do not bypass the automatic review rejection. The owner-operated encrypted recovery export is still required before commercial rollout. No architectural migration or Android POS implementation is authorized.
