# Licensing implementation worklog

## Scope and checkpoints

Main ORMA only. Extend the existing publisher Worker, signed document verifier, Windows protected storage, business wizard/settings, module boundaries and updater entitlement checks. Existing beta installation remains non-commercial; no new installer or independent Retail build. The cross-platform audit is [read-only](../docs/architecture/AUDIT-20261212.md).

Checkpoint `72a5bfa`: initial licensing backend/client implementation before additional hostname hardening. All private production signing material is outside the repository, Windows-DPAPI protected with a user-only key-file ACL. Signing key ID: `license-20261212-43a45538`; only public verification keys are embedded in the app.

## Confirmed infrastructure

- Existing Worker: `high4tech-pos-license-api`, API `https://high4tech-pos-license-api.high4tech360.workers.dev`.
- Existing D1: `high4tech-pos-licensing`, binding `DB`, UUID `d2e3eb4e-73c9-4bfc-b946-980b1b44b336`; account `25a9a9d64ba3b146eb21946997ab6f8f`.
- Wrangler 4.173.1 authenticated using its existing encrypted Credential Manager-backed OAuth session; no new token, Worker, D1 database or paid service.
- Access control-plane reads return HTTP 403. User reports Zero Trust Free and policy creation, but application save/path/email rule are not confirmed. Expected team `soft-salad-8709.cloudflareaccess.com` has a reachable public-key endpoint; AUD is not yet known. Public `/admin` does not redirect to Access. Production remains blocked.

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

## Remaining before completion

Finish focused tests against the final source and published Windows payload, including real local Worker-to-.NET online/offline activation and localized UI. Finish deployment/customer/key-rotation/recovery documentation and validate deployment safety gates. Review all changes and checkpoint before building the main Release payload. Install only after current saved-work/closure confirmation; verify backup restore, all installed/archive hashes, shortcut and launched path.

Production migration, signing-secret upload, Worker deployment, live administrator login and controlled production activation must wait for verified Access issuer/AUD/email policy. Do not bypass missing configuration or claim deployment complete. The guarded deployment script refuses incomplete Access configuration before cloud mutation. No architectural migration or Android POS implementation is authorized.
