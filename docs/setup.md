# Setup & Onboarding

This guide covers installing the channel and onboarding a new customer. Day-to-day onboarding
is intentionally simple: **paste the customer's 019 username and API token, set the sender ID,
and activate.**

## Prerequisites

- Dynamics 365 **Customer Insights – Journeys** (real-time journeys) enabled in the environment.
- System Administrator (or System Customizer) to import the solution.
- An **019 SMS** account with:
  - A user **username** and an **API token** (created in the 019 web UI, *My Account → API*).
  - TLS 1.2+ and the relay's outbound IP added to the 019 **authorized-IP allowlist**.
  - One or more approved **sender IDs** (the `source`, ≤ 11 characters).
- An **Azure Functions** app to host the relay (for delivery reports and inbound replies).
- An **app registration** (Microsoft Entra) with a Dataverse **application user** that has the
  *Marketing Services User* and *Marketing Services User Extensible* security roles.

## 1. Import the solution

```powershell
pac auth create --url https://<your-env>.crm4.dynamics.com
./scripts/pack.ps1
./scripts/import.ps1 -Managed   # omit -Managed in your own dev environment
```

The solution installs:

- Extended entities `alex_smsaccount` (credentials) and `alex_smsinstance` (sender config).
- Three custom APIs: `alex_Outbound`, `alex_DeliveryReport`, `alex_Inbound`.
- The channel definition (type **SMS**) wired to the outbound API.
- Hebrew (1037) and English (1033) labels.

## 2. Deploy the relay

The relay receives 019's delivery-report and inbound push callbacks and forwards them to the
custom APIs.

```powershell
cd relay/Alex.O19Sms.Relay
func azure functionapp publish <your-function-app>
```

Configure these application settings on the Function App:

| Setting | Value |
| --- | --- |
| `Dataverse:Url` | `https://<your-env>.crm4.dynamics.com` |
| `Dataverse:ClientId` | App registration (client) id |
| `Dataverse:ClientSecret` | App registration client secret |
| `Channel:DefinitionId` | GUID of the imported `msdyn_channeldefinition` row |
| `Push:Secret` | A strong shared secret (also configured on 019) |

> **Security note:** the client secret and 019 token are stored as configuration / Dataverse
> columns today for simplicity. A future hardening step is to move both into **Azure Key Vault**
> and reference them (e.g. `@Microsoft.KeyVault(...)`).

The relay exposes two routes:

- `POST /api/dlr?s=<Push:Secret>` — delivery reports.
- `POST /api/inbound?s=<Push:Secret>` — inbound replies.

Register these URLs with 019 as the delivery-report and incoming-message push endpoints.

## 3. Onboard a customer (the easy part)

1. In Customer Insights – Journeys, open **Settings → Channels** and create a new SMS channel
   based on the **019 SMS** definition.
2. Create the **account** record and fill in:
   - **Username** — the customer's 019 username.
   - **API token** — the customer's 019 API token (secured column).
   - **API base URL** — leave the default `https://019sms.co.il/api` unless testing.
3. Create the **instance** record and fill in:
   - **Source / sender ID** — the approved 019 sender (≤ 11 characters).
   - **Phone mode** — *Israel* (lenient, accepts `054-1234511`, `54-1234511`, `+972541234511`)
     or *E.164* (strict, requires `+972...`).
   - **Test mode** — on to route sends through the 019 `/api/test` endpoint.
4. **Activate** the channel. You can now select it in journeys.

That's it — no code changes per customer. Each customer's credentials live entirely in their
own account/instance records.

## 4. Verify

- Send a test message from a journey; confirm the recipient receives it.
- Check the message shows a **Delivered** status once 019 posts the DLR.
- Reply from the handset; confirm the inbound message appears in the journey.

See [troubleshooting.md](troubleshooting.md) if any step fails.
