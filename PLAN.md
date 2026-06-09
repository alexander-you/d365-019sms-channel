# 019 SMS — Custom Channel for Dynamics 365 Customer Insights – Journeys

> An advanced, multi‑tenant **custom SMS channel** that plugs the Israeli SMS provider
> **019 SMS** (`019sms.co.il`) into **Dynamics 365 Customer Insights – Journeys** (CIJ).
> Onboarding a new customer is reduced to a single action: **paste their 019 username + API token**.

This document is the engineering plan. It is written so the resulting repository can be
published to GitHub as a clean, reusable, ISV‑grade solution.

---

## 1. Background & sources studied

### 1.1 Dynamics 365 CIJ — custom channel model
A custom channel is a **Dataverse solution** made of up to seven components
([Microsoft docs](https://learn.microsoft.com/en-us/dynamics365/customer-insights/journeys/real-time-marketing-extend-outreach-custom-channels)):

| # | Component | SMS channel | Notes |
|---|-----------|-------------|-------|
| 1 | **Channel instance** entity (extends `msdyn_channelinstance`) | Required | Represents a *sender* (the 019 `source`). |
| 2 | **Channel instance account** entity (extends `msdyn_channelinstanceaccount`) | Required (SMS only) | Holds **019 credentials**. 1:N to instances. |
| 3 | **Message parts** (`msdyn_channelmessagepart`) | Required | SMS = exactly **one** part: `msdyn_name = "text"`, `msdyn_type = 192350000`. |
| 4 | Localization for admin UI | Optional | |
| 5 | Message editor UI | Not allowed for SMS | Native CIJ SMS editor is used. |
| 6 | **Custom APIs** (outbound / delivery report / inbound) | Required (outbound) | Entry points executed as plug‑ins. |
| 7 | **Channel definition** (`msdyn_channeldefinition`) | Required | Wires everything together. |

**Runtime contracts** ([Microsoft docs](https://learn.microsoft.com/en-us/dynamics365/customer-insights/journeys/real-time-marketing-custom-channel-custom-api)):

- **Outbound custom API** — one input `payload` (JSON), one output `response` (JSON).
  - `payload`: `ChannelDefinitionId`, `RequestId`, `IdempotencyId`, `From`, `To`,
    `Message` (`Dictionary<string,string>`, keyed by message‑part name → for us `"text"`),
    `MarketingAppContext` (`CustomerJourneyId`, `UserId`, `UserEntityType`, `IsTestSend`).
  - `response`: `ChannelDefinitionId`, `MessageId` (optional), `RequestId`,
    `Status` (`Sent` | `NotSent`), `Details` (`Reason`, `Message`).
- **Delivery report** — your relay calls the base API **`msdyn_D365ChannelsNotification`**
  with `notificationPayLoad`: `ChannelDefinitionId`, `RequestId`, `MessageId`, `From`,
  `OrganizationId`, `Status` (`Delivered` | `NotDelivered`), `Details`.
- **Inbound** — your relay calls the base API **`msdyn_D365ChannelsInbound`** with
  `inboundPayLoad`: `ChannelDefinitionId`, `To`, `From`, `OrganizationId`, `Message{ text }`.
- ⚠️ **Plug‑ins have a hard 20‑second timeout.** Outbound HTTP to 019 must be fast; on timeout
  CIJ retries, so the outbound path must be **idempotent** (use `IdempotencyId`).

Reference: the official **`SampleSmsChannel`** solution (extracted in `./SampleSmsChannel/`) is
our structural template — `OutboundPlugin`, `InboundPlugin`, `DeliveryReportPlugin`, the
`Payload`/`Response` contracts, the custom‑API XML, and the two extended entities.

### 1.2 019 SMS API (`https://docs.019sms.co.il`)
- **Endpoint:** `POST https://019sms.co.il/api` — validation/dry‑run endpoint `POST https://019sms.co.il/api/test`.
- **Format:** JSON or XML (`Content-Type: application/json` or `application/xml`).
- **Auth:** header `Authorization: Bearer <TOKEN>`. The first token is created in the 019 web UI
  (shown once); additional tokens via API. **Max 5 active tokens/user.**
- **Hard requirements:** TLS **1.2+** and an **authorized‑IP allowlist**
  (My Account → *Enable Authorized IP Address Check*).
- **Send SMS** (`sms` object): `user.username`, `source` (≤ 11 chars, the sender ID),
  `destinations.phone` (the `id` attribute is the **external id** used later for DLR correlation),
  `message` (≤ 1005 chars). Phones: `05XXXXXXXX` / `5XXXXXXX`; `includes_international=1` for non‑IL.
- **Send response:** `status` (`0` = accepted), `message`, `shipment_id`.
- **Push DLR** → posts `application/x-www-form-urlencoded` to *your* URL:
  `external_id, status, he_message, en_message, date, phone, operator, shipment_id`.
  Status `102` = delivered; `101/105/106/107/109–132` = not delivered; `-1` = sent (no confirmation).
- **Push incoming** → posts `message, date, phone` (sender), `dest` (our source) to *your* URL.
- **Key error codes:** `0` ok · `3` bad creds/invalid token · `10` expired token ·
  `11` token mismatch (use newer) · `4`/`12` no credit/money · `9` bad destination length ·
  `515` unverified source.

---

## 2. Goals & non‑goals

**Goals**
- A production‑grade custom **SMS** channel that sends through 019 from CIJ journeys.
- **Full capability surface:** outbound send, delivery receipts (DLR), and inbound (MO) replies.
- **Multi‑tenant onboarding:** a customer is live after pasting *username + API token* — **no code, no redeploy**.
- Clean, documented, automatable, **GitHub‑ready** repo (managed + unmanaged solution, CI, scripts).

**Non‑goals (v1)**
- WhatsApp / Email / TTS / OTP (019 supports them; out of scope for the SMS channel).
- Two‑way conversational journeys beyond the standard inbound keyword flow.

### 2.1 Confirmed decisions
| Topic | Decision |
|-------|----------|
| **Relay** | **Azure Functions** (DLR + inbound). |
| **Token storage** | **Dataverse secured column**, easily updated when onboarding a channel. *Future upgrade path to Azure Key Vault documented in the repo.* |
| **Distribution** | **Managed solution installed per customer environment (ISV).** |
| **Phone handling** | **Configurable per channel** (`o19_phonemode`): **Israel‑only** (accept `054-1234511`, `54-1234511`, `+972541234511` and normalize) or **E.164** (require `+972…`, reject non‑E.164). |
| **Admin UI language** | **Hebrew required up front** (locale `1037`) → the localization component (step #4) is **in‑scope now**, not optional. |
| **First target environment** | `https://demo-contact-center-en.crm4.dynamics.com/` |

---

## 3. Target architecture

```mermaid
flowchart LR
  subgraph CIJ["Customer Insights – Journeys (Dataverse)"]
    J[Journey / SMS tile] --> OAPI["Outbound Custom API\n(o19_Outbound)"]
    OAPI --> OP[[OutboundPlugin]]
    DR_API["msdyn_D365ChannelsNotification"]
    IN_API["msdyn_D365ChannelsInbound"]
    CFG[("Channel instance + account\n(019 username + token)")]
    OP -. reads creds .-> CFG
  end

  OP -- "POST /api (Bearer token)" --> P019["019 SMS Gateway"]
  P019 -- "SMS" --> Phone((Recipient))

  Phone -- "reply (MO)" --> P019
  P019 -- "push DLR (form-url)" --> RLY[/"Relay: Azure Function\n(or Power Automate)"/]
  P019 -- "push incoming (form-url)" --> RLY
  RLY -- "notificationPayLoad" --> DR_API
  RLY -- "inboundPayLoad" --> IN_API
```

- **Outbound** is a synchronous Dataverse plug‑in → 019 `POST /api`.
- **DLR & inbound** are *push* from 019. Because 019 push is **unauthenticated form‑urlencoded**,
  it cannot call Dataverse custom APIs directly. A thin **relay** receives the push, authenticates
  to Dataverse (app registration / application user), maps the payload, and invokes the base APIs.
- Relay options: **Azure Function** (recommended, robust, IP‑restrictable) or **Power Automate**
  HTTP‑trigger flow (low‑code alternative shipped as a solution).

---

## 4. The multi‑tenant credential model (the "just paste the token" experience)

We deliberately choose **`msdyn_channeltype = SMS`** (not `Custom`) so we inherit CIJ's native SMS
wizard, the account‑level credential model, inbound, and DLR.

Two extended entities (publisher prefix **`o19`**):

| Entity | Extends | Fields | Purpose |
|--------|---------|--------|---------|
| `o19_smsaccount` | `msdyn_channelinstanceaccount` | `o19_username` (text), `o19_apitoken` (**secured** text), `o19_pushsecret` (text, optional), `o19_apibaseurl` (text, default `https://019sms.co.il/api`) | One 019 **account** = one customer's credentials. |
| `o19_smsinstance` | `msdyn_channelinstance` | `o19_source` (text ≤ 11), `o19_testmode` (bool), `o19_phonemode` (choice: `Israel` \| `E164`) | One **sender ID** + its phone‑handling mode. N senders per account. |

All user‑facing labels (entities, fields, forms, the SMS wizard step, choices) are localized to
**Hebrew (`1037`)** and English (`1033`).

Onboarding a customer becomes:
1. In CIJ → **Settings → Channels → SMS**, choose provider **“019 SMS”**.
2. Paste **019 username + API token** (creates one `o19_smsaccount`).
3. Add one or more **sender IDs** (creates `o19_smsinstance` rows).
4. (Once) point the 019 push URLs (DLR + incoming) at the relay for that environment.

> The plug‑in resolves credentials **at runtime** from `From` (sender/source) →
> `msdyn_channelinstance` → `msdyn_channelinstanceaccount` → `o19_smsaccount` → token.
> Nothing is hard‑coded, so the **same managed solution serves every customer**.

**Distribution to many customers (ISV mode):** ship a **managed solution**. Each customer imports
it into their own environment and pastes their own 019 token. The relay is deployed **once per
environment** (or as a shared multi‑tenant Function keyed by `OrganizationId`).

---

## 5. Component design

### 5.1 Outbound plug‑in (`o19_Outbound` custom API)
1. Deserialize `payload`.
2. Resolve credentials (query described above); read `o19_username`, `o19_apitoken`,
   `o19_apibaseurl`, instance `o19_source`, `o19_testmode`.
3. **Normalize / validate `To`** according to `o19_phonemode`:
   - **Israel‑only:** accept `054-1234511`, `54-1234511`, `+972541234511`, `0541234511`, etc.; strip
     separators, convert `+972`/`972` → leading `0`, output `05XXXXXXXX`.
   - **E.164:** require `^\+[1-9]\d{6,14}$`. If it doesn't match → short‑circuit to
     `Status = "NotSent"`, `Details.Reason = "InvalidPhoneFormat"` (the message is **not** sent).
     Set `includes_international=1` for non‑Israeli numbers.
   > **Enforcement note:** Dataverse model‑driven forms can't enforce a regex on a free‑text column
   > server‑side; hard enforcement lives in the **outbound plug‑in** (above). A client‑side form
   > script can additionally warn the admin at data‑entry time, but the plug‑in is the source of truth.
4. Build the 019 JSON request:
   ```json
   {
     "sms": {
       "user": { "username": "<o19_username>" },
       "source": "<From / o19_source>",
       "destinations": { "phone": [ { "id": "<RequestId>", "_content": "<normalized To>" } ] },
       "message": "<Message[\"text\"]>"
     }
   }
   ```
   `id = RequestId` (or `IdempotencyId`) is what 019 echoes back in the DLR `external_id` →
   our correlation key.
5. `POST` to `o19_apibaseurl` (or `/api/test` when `o19_testmode`), header `Authorization: Bearer <token>`,
   with a tight timeout (≤ ~10 s to stay under the 20 s plug‑in budget).
6. Map the response:
   - `status == 0` → `Status = "Sent"`, `MessageId = shipment_id`.
   - otherwise → `Status = "NotSent"`, `Details = { Reason: "<019 status>", Message: "<019 message>" }`.
7. Serialize to `response`. **Idempotency:** if a retry arrives with a seen `IdempotencyId`, return the
   cached result instead of re‑sending.

### 5.2 Delivery‑report relay
- Receives 019 DLR push (form‑urlencoded).
- Maps `status` → CIJ status: `102` → `Delivered`; `101/103/104/105/106/107/108/109–132/-1` → `NotDelivered`
  (carry `he_message`/`en_message` into `Details`).
- Builds `notificationPayLoad` (`RequestId = external_id`, `MessageId = shipment_id`,
  `ChannelDefinitionId`, `OrganizationId`) and calls **`msdyn_D365ChannelsNotification`**.
- A `DeliveryReportPlugin` custom API (mirroring the sample) can also wrap this call inside Dataverse.

### 5.3 Inbound relay
- Receives 019 incoming push (`message`, `phone` = sender C2, `dest` = our C1 source).
- Builds `inboundPayLoad` (`To = dest`, `From = phone`, `Message = { "text": message }`,
  `ChannelDefinitionId`, `OrganizationId`) and calls **`msdyn_D365ChannelsInbound`**.

### 5.4 Channel definition (`msdyn_channeldefinition`)
```
msdyn_channeltype                         = SMS
msdyn_outboundendpointurltemplate         = /o19_Outbound
msdyn_hasinbound                          = 1
msdyn_hasdeliveryreceipt                  = 1
msdyn_supportsaccount                     = 1            (must be true for SMS)
msdyn_channeldefinitionexternalentity     = o19_smsinstance
msdyn_channeldefinitionexternalformid     = <form GUID>
msdyn_channeldefinitionaccountexternalentity   = o19_smsaccount
msdyn_channeldefinitionaccountexternalformid   = <form GUID>
```
Plus the single `text` message part (`msdyn_type = 192350000`). All GUIDs lowercase.

---

## 6. Security

- **Secrets (v1):** store `o19_apitoken` in a **secured Dataverse column** (field‑level security) so an
  admin can update it in seconds when onboarding. **Future upgrade (documented in the repo):** move the
  token to **Azure Key Vault** referenced from the relay/plug‑in. Never commit tokens.
- **019 requirements:** enforce TLS 1.2+ and register the relay/plug‑in egress IPs in the 019
  **authorized‑IP allowlist**.
- **Relay hardening:** 019 push has no auth → protect the relay with a **shared secret** query
  param (`o19_pushsecret`) **and** an IP allowlist; reject anything else.
- **Dataverse access:** relay uses an **app registration** mapped to an **application user** with the
  minimum roles (incl. **Marketing Services User Extensible** Read on the extended entities, per docs).
- **OWASP:** validate/escape all push input, enforce size limits, rate‑limit the relay, log without secrets.

---

## 7. Proposed repository layout (GitHub‑ready)

```
019sms-d365-channel/
├─ README.md                      # overview, screenshots, quick start
├─ PLAN.md                        # this document
├─ LICENSE
├─ .gitignore                     # bin/obj/.vs/*.zip
├─ .github/workflows/build.yml    # build plugins + pack solution + artifact
├─ src/
│  └─ O19Sms.Plugins/             # C# plug-ins (net471), contracts, 019 client, phone utils
│     ├─ Outbound/OutboundPlugin.cs
│     ├─ DeliveryReport/DeliveryReportPlugin.cs
│     ├─ Inbound/InboundPlugin.cs
│     ├─ Channel/ (Payload, Response, MarketingAppContext)
│     └─ Provider019/ (Sms019Client, PhoneNumberFormatter, StatusMap)
├─ solution/
│  └─ O19SmsChannel/unmanaged/    # Dataverse solution (entities, forms, custom APIs, channel def, message part)
├─ relay/
│  └─ O19Sms.Relay/               # Azure Function (DLR + inbound) — or /relay/flows for Power Automate
├─ scripts/
│  ├─ build.ps1                   # dotnet build plugins
│  ├─ pack.ps1                    # pac solution pack (Both)
│  └─ import.ps1                  # pac auth + pac solution import
└─ docs/
   ├─ setup.md                    # admin onboarding (paste token) + push URL config
   ├─ developer.md                # build/pack/deploy
   └─ troubleshooting.md          # 019 + CIJ status/error mapping
```

Build/pack (per Microsoft docs):
```powershell
dotnet build src/O19Sms.Plugins -c Release         # copies DLL into solution/.../PluginAssemblies
pac solution pack --zipfile out/O19SmsChannel.zip `
  -f solution/O19SmsChannel/unmanaged --packagetype Both
pac solution import --path out/O19SmsChannel.zip
```

---

## 8. Delivery phases / checklist

- [ ] **Phase 0 — Repo bootstrap:** create the layout above, copy the sample as a starting skeleton, rename to `o19`/`O19Sms`, add README/LICENSE/.gitignore/CI.
- [ ] **Phase 1 — Schema:** define `o19_smsaccount` + `o19_smsinstance` entities (incl. `o19_phonemode`), Hebrew + English **localized** forms/labels, relationships, message part, localization component (#4), and the channel definition; register the publisher prefix.
- [ ] **Phase 2 — Outbound:** implement the 019 client, phone normalization, status mapping, credential resolution, idempotency; unit‑test against `/api/test`.
- [ ] **Phase 3 — Relay:** Azure Function for DLR + inbound, app‑registration auth, shared‑secret + IP allowlist.
- [ ] **Phase 4 — Packaging:** build + `pac solution pack` (managed & unmanaged), wire CI artifact.
- [ ] **Phase 5 — Deploy & connect:** auth to the Dataverse/CIJ env, import the solution, configure the 019 account + push URLs, run an end‑to‑end journey send + DLR + inbound test.
- [ ] **Phase 6 — Hardening & docs:** secured token storage, retries/telemetry, admin & developer docs, publish to GitHub (and optionally AppSource/Marketplace).

---

## 9. Decisions (all resolved)

- **Publisher prefix:** **`alex`** (publisher `alexander_yurpolsky`). Baked into every entity/field
  logical name (`alex_smsaccount`, `alex_smsinstance`, custom APIs `alex_Outbound` /
  `alex_DeliveryReport` / `alex_Inbound`).
- Relay = Azure Functions · token = secured Dataverse column (Key Vault later) ·
  distribution = managed per‑customer · phone = configurable Israel/E.164 · UI = Hebrew + English ·
  first environment = `https://demo-contact-center-en.crm4.dynamics.com/`.

---

## 10. Build status (offline work complete)

All code that can be authored and compiled without a live environment is **done and building**:

- `src/Alex.O19Sms.Plugins` — signed net471 assembly; Outbound / DeliveryReport / Inbound
  plug-ins, credential resolver, 019 XML client, phone formatter, status map, JSON contracts.
- `relay/Alex.O19Sms.Relay` — net8 isolated Azure Functions (`Dlr`, `Inbound`), shared-secret
  validation, Dataverse gateway calling the custom APIs.
- `scripts/` (`build.ps1`, `pack.ps1`, `import.ps1`), `.github/workflows/build.yml`,
  `docs/` (setup, developer, troubleshooting).

---

## 11. Phase 5 — Live provisioning runbook (do together in the cloud)

The Dataverse solution must be provisioned against the live environment because the custom APIs
reference **plug-in-type GUIDs** generated when the assembly is registered, and the assembly
metadata embeds our specific signed DLL. Sequence:

1. **Select environment & create solution**
   ```powershell
   pac auth select --index <demo-contact-center-en>
   pac solution init --publisher-name alexander_yurpolsky --publisher-prefix alex `
     --outputDirectory solution/Alex.O19SmsChannel
   pac solution add-reference --path src/Alex.O19Sms.Plugins
   ```
2. **Register the plug-in assembly** (gives real plugin-type GUIDs)
   ```powershell
   pac plugin push --pluginFile src/Alex.O19Sms.Plugins/bin/Release/net471/Alex.O19Sms.Plugins.dll
   ```
   or use the Plugin Registration Tool, adding the assembly to the `alex` solution.
3. **Create the two extended entities** (in the maker portal or via Web API), both extending the
   base channel entities through the polymorphic `msdyn_extendedentityid` lookup:
   - `alex_smsaccount` (extends `msdyn_channelinstanceaccount`): `alex_username`,
     `alex_apitoken` (secured), `alex_apibaseurl` (default `https://019sms.co.il/api`),
     `alex_pushsecret`.
   - `alex_smsinstance` (extends `msdyn_channelinstance`): `alex_source` (≤11),
     `alex_testmode` (bool), `alex_phonemode` (choice: Israel / E.164).
   - Add Hebrew (1037) + English (1033) labels on every entity/field/form.
4. **Create the three custom APIs**, each bound to its plug-in type, request param `payload`
   (string), response prop `response` (string): `alex_Outbound`, `alex_DeliveryReport`,
   `alex_Inbound`.
5. **Create the channel definition** (`msdyn_channeldefinition`): `msdyn_channeltype = SMS`,
   `msdyn_outboundendpointurltemplate = /alex_Outbound`, `msdyn_hasinbound = 1`,
   `msdyn_hasdeliveryreceipt = 1`, `msdyn_supportsaccount = 1`, external entity + form GUIDs.
6. **Verify base lookup names** (`Schema.cs` flags) against live metadata; correct if needed.
7. **Export & unpack** into the repo so the solution is source-controlled:
   ```powershell
   pac solution export --name alex_O19SmsChannel --managed false --path out/export.zip
   pac solution unpack --zipfile out/export.zip --folder solution/Alex.O19SmsChannel/unmanaged --packagetype Unmanaged
   ```
8. **Deploy the relay**, configure 019 account + push URLs, then run the end-to-end test
   (journey send → DLR → inbound) per `docs/setup.md`.

---

### Next step
Connect to `https://demo-contact-center-en.crm4.dynamics.com/` and walk the Phase 5 runbook
above together.
