# High4Tech licensing operations

This extends the existing publisher Worker. It does not host customer inventory or financial databases. Production uses only the existing `high4tech-pos-license-api` Worker and `high4tech-pos-licensing` D1 (`DB`). No R2, paid plan, domain purchase or second login system is required. JavaScript modules reuse the existing backend; JOSE and Wrangler versions are locked in `package-lock.json`.

## Current readiness

The owner subsequently authorized two production acceptance records. Online and offline activation, transfer, QA revocation, dashboard search and the real installed PC registration were verified. The internal perpetual license remains active. See the [production acceptance report](../engineering/Licensing-Production-Acceptance-20261212.md) for evidence and remaining limits. The notes below describe the initial rollout.

Local implementation and tests do not imply production deployment. See [worklog](../engineering/Licensing-Worklog-20261212.md) for current evidence and the separate [architecture audit](../docs/architecture/AUDIT-20261212.md).

The user supplied the saved application AUD `4c1d7161714351ed55733b3c3db4a17ae781f95d1d9b37a9d2be2386027fee88`. Signed-out `/admin` and `/admin/data` now return HTTP 302 to `soft-salad-8709.cloudflareaccess.com`; the team's public RSA keys respond. Public activation paths are not Access-protected. These public identifiers are recorded in `wrangler.jsonc`.

The user signed into the dashboard. Read-only inspection confirmed application `258f621a-6c99-46bc-a704-c510604a91af`, the matching AUD/destination, and its single Allow policy `1f1c75bd-009b-4156-8f13-118665f5d622`: exact Emails include `high4tech360@gmail.com`, 24-hour session, no bypass or public path overrides. The backend was then deployed to the existing Worker/D1 after encrypted backup and additive migrations; production health reports schema 2. Real administrator sign-in through the configured Cloudflare identity provider succeeded, and the server returned protected dashboard data with an authenticated audit entry.

At initial rollout, signed-out admin paths (including `/admin/data` and `/admin/app.js`) redirected to Access, case-varied `/ADMIN` was protected too, and alternate `/api/admin/data` returned 404. Public health returned 200 and malformed activation/status payloads returned 400 without Access redirects. That rollout stopped before issuing production test licenses. The owner later authorized the acceptance records documented above. Any additional persistent production test data requires specific owner approval.

## Finish Cloudflare Access first

In the existing Zero Trust account, save a **Self-hosted** application for:

- Subdomain: `high4tech-pos-license-api`
- Domain: `high4tech360.workers.dev`
- Path: `admin*` (covers `/admin`, `/admin/app.js` and administrative APIs).
- Existing policy: `High4Tech Admin Only`, **Allow**, exact Emails include `high4tech360@gmail.com`, 24-hour session. No Everyone rule, bypass rule or public registration.
- Enable an existing approved login method or Cloudflare email one-time PIN; verify it can deliver to the administrator. Do not share codes/passwords in chat.

Confirm the team domain in the dashboard, copy the application's **Application Audience (AUD)** and review the complete policy. These two identifiers are public configuration, not passwords. Add verified values to `wrangler.jsonc` variables:

```json
"ACCESS_ISSUER": "https://<verified-team>.cloudflareaccess.com",
"ACCESS_AUDIENCE": "<actual-application-aud>",
"ADMIN_EMAILS": "high4tech360@gmail.com"
```

In a signed-out browser, both `/admin` and `/admin/data` must redirect to that team's Access login. Sign in as the allowed administrator and verify access. An unauthorized email must be denied. `/v1/health` and `/v1/activate` must remain outside Access. Missing JWTs are also rejected by the Worker itself, including on preview/alternate hosts. `preview_urls` is disabled. Do not expose a second admin route outside `/admin`.

Existing Wrangler OAuth can manage Workers/D1, but its legacy Access listing has not exposed this application (see current readiness). The authenticated dashboard's current **Access controls → Applications** view supplied the verified application and policy. Do not request broader tokens as a workaround unless the owner separately approves that need.

## Local checks

