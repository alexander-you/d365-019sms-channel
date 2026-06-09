# Deployment Runbook — per environment

> Use this once per **target environment** (e.g. a new customer tenant). It covers everything
> that is **not** carried inside the Dataverse solution: the relay, identity, and the 019 panel.
>
> For day-to-day customer onboarding (just the token + sender), see [setup.md](setup.md) §3.

## What ships in the solution vs. what you configure here

| In the managed solution (automatic) | Per-environment (this runbook) |
| --- | --- |
| Entities `alex_smsaccount`, `alex_smsinstance` | Azure Functions **relay** + app settings |
| Custom APIs `alex_Outbound/_DeliveryReport/_Inbound` | **Entra app registration** + client secret |
| Plug-in assembly (all logic) | **Dataverse application user** + security roles |
| Channel definition (SMS) | **019 push-URL** registration (`dlr`, `incoming_sms`) |
| Hebrew + English labels | 019 **IP allow-list** entry for the relay |

> **Rule of thumb:** the solution carries logic & schema; the environment carries identity,
> secrets, and the relay. The **application user is never part of the solution** — it is an
> identity object unique to each environment and must be created per tenant.

---

## Prerequisites

- Dynamics 365 **Customer Insights – Journeys** provisioned in the target environment.
- **System Administrator** on the environment.
- An **Azure subscription** to host the relay.
- An **019 SMS** account: username, API token, at least one approved **sender ID** (≤ 11 chars),
  and access to the 019 panel.
- Tooling: `pac` CLI, .NET SDK, Azure Functions Core Tools, Azure CLI.

---

## Step 1 — Import the solution

```powershell
pac auth create --url https://<your-env>.crm4.dynamics.com
./scripts/pack.ps1
./scripts/import.ps1 -Managed     # omit -Managed in your own dev environment
```

> Or download the pre-built `Alex.O19SmsChannel_managed.zip` from the
> [latest GitHub Release](../../releases/latest) and import it via
> **Power Apps → Solutions → Import solution** (no build required).

Verify after import:
- Entities `alex_smsaccount` and `alex_smsinstance` exist.
- Custom APIs `alex_Outbound`, `alex_DeliveryReport`, `alex_Inbound` exist.
- A `msdyn_channeldefinition` row of type **SMS** exists — **note its GUID** (needed in Step 4).

## Step 2 — Entra app registration

1. In **Entra ID → App registrations → New registration**, create e.g. `019sms-relay`.
2. Create a **client secret**; record the **client id**, **tenant id**, and **secret value**.
   (Store the secret securely — you will paste it into the Function App, not into Dataverse.)

## Step 3 — Dataverse application user + roles

> This is the step people miss. The relay authenticates to Dataverse **as an application user**;
> without it (and the right roles) all callbacks fail.

1. In **Power Platform admin center → Environment → Settings → Users + permissions →
   Application users → New app user**, add the app registration from Step 2.
2. Assign security roles:
   - **Marketing Services User**
   - **Marketing Services User Extensible**

   > During this project two extra roles (*Marketing Services User Realtime Role*) were trialled
   > while diagnosing a delivery-report failure, but the real fix was the `From`-field
   > correlation (see [architecture.md](architecture.md) §6). Start with the two roles above; add
   > the Realtime role only if delivery notifications fail with a privilege error in a clean
   > tenant.

3. Confirm the app user can **read** `msdyn_consumingapplication` (the base framework looks up the
   notification URL there during delivery reports).

## Step 4 — Deploy the relay

```powershell
cd relay/Alex.O19Sms.Relay
func azure functionapp publish <your-function-app>
```

Set these **Application settings** on the Function App:

| Setting | Value |
| --- | --- |
| `Dataverse:Url` | `https://<your-env>.crm4.dynamics.com` |
| `Dataverse:ClientId` | App registration client id (Step 2) |
| `Dataverse:ClientSecret` | App registration client secret (Step 2) |
| `Channel:DefinitionId` | GUID of the `msdyn_channeldefinition` row (Step 1) |
| `Push:Secret` | A strong shared secret (also used in Step 5) |

