# ORMA licensing production acceptance

12–13 December 2026, Pakistan time.

The production service retained exactly two approved customers and two licenses. The permanent **High4Tech Internal Testing** Pharmacy license is active, with all ten current modules and one of two seats assigned to the actual Windows PC. The separate synthetic QA license is revoked. Its assignments and transfer history are retained. The production dashboard uses the existing Cloudflare Worker, D1 and Access application.

## Expected and observed

| # | Environment | Expected | Observed |
| --- | --- | --- | --- |
| 1 | Production | Create the internal Pharmacy customer and one separate labeled QA customer. | Both were created once. The QA customer type was edited and the changed value appeared in the dashboard. |
| 2 | Production | Issue distinct licenses with the selected seats, modules and update entitlement. | Two distinct keys matched the activation format. Both licenses had two seats. The QA license started with Sales and Inventory and had expired updates. The perpetual internal license had all ten modules. The dashboard now displays Lifetime for the maximum supported update date, 31 December 9999. Its major ceiling is 1000, the maximum accepted by the current service. |
| 3 | Production and installed Windows client | Register the real PC and save its verified license. | The installed licensing assembly derived the real Windows device hash, contacted the live API and persisted the signed certificate in the installed app's current-user protected storage. A fresh client read it successfully. The dashboard shows one internal Windows POS device. |
| 4 | Actual installed Windows app | Start the existing app after activation. | The installed executable reached the Demo Tech Store sign-in screen. Activation changes did not require changing the local business profile. |
| 5 | Production and isolated Windows client | Use a client-generated challenge, sign it in the dashboard and import the result. | The same installed .NET assemblies generated the challenge and accepted the production response into a separate protected test directory. |
| 6 | Production | Replay an identical offline request without using another seat. | The returned activation ID stayed the same. A fresh challenge from the same device also kept the allocation. |
| 7 | Isolated Windows client, production signature | Reject tampering and wrong-device import. | A one-bit signature modification and import under a different device hash both failed. |
| 8 | Isolated Windows client, production signature | Read a perpetual certificate after restarting the license client with an unavailable endpoint and expired updates. | The restarted client verified the certificate locally, allowed Sales and blocked Pharmacy. This was a fresh client instance with a simulated unavailable endpoint. |
| 9 | Production | Accept a second authorized device, reuse its assignment on retry and reject a third. | The second device succeeded. The retry returned the same assignment ID. The third device failed before and after replacement. |
| 10 | Production | Reject an invalid key and a suspended license. | Both failed. Restoring the QA license to active allowed the registered QA online device to activate again. |
| 11 | Production | Upgrade the QA entitlements without issuing another license. | Purchases was added to the same QA row. Existing offline certificates still require fresh activation to receive the change. |
| 12 | Production | Approve a replacement with a reason, reject the old device and preserve the seat limit. | The transfer reason is visible. The old assignment is revoked, the replacement succeeded and another device failed. The old device submitted a new activation and was rejected. |
| 13 | Production | Revoke the QA license after testing and leave the internal license active. | The dashboard shows the QA license as Revoked. A fresh request from its replacement device was rejected. The internal license stays active. |
| 14 | Production | Reconcile licensing statistics with retained device history. | The dashboard and a read-only D1 aggregate matched. There are two customers, two licenses, three recorded active assignments, one available seat and one restricted license. Two of the recorded assignments are on the revoked QA license. Only one assigned device belongs to an eligible license. |
| 15 | Production | Find customers and licenses by text and filter licenses by status. | Before the fix the dashboard had no filters. After deployment, searching for the synthetic customer with Revoked selected found it and excluded the internal license. Clearing filters restored the internal Lifetime row. |
| 16 | Isolated Worker and D1 | Retry the same customer or license submission without duplicating it. | Before the fix a retry could create another row. After the fix concurrent same-request submissions returned one customer ID and one license ID, with one issuance audit event and one key response. Dashboard drafts reset after successful issuance. |
| 17 | Isolated Worker and D1 | Enforce the final seat under concurrent activation and reject excess offline issuance. | One of two online requests won the remaining seat. A further offline request failed, and replay of the existing offline request retained its seat. |
| 18 | Desktop regression | Keep a perpetual certificate valid when a PC clock is set before the signed issuance timestamp. | The former verifier rejected both perpetual and trial certificates. The fix retains the future-issuance guard for trials and verifies perpetual ownership independently of the local clock. The regression uses a signed date ahead of the test clock and leaves Windows time unchanged. |
| 19 | Actual installed Windows app | Update ORMA, preserve activation and recover the pre-update store backup. | The updater installed and launched `1.2.0-beta.18+gf6bd49b.d9570da1a24e` through the existing ORMA shortcut. All 439 installed files and 439 rollback entries matched their expected hashes. The activation file was byte-for-byte identical. The new installed licensing library verified it with the service endpoint unavailable. The actual database backup restored and passed integrity checks in an isolated folder. |