From `publisher`, use `npm ci` only when dependencies need installing, then `npm test`. Tests use Miniflare, ephemeral local D1 and synthetic signing keys. They do not mutate production. `npm run dev` uses the separate emulator configuration. Never deploy `wrangler.test.jsonc`.

`npm run preview -- <ignored-output-directory>` starts a loopback-only synthetic dashboard and creates a fixture for `engineering/UiChecks --cloud-licensing`. It has intentionally convenient local auth and **must never be forwarded, exposed, deployed or run against production data**. Stop it with Ctrl+C after tests. No production private key is used.

Desktop focused test selection and published-payload integration evidence are recorded in the worklog. Do not run the whole POS suite for a licensing-only change unless the user asks.

## Production deployment

Review and checkpoint the source, Access values and this deployment procedure. Then run from repository root:

```powershell
pwsh -File engineering/Deploy-LicenseBackend.ps1 -AccessConfigurationVerified
```

The switch means a human actually verified the saved Access configuration and signed-in policy; it is not a bypass. The script refuses missing configuration, wrong resource IDs, absent admin redirects, accidental public API protection and unknown existing cloud signing material. It runs local licensing tests and a Worker dry run, exports the existing D1 and stores a DPAPI-encrypted snapshot outside Git, applies additive migrations to the existing DB, uploads signing secrets through standard input, then deploys. No new resource or billing change is performed.

`CI=true` makes Wrangler noninteractive; inspect migration output in a separate reviewed dry run if a future migration is destructive. Current migrations are additive. D1 exports/migrations/deployments require the existing authenticated Wrangler session. Sensitive command errors are deliberately suppressed; diagnose with commands that cannot print private material. Do not redirect `auth token` or secret uploads to transcripts/logs.

After deployment, verify public health schema 2, signed-out admin denial, allowed and denied Access identities, CSRF rejection and direct alternate-host denial. Use a clearly marked controlled test customer/license for online activation, same-device retry, extra-device rejection, offline response and transfer; never use a customer's real data for acceptance testing. Confirm signing-key public metadata in the dashboard. Record tested endpoints, date, source revision and results in the worklog. A dry run is not proof of live Access or activation.

The existing installed beta stays `CommercialBuild=false`. A commercial distribution requires a separately requested build with `CommercialBuild=true`, the trusted embedded public-key bundle, verified publisher endpoint and reviewed dependency/catalog redistribution rights. Do not silently convert a test installation or generate an installer.

## Customer operation

Create the business/customer in the dashboard; issue a license with the intended edition, major version, device count, actual module selection and update entitlement. No pricing or trial duration is imposed. The activation key is shown **once**; deliver it privately to the customer. The database stores only its hash. Keys must not appear in notes, audit events, support reports or screenshots shared publicly.

Online: customer enters the key and a device label in existing onboarding/settings. The server allocates one seat, signs the certificate and the desktop verifies/stores it. A retry from the same device uses the existing assignment. Failed attempts preserve an existing valid certificate.

Offline: customer enters the key and exports/copies the activation request; send it privately to the authorized administrator. In the dashboard's offline section, paste/import the request and issue/download the response. On the original PC, import the file or paste the response. It must match the current pending request, key reference, application and device. Generating another request invalidates the earlier challenge. Exact reimport of the accepted certificate is safe. Neither a QR transport nor a separate online customer account is necessary.

After activation, perpetual use requires no internet heartbeat. Update entitlement governs which signed updates are offered, not ownership. Trials have an explicit expiry. Module availability also respects business choices and staff permissions. Disabled entitlements do not delete stored inventory or history. A new entitlement must be activated/imported before an offline certificate can reflect it.

Transfers: identify the old assignment, record a reason and authorize replacement/release through the dashboard. The server frees one seat and refuses the old assignment's future activation. The new PC must activate normally. **A permanently offline old PC may keep running**; neither revocation nor module changes can instantly reach it. Do not promise otherwise or introduce forced online refresh to hide the limitation.

## Device identity and storage

