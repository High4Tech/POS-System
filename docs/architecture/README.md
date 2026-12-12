# Architecture reference

Start with [the repository audit](AUDIT-20261212.md) and [licensing operations](../../publisher/README.md) before proposing platform or infrastructure changes.

- Extend this checkout. Domain and Application contain reusable .NET business rules; WPF remains the existing Windows UI.
- One authoritative operational database per business deployment. Scanner phones are input devices, not independently synchronized POS databases.
- Do not share a live SQLite file over a network or synchronize its live files. A future desktop-hosted local API needs its own staff/device authorization and transaction queue.
- A standalone Android POS, responsive web client, iOS client and independently offline multi-device synchronization are not implemented or approved by this audit.
- Cloudflare is for licensing/admin metadata. Operational sales, inventory, customers' purchase histories and financial databases stay local.
- Existing betas remain non-commercial builds until licensing acceptance and explicit commercial rollout. Ownership and update eligibility are separate.
- Run focused checks for changed behavior. A complete software suite requires an explicit user request.
- No new installer, paid infrastructure, runtime migration, cloud backup or FBR production integration is authorized by this audit.

The audit distinguishes confirmed source findings, earlier verification evidence and unmeasured risks. It is not a claim that Android, Windows 7 or multi-client operation has been tested.
