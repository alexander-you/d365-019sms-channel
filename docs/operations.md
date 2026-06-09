# Operations Concept — running the 019 SMS channel

> Day-2 operations: how the channel behaves in production, what to monitor, how to read statuses,
> and how to handle the common situations. For first-time setup see [deployment.md](deployment.md);
> for failure diagnosis see [troubleshooting.md](troubleshooting.md).

## 1. Operating principles

- **Stateless relay.** The Azure Function holds no state; it validates a shared secret and
  forwards each 019 callback to Dataverse. It can be restarted or scaled freely.
- **Data-driven tenants.** Credentials and sender IDs are Dataverse records. Operational changes
  (new sender, new token) are edits to those records — no deployment.
- **Two independent result streams.** Send results are synchronous (immediate, in CIJ); delivery
  results are asynchronous (arrive later via DLR). Treat them separately.
- **At-least-once callbacks.** 019 retries non-200 responses, so the relay is built to be safe
  under duplicate deliveries and to **acknowledge (200)** anything it cannot meaningfully process.

## 2. Status reference — how to read CIJ

| CIJ bucket | Meaning | Where it came from |
| --- | --- | --- |
| **Sent** | 019 accepted the message (`status=0`). | Outbound plug-in. |
| **Delivered** | Carrier confirmed delivery (DLR `0`/`102`). | Delivery-report plug-in. |
| **Blocked** | 019 **rejected at send** (never left the gateway). | Outbound plug-in (`NotSent`). |
| **Delivery failed** | Sent, then carrier reported failure (DLR ≠ `0`/`102`). | Delivery-report plug-in (`NotDelivered`). |

Reason strings:
- Send rejections: `019Send:<code> (<description>)` — e.g. `019Send:4 (Not enough credit)`.
- Delivery failures: `019Status:<code> (<description>)` — e.g. `019Status:15 (Kosher number)`.

### "Stuck in Sent"
A **format-valid but non-existent** number is accepted by 019 and the carrier may never return a
DLR. The message then stays **Sent** forever. This is expected SMS-industry behaviour — not a bug.
Distinguish from a missing-DLR-config problem (§4).

## 3. Monitoring

| Signal | Where | Healthy | Action if not |
| --- | --- | --- | --- |
| Relay invocations | App Insights `requests` (`scripts/dev/relay-logs.ps1`) | `Dlr`/`Inbound` returning **200** | Investigate 401/502 (§4). |
| Relay exceptions | App Insights `exceptions` | None sustained | Check Dataverse auth / roles. |
| Send results | CIJ *Delivery & interaction details* | Sent/Delivered dominate | Review Blocked reasons. |
| Plug-in traces | Dataverse **Plug-in Trace Logs** | `alex_Outbound: 019 status=0` | Read the 019 status/message. |
| 019 balance | 019 panel | Positive credit | Top up (prevents `019Send:4`). |

**Suggested alerts**
- Relay HTTP **5xx rate** > 0 sustained → relay or Dataverse problem.
- Relay HTTP **401** spike → push-secret/URL drift in the 019 panel.
- Blocked rate spike with `019Send:4`/`12` → 019 credit exhausted.

## 4. Reading relay responses

| Relay response to 019 | Means | Operator action |
| --- | --- | --- |
| **200** (success) | Report forwarded to CIJ. | None. |
| **200** (ack of permanent reject) | Legacy/unknown report; dropped to stop retries. | None (expected for pre-wiring messages). |
| **401** | Shared secret mismatch. | Re-check `?s=`/`X-019-Secret` vs `Push:Secret`; consider header fallback for `==` keys. |
| **502** | Reached relay, Dataverse call failed (transient). | Check app-user roles, secret, connectivity. |

> The relay intentionally converts **permanent** Dataverse rejections into **200** so 019 stops
> its retry storm (which otherwise emails the account owner "…redirections… Code: 502"). Genuine
> transient failures still return **502** so 019 legitimately retries.

## 5. Routine operational tasks

| Task | How |
| --- | --- |
| Rotate a customer's 019 token | Update `API token` on the `alex_smsaccount` record. No redeploy. |
| Add/replace a sender ID | Approve in 019, set `Source` on the `alex_smsinstance` record. |
| Switch phone rules | Change `Phone mode` (Israel ↔ E.164) on the instance. |
| Move to test sending | Toggle `Test mode` on the instance (routes to `/api/test`). |
| Rotate the relay shared secret | Update `Push:Secret`, then update both 019 panel URLs. |
| Rotate the client secret | New secret in Entra → update `Dataverse:ClientSecret` app setting. |

## 6. Capacity & scaling

- The relay scales horizontally on the Functions plan; callbacks are independent and idempotent.
- Outbound throughput is bound by the **plug-in 20-second** execution limit and 019 API limits —
  keep the send path lean (no extra synchronous calls).
- One relay per environment is the default; a shared multi-tenant relay is possible because
  correlation is by data (`external_id`, channel definition, `OrganizationId`), not code.

## 7. Business continuity

- **Relay down:** outbound sending still works (it doesn't use the relay); only DLR/inbound pause.
  019 retries, so once the relay returns, recent reports are re-pushed.
- **019 credit exhausted:** sends become **Blocked** (`019Send:4/12`) with a clear reason — top up
  to resume; no data loss.
- **Secret/URL drift:** surfaces as **401** at the relay; fix in the 019 panel.

## 8. Operational runbook quick links

- Setup / onboarding → [setup.md](setup.md)
- Per-environment deployment → [deployment.md](deployment.md)
- Failure diagnosis → [troubleshooting.md](troubleshooting.md)
- How it works internally → [architecture.md](architecture.md) · [developer.md](developer.md)
