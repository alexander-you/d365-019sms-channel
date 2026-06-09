# Solution Overview — 019 SMS Channel for Dynamics 365 Customer Insights – Journeys

> **Audience:** decision makers, solution architects, and onboarding teams.
> **Purpose:** explain *what* the solution does, *why* it exists, and *how* the pieces fit —
> before diving into the technical detail in [architecture.md](architecture.md).

---

## 1. The problem

Dynamics 365 **Customer Insights – Journeys** (CIJ) sends SMS only through the SMS providers
Microsoft ships out of the box (Twilio, Azure Communication Services, TeleSign, Infobip…).
None of them is **019 SMS**, the leading Israeli SMS gateway that most Israeli organizations
already use because of:

- Local sender-ID (alphanumeric source) registration and Israeli regulatory compliance.
- Hebrew message handling.
- Existing commercial contracts, credit, and number pools.

Without a custom channel, an Israeli customer running CIJ cannot use their existing 019 account
for journey SMS — they would have to buy a second, foreign gateway and re-approve sender IDs.

## 2. The solution in one sentence

A **custom SMS channel** that plugs 019 SMS into CIJ as a first-class sender, so journeys send
through 019, **delivery reports** and **inbound replies** flow back into CIJ analytics, and
onboarding a new customer is just **"paste the 019 username + API token."**

## 3. What it delivers

| Capability | Result in CIJ |
| --- | --- |
| **Outbound SMS** | Journey SMS steps send through the customer's 019 account. |
| **Delivery reports (DLR)** | Messages move `Sent → Delivered` / `Delivery failed` with a human-readable reason. |
| **Send rejections** | Provider rejections (no credit, bad token, unapproved sender) appear as **Blocked** with a clear reason. |
| **Inbound (MO) replies** | Customer replies are routed back into the journey. |
| **Multi-tenant** | Each customer's credentials live on their own Dataverse record — one codebase, many tenants. |
| **Hebrew + English UI** | Admin forms and fields are localized (1037 + 1033). |
| **Configurable phone rules** | Israel-lenient (`054-…`, `+972…`) or strict E.164 per channel. |

## 4. Why this design — the advantages

### Simplicity for the operator
- **Zero code per customer.** Credentials and sender ID are *data*, not config files or
  redeploys. Onboarding is a 2-minute form.
- **Native CIJ experience.** Marketers pick "019 SMS" like any other channel; they never see the
  plumbing.

### Robustness
- **Decoupled relay.** 019's unauthenticated callbacks (DLR + inbound) are absorbed by a small
  Azure Function that authenticates to Dataverse — the provider never touches Dataverse directly.
- **Idempotent correlation.** Each message carries the CIJ `RequestId` end-to-end, so delivery
  reports always map back to the exact journey message.
- **Clear failure semantics.** Send-time errors and delivery-time errors are mapped to the
  correct CIJ bucket (Blocked vs Delivery failed) with translated, human-readable reasons.

### Multi-tenant economics (ISV-ready)
- One managed solution + one relay can serve **many customers**. Correlation is by data
  (`external_id`, channel definition, organization id), not by per-tenant code.
- Distributable as a **managed solution** per customer environment.

### Security posture
- 019 API token stored in a **secured Dataverse column** (field-level security).
- Relay protected by a **shared secret** + IP allow-list; 019 enforces **TLS 1.2+** and an
  **authorized-IP allow-list**.
- A documented upgrade path to **Azure Key Vault** for secrets.

## 5. The three moving parts

```mermaid
flowchart LR
    subgraph CIJ[Dynamics 365 CIJ]
        direction TB
        J[Journey SMS step]
        PL[019 plug-ins]
    end
    subgraph REL[Azure Functions relay]
        direction TB
        F[Dlr / Inbound]
    end
    P[(019 SMS gateway)]

    J --> PL
    PL -->|send| P
    P -->|DLR + inbound| F
    F --> PL
    PL -->|status + replies| J
```

1. **Plug-ins** (inside Dataverse) — translate between CIJ and 019, resolve credentials, format
   phone numbers, and map statuses.
2. **Relay** (Azure Functions) — receives 019's delivery-report and inbound push callbacks and
   forwards them into Dataverse securely.
3. **019 gateway** — the actual SMS provider.

For the full technical breakdown, message contracts, and sequence diagrams, see
[architecture.md](architecture.md).

## 6. Operating model at a glance

| Activity | Who | How often | Reference |
| --- | --- | --- | --- |
| Install solution + relay | Implementer | Once per environment | [deployment.md](deployment.md) |
| Onboard a customer (token + sender) | Admin | Per customer | [setup.md](setup.md) §3 |
| Register push URLs in 019 panel | Admin | Per customer | [deployment.md](deployment.md) §5 |
| Monitor delivery + errors | Operator | Day-to-day | [operations.md](operations.md) |
| Diagnose a failure | Support | As needed | [troubleshooting.md](troubleshooting.md) |

## 7. What is *not* in the box (per-environment setup)

These are **infrastructure / identity** items that cannot travel inside a Dataverse solution and
must be configured once per environment — see [deployment.md](deployment.md):

- The **Azure Functions relay** and its application settings.
- The **app registration** + **Dataverse application user** and its security roles.
- The **push-URL registration** in the 019 panel (`dlr` + `incoming_sms`).
- The relay's outbound **IP** added to the 019 allow-list.

> **Rule of thumb:** the solution carries *all logic and schema*; the environment carries
> *identity, secrets, and the relay*.