Windows uses the existing application-specific SHA-256 device hash derived from MachineGuid, not MAC/IP addresses or uploaded hardware serials. Ordinary restarts are stable; an OS reinstall, cloned OS identifier or changed MachineGuid is a limitation. License/request files are current-user DPAPI protected. Copying only the installation or operational DB does not activate another PC. New Windows user profiles may need support/re-activation. The legitimate replacement flow remains available.

The certificate cache is verified once per client lifetime, with trial dates checked on access. No recurring network thread is added. Local administrator/debugger attacks cannot be made impossible by client-side enforcement. Changing Windows time can also affect a trial; perpetual licenses have no artificial time expiry.

## Signing-key custody, recovery and rotation

Production key ID is recorded in the public bundle and the outside-repository vault's `current.json`. The initial encrypted private key lives under `%LOCALAPPDATA%\High4TechLicensing\Signing`, current-user DPAPI protected with a user-only file ACL. This is independent of the cloud secret but **not** recovery after losing this Windows profile/computer. No plaintext private key belongs in Git, desktop assets, D1, logs, frontend JS, chat or customer backups.

Before commercial rollout the owner must create a portable, passphrase-encrypted recovery copy privately:

```powershell
pwsh -File engineering/Export-LicenseKeyRecovery.ps1 -Destination '<offline-drive>\high4tech-signing-recovery.p8'
```

The script prompts securely, requires a matching passphrase of at least 16 characters, exports standard encrypted PKCS#8 (AES-256-CBC/PBKDF2-SHA256, 600,000 iterations) and refuses overwrite or repository destinations. Store it on offline media; keep the passphrase separately. Preserve the matching key ID and **public** bundle. Nobody should ask for the passphrase through chat. This interactive recovery export has not been performed on the production key.

Recovery on a trusted replacement Windows account: import the encrypted file using .NET `ECDsa.ImportEncryptedPkcs8PrivateKey` with a locally prompted passphrase, verify `ExportSubjectPublicKeyInfo` exactly matches the retained public-key ID, then DPAPI-protect `ExportPkcs8PrivateKey` under the replacement user and restore the vault metadata with a user-only ACL. Reject a key mismatch or existing vault; never overwrite an unverified key. Before changing the cloud secret, sign a synthetic challenge and verify it using the unchanged desktop public key. A recovery rehearsal must use synthetic keys or a secured owner-operated environment, not private material in chat.

Rotation is a reviewed release procedure, not a silent scheduled operation:

1. Generate a new P-256 key into a **new** secured vault, retaining the old encrypted recovery material. Never rerun initializer to overwrite the existing bundle.
2. Add its distinct key ID/public PEM to the trusted bundle; preserve every old key and the `legacy` mapping. First publish a client update containing both trusted keys so existing clients can accept the later signer. Existing certificates need no renewal.
3. Validate cross-runtime old/new signatures and historical release manifests. The release signer must use the retained `legacy` key unless its tool/client envelope is deliberately upgraded to the new key ID. Never change legacy mapping to a new key.
4. After customer compatibility is handled, upload the new Worker signing secret/ID and the full public history; register public metadata through the admin dashboard and retain encrypted old keys offline. Rehearse rollback before switching.
5. Old public keys cannot be removed without invalidating their perpetual certificates. A signing-key compromise needs an owner-approved remediation plan; an offline installation cannot automatically learn a revocation list. No automatic rotation has been performed.

Keep the public-key ring below the Worker's per-binding size limit (guarded at 5,000 UTF-8 bytes). If many rotations are needed, review configuration storage then; never discard historical trust just to fit a binding.

## Costs and recovery limits

The [architecture audit](../docs/architecture/AUDIT-20261212.md) links current provider quotas and dependency conditions. Free tiers have limits and are not an operational SLA. Licensing rows/requests consume quotas; installers, operational backups and business databases are not uploaded here. R2 distribution, cloud backup, email, signing, remote access and platform migration remain separate decisions. D1 Time Travel is useful but does not replace independently recoverable encrypted exports and signing-key recovery.