All 19 grouped scenarios in the table passed after correction. The 18 focused Worker tests and 16 focused Windows licensing tests passed. The first Windows test run failed during compilation when the simultaneous Release clean removed a shared compiler file. The rerun used already-built project references and passed. Its licensing DLL matched the published DLL. The full POS regression suite was outside this test. The Worker tests cover Access token signature, issuer, audience, expiry and administrator allow-list, CSRF, alternate hosts and previews, input limits, rate limiting, signed update eligibility, and additive migrations. The earlier rollout verified an administrator sign-in and protected data reads. After this deployment, signed-out admin routes still redirected, the alternate API route returned 404, and public health and the real PC's license-status request returned 200. Stress and token validation tests ran on isolated infrastructure.

## Corrections

- Added customer and license search and a license status filter. Results use bound SQL parameters and retain global metrics.
- Made creation requests safe to retry with the same request ID. A retry can identify an already issued license, while the original activation key remains visible only after successful issuance. A separate new submission can still intentionally create an additional license.
- Added a Lifetime display for the maximum update eligibility date and clarified that the assignment count includes recorded seats on restricted licenses.
- Removed the Windows clock dependency from signed perpetual ownership. Trial expiry, signature verification and device binding are still enforced.

Worker deployment `c306cf65-b45e-4071-b5f4-678e1ed14747` uses the existing database and signing configuration. The actual PC's signed certificate also passed the production status check after this deployment. The internal key was saved with Windows current-user DPAPI in the local High4TechLicensing recovery folder. Keys, raw machine identifiers and signed activation responses are excluded from this report.

## Verification limits

- The installed beta allows operation without a license. The signed internal certificate is present and verified. Commercial entitlement enforcement was tested through a commercial-mode client and the isolated service checks, rather than enabling commercial mode on this store.
- Full Windows reboot, reinstall on another computer and an actual physical-device swap were outside this run. Synthetic device identities were used for QA devices. The actual installed PC supplied its real fingerprint for the internal license.
- The beta.18 data backup (`Before-update-20261212-190437796.zip`) was restored to an isolated directory. The matching beta.17 rollback archive (`Previous-application-20261212-190437796.zip`) was verified. Both remain under `D:\SupermarketPos\Backups`. Copying an activation to an unrecognized device was rejected by the verifier. A physical cross-computer restore and signed commercial installer test remain pending.
- Voluntary client-side deactivation is not implemented. The client can request a transfer, and the administrator can release a seat. A permanently offline device can retain an already issued certificate after release or revocation and cannot be remotely shut down immediately.
- The production QA customer and license remain labeled for audit. The internal license must remain active. An owner-operated portable encrypted signing-key recovery export remains a separate commercial rollout step.

[Production licensing dashboard](https://high4tech-pos-license-api.high4tech360.workers.dev/admin)
