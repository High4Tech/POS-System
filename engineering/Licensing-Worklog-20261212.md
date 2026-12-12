# Licensing implementation worklog

## Scope and checkpoints

Main ORMA only. Extend the existing publisher Worker, signed document verifier, Windows protected storage, business wizard/settings, module boundaries and updater entitlement checks. Existing beta installation remains non-commercial; no new installer or independent Retail build. The cross-platform audit is [read-only](../docs/architecture/AUDIT-20261212.md).

Checkpoint `72a5bfa`: initial licensing backend/client implementation before additional hostname hardening. All private production signing material is outside the repository, Windows-DPAPI protected with a user-only key-file ACL. Signing key ID: `license-20261212-43a45538`; only public verification keys are embedded in the app.

## Confirmed infrastructure

- Existing Worker: `high4tech-pos-license-api`, API `https://high4tech-pos-license-api.high4tech360.workers.dev`.
- Existing D1: `high4tech-pos-licensing`, binding `DB`, UUID `d2e3eb4e-73c9-4bfc-b946-980b1b44b336`; account `25a9a9d64ba3b146eb21946997ab6f8f`.
- Wrangler 4.173.1 authenticated using its existing encrypted Credential Manager-backed OAuth session; no new token, Worker, D1 database or paid service.
- Access originally returned HTTP 403 and no redirects. The user subsequently saved the application and supplied AUD `4c1d7161714351ed55733b3c3db4a17ae781f95d1d9b37a9d2be2386027fee88`. Both `/admin` and `/admin/data` now return HTTP 302 to `soft-salad-8709.cloudflareaccess.com`, whose RSA key endpoint responds. `/v1/health` and `/v1/activate` remain outside Access. Public configuration is recorded. The latest Access API returns success but zero apps in the expected account; policy inspection/login therefore remains blocked by dashboard authentication. A scoped in-app browser tab is at Cloudflare Sign In. Do not claim that the exact saved email rule or successful live admin login has been verified.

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

## Remaining before completion

Local implementation, Release update, focused checks and restore/hash evidence are complete. Checkpoint/push the final evidence and public Access configuration. No final distribution installer or separate Retail build is generated.

Production migration, signing-secret upload, Worker deployment, live administrator login and controlled production activation must wait for saved email policy verification. AUD and redirects are now available; do not bypass the remaining dashboard authentication merely to claim completion. The guarded deployment script refuses unverified configuration before cloud mutation. The owner-operated encrypted recovery export is still required before commercial rollout. No architectural migration or Android POS implementation is authorized.