> **Hardening:** reference the client secret and `Push:Secret` from **Azure Key Vault** rather
> than storing literals (`@Microsoft.KeyVault(SecretUri=...)`).

The relay exposes:
- `POST /api/dlr` — delivery reports.
- `POST /api/inbound` — inbound replies.

Both accept the shared secret either as `?s=<Push:Secret>` **or** the `X-019-Secret` header.

## Step 5 — Register the push URLs in the 019 panel

019 does **not** accept a per-message callback URL; you register URLs **out of band** in the 019
panel (**"שיתוף URL" / Share URL**). There is **no public 019 API** for this — it is a manual,
per-customer step.

Create **two** entries (the panel has a *URL type* dropdown):

| 019 URL type | Value |
| --- | --- |
| `dlr` | `https://<func>.azurewebsites.net/api/dlr?code=<funcKey>&s=<Push:Secret>` |
| `incoming_sms` | `https://<func>.azurewebsites.net/api/inbound?code=<funcKey>&s=<Push:Secret>` |

Notes:
- 019 **retries** on any non-200 response. The relay deliberately returns **200** for permanent
  Dataverse rejections (e.g. legacy/unknown reports) to stop infinite retries.
- If a base64 function key ends in `==`, a query-string truncation can cause `401`. Fallback:
  drop `&s=` and send the secret via the **`X-019-Secret` header** instead (the relay supports
  both).

## Step 6 — 019 IP allow-list + TLS

- Add the relay's (and, if applicable, the plug-in egress) **outbound IP** to the 019
  **authorized-IP allow-list** (019 *My Account*).
- 019 requires **TLS 1.2+** — the client already forces it.

## Step 7 — Onboard the first customer record

In CIJ, **Settings → Channels**, create an SMS channel on the **019 SMS** definition, then:

1. **Account** record: `Username`, `API token` (secured), `API base URL`
   (default `https://019sms.co.il/api`).
2. **Instance** record: `Source / sender ID` (≤ 11 chars), `Phone mode` (Israel | E.164),
   `Test mode` (on routes to `/api/test`).
3. **Activate** the channel.

## Step 8 — Validate end-to-end

| Check | Expected |
| --- | --- |
| Send a real journey SMS to a valid number | Recipient gets the SMS; CIJ shows **Sent**. |
| Wait for the DLR | CIJ moves the message to **Delivered**. |
| Relay logs (`scripts/dev/relay-logs.ps1`) | A `Dlr` invocation returning **200**, no `502`. |
| Send with no 019 credit | CIJ shows **Blocked**, reason `019Send:4 (Not enough credit)`. |
| Reply from the handset | Inbound message appears in the journey. |

> Messages sent **before** the channel was fully wired keep a raw `external_id` and cannot reach
> Delivered — always validate with a **fresh** send.

---

## Deployment checklist (copy/paste)

```
[ ] Solution imported; channel definition GUID recorded
[ ] Entra app registration created; client id + secret recorded
[ ] Dataverse application user created
[ ]   - Marketing Services User
[ ]   - Marketing Services User Extensible
[ ]   - (read access to msdyn_consumingapplication confirmed)
[ ] Function App deployed
[ ] App settings: Dataverse:Url / ClientId / ClientSecret / Channel:DefinitionId / Push:Secret
[ ] 019 panel: dlr URL registered
[ ] 019 panel: incoming_sms URL registered
[ ] 019 IP allow-list updated with relay IP
[ ] Customer account record (username + token + base URL)
[ ] Customer instance record (source + phone mode + test mode)
[ ] Channel activated
[ ] Validated: Sent → Delivered, Blocked reason, inbound reply
```

See [troubleshooting.md](troubleshooting.md) if any validation step fails.
