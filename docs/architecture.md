# Architecture — 019 SMS Channel for CIJ

> Technical **and** business architecture for the 019 SMS custom channel.
> Start with [solution-overview.md](solution-overview.md) for the "why"; this document is the "how".

## Contents

1. [Business architecture](#1-business-architecture)
2. [Logical components](#2-logical-components)
3. [Deployment / physical view](#3-deployment--physical-view)
4. [Data model](#4-data-model)
5. [End-to-end flows](#5-end-to-end-flows)
6. [Correlation model (`external_id`)](#6-correlation-model-external_id)
7. [Status & error mapping](#7-status--error-mapping)
8. [Multi-tenancy](#8-multi-tenancy)
9. [Security architecture](#9-security-architecture)
10. [Design decisions & trade-offs](#10-design-decisions--trade-offs)

---

## 1. Business architecture

```mermaid
flowchart TB
    M[Marketer] -->|designs| JR[Journey with SMS step]
    JR -->|runs on| CIJ[Customer Insights – Journeys]
    CIJ -->|019 SMS channel| GW[(019 SMS gateway)]
    GW -->|SMS| H[Recipient handset]
    H -->|reply / status| GW
    GW -->|DLR + inbound| CIJ
    CIJ -->|delivery + reply analytics| M

    classDef ext fill:#eef,stroke:#88a
    class GW,H ext
```

**Business capabilities delivered**

| Capability | Owner | Business value |
| --- | --- | --- |
| Outbound journey SMS via 019 | Marketing | Reuse existing 019 contract, sender IDs, credit. |
| Delivery confirmation | Marketing ops | Trustworthy funnel metrics (Sent → Delivered). |
| Failure visibility | Support | Actionable, translated reasons (no credit, blocked, kosher number…). |
| Inbound replies | Marketing | Two-way conversations inside the journey. |
| Per-customer onboarding | Delivery team | Minutes, not a project. |

## 2. Logical components

```mermaid
flowchart LR
    subgraph DV[Dataverse / CIJ]
        BASE[Base channel framework<br/>msdyn_* APIs]
        OP[OutboundPlugin<br/>alex_Outbound]
        DRP[DeliveryReportPlugin<br/>alex_DeliveryReport]
        INP[InboundPlugin<br/>alex_Inbound]
        ACC[(alex_smsaccount<br/>credentials)]
        INST[(alex_smsinstance<br/>sender config)]
    end
    subgraph AZ[Azure Functions relay]
        DLRF[Dlr function]
        INBF[Inbound function]
        GWY[DataverseGateway]
    end
    P[(019 SMS API)]

    BASE -->|payload| OP
    OP -->|resolve creds| INST --> ACC
    OP -->|HTTPS XML + Bearer| P
    P -->|DLR push| DLRF
    P -->|inbound push| INBF
    DLRF --> GWY
    INBF --> GWY
    GWY -->|alex_DeliveryReport| DRP
    GWY -->|alex_Inbound| INP
    DRP -->|msdyn_D365ChannelsNotification| BASE
    INP -->|msdyn_D365ChannelsInbound| BASE
```

| Component | Tech | Responsibility |
| --- | --- | --- |
| `OutboundPlugin` | net471 plug-in | CIJ → 019 send; credential resolve; phone format; send-error mapping. |
| `DeliveryReportPlugin` | net471 plug-in | 019 DLR → CIJ delivery notification; status mapping; `external_id` decode. |
| `InboundPlugin` | net471 plug-in | 019 inbound → CIJ inbound notification. |
| `Sms019Client` | net471 | Builds 019 XML, posts over TLS 1.2, parses response. |
| `CredentialResolver` | net471 | Walks instance → account to find username/token/source. |
| Relay `Dlr` / `Inbound` | net8 isolated Function | Absorb 019's unauthenticated callbacks; forward to Dataverse. |
| `DataverseGateway` | net8 | `ServiceClient` (client-secret) calling the custom APIs. |

## 3. Deployment / physical view

```mermaid
flowchart TB
    subgraph Customer019[019 SMS account]
        PANEL[019 panel:<br/>push-URL registration]
        API019[(019 API)]
    end
    subgraph Azure[Azure subscription]
        FUNC[Function App<br/>func-019sms-relay]
        AI[Application Insights]
        FUNC --> AI
    end
    subgraph Power[Power Platform env]
        SOL[Managed solution<br/>Alex.O19SmsChannel]
        APPUSER[Application user<br/>+ security roles]
    end
    ENTRA[Entra app registration]

    SOL -. outbound .-> API019
    PANEL -. registers .-> FUNC
    API019 -. DLR/inbound .-> FUNC
    FUNC -->|client secret| ENTRA
    ENTRA --> APPUSER
    APPUSER --> SOL
```

**Per-environment artifacts** (cannot ship in the solution): Function App + settings, Entra app
registration, Dataverse application user + roles, 019 push-URL registration, 019 IP allow-list.
See [deployment.md](deployment.md).

## 4. Data model

```mermaid
erDiagram
    msdyn_channelinstance ||--o| alex_smsinstance : "extends (msdyn_extendedentityid)"
    msdyn_channelinstanceaccount ||--o| alex_smsaccount : "extends (msdyn_extendedentityid)"
    msdyn_channelinstance ||--o{ msdyn_channelinstanceaccount : "has account"
    msdyn_channeldefinition ||--o{ msdyn_channelinstance : "defines"

    alex_smsinstance {
        string alex_source "sender ID (<=11)"
        int    alex_phonemode "Israel | E.164"
        bool   alex_testmode
    }
    alex_smsaccount {
        string alex_username "019 username"
        string alex_apitoken "019 token (secured)"
        string alex_apibaseurl "default 019sms.co.il/api"
    }
    msdyn_channeldefinition {
        string msdyn_channeltype "SMS"
        string msdyn_outboundendpointurltemplate "/alex_Outbound"
        bool   msdyn_hasdeliveryreceipt
        bool   msdyn_hasinbound
    }
```

The two extended entities hold **all** per-customer configuration. Everything else
(channel definition, custom APIs, plug-in steps) is shared, identical product schema.

## 5. End-to-end flows

### 5.1 Outbound send

```mermaid
sequenceDiagram
    participant J as Journey (CIJ)
    participant O as OutboundPlugin
    participant R as CredentialResolver
    participant C as Sms019Client
    participant P as 019 API

    J->>O: alex_Outbound(payload: To, From, Message, RequestId)
    O->>R: resolve(From → instance → account)
    R-->>O: username, token, source, phoneMode
    O->>O: normalize phone (mode), build external_id = RequestId~source
    O->>C: Send(source, phone, message, externalId)
    C->>P: POST XML + Bearer token (TLS 1.2)
    P-->>C: status, message, shipment_id
    alt status == 0
        C-->>O: Accepted(shipment_id)
        O-->>J: response Status=Sent, MessageId=shipment_id
    else status != 0
        C-->>O: Rejected(status)
        O-->>J: response Status=NotSent, Reason="019Send:<n> (<desc>)"
    end
```

`NotSent` lands in the CIJ **Blocked** bucket (message never left the gateway).

### 5.2 Delivery report (DLR)

```mermaid
sequenceDiagram
    participant P as 019
    participant F as Relay Dlr
    participant G as DataverseGateway
    participant D as DeliveryReportPlugin
    participant B as CIJ base API

    P->>F: POST /api/dlr (external_id, status, phone, shipment_id, secret)
    F->>F: validate shared secret
    F->>G: SendDeliveryReport(report JSON)
    G->>D: alex_DeliveryReport(payload)
    D->>D: decode external_id → RequestId + From(source)
    D->>D: StatusMap.ToDeliveryStatus(status)
    D->>B: msdyn_D365ChannelsNotification(From=source, Status)
    alt Dataverse rejects (legacy/unknown)
        B-->>D: fault
        D-->>F: (fault)
        F-->>P: HTTP 200 (ack, stop retries)
    else success
        B-->>D: ok
        F-->>P: HTTP 200
    end
```

Delivered → CIJ **Delivered**; anything else → **Delivery failed** with
`019Status:<n> (<desc>)`.

### 5.3 Inbound (MO) reply

```mermaid
sequenceDiagram
    participant P as 019
    participant F as Relay Inbound
    participant I as InboundPlugin
    participant B as CIJ base API

    P->>F: POST /api/inbound (message, phone=sender, dest=source, secret)
    F->>F: validate shared secret
    F->>I: alex_Inbound(payload)
    I->>B: msdyn_D365ChannelsInbound(From=phone, To=dest, Message)
    B-->>I: ok
    F-->>P: HTTP 200
```

## 6. Correlation model (`external_id`)

The base notification API requires the delivery report's **`From`** to be the **channel-instance
sender** (e.g. `LawBuddyAi`), *not* the recipient phone. But 019's DLR push only echoes the
`external_id` we set at send time — it never returns the source. So the sender is **piggy-backed**
onto `external_id`:

```mermaid
flowchart LR
    A["RequestId<br/>02dec336-…"] --> E
    S["source<br/>LawBuddyAi"] --> E
    E["Encode: RequestId~source"] -->|sent as &lt;phone id&gt;| P[(019)]
    P -->|DLR echoes external_id| D[Decode]
    D --> R2["RequestId"]
    D --> S2["From = source"]
```

- **Encode** (`OutboundPlugin`): `external_id = RequestId + "~" + source`.
- **Decode** (`DeliveryReportPlugin`): split on first `~` → `RequestId`, `From`.
- Separator `~` is URL-unreserved and never appears in GUIDs or 019 alphanumeric sources.
- **Backward compatible:** a raw `external_id` (no `~`) falls back to the reported phone; such
  legacy reports are acknowledged (HTTP 200) but cannot reach Delivered.

Implementation: `Provider019/DlrCorrelation.cs`.

## 7. Status & error mapping

Two **separate** code spaces — never conflate them:

| Stage | Source | Map | CIJ bucket | Reason format |
| --- | --- | --- | --- | --- |
| **Send** (sync) | 019 send `status` | `SendErrorMap` | **Blocked** (`NotSent`) | `019Send:<n> (<desc>)` |
| **Delivery** (async DLR) | 019 DLR `status` | `StatusMap` | **Delivered** / **Delivery failed** | `019Status:<n> (<desc>)` |

- `StatusMap.DeliveredCodes = { 0, 102 }`; everything else → `NotDelivered`.
- Same numeric code means different things in each space (e.g. send `4` = "no credit";
  DLR `4` = "failed – cellular"). Keeping two dictionaries is intentional.

```mermaid
flowchart TB
    SEND{019 send status} -->|0| SENT[CIJ: Sent]
    SEND -->|!=0| BLK[CIJ: Blocked<br/>019Send:n]
    SENT --> DLR{019 DLR status}
    DLR -->|0 or 102| DLV[CIJ: Delivered]
    DLR -->|other| FAIL[CIJ: Delivery failed<br/>019Status:n]
    SENT -.->|no DLR ever| STUCK[Stays Sent]
```

> A format-valid but non-existent number is accepted by 019 (`Sent`) and the carrier may never
> return a DLR — so it can remain **Sent** indefinitely. This is normal SMS-industry behaviour,
> not a defect.

## 8. Multi-tenancy

One codebase + one relay can serve many customers:

- **Send** uses the customer's own credentials, resolved from *their* instance/account records.
- **Callbacks** are correlated by data the base framework already trusts: `external_id`
  (carries `RequestId` + source), the channel definition id, and the `OrganizationId`.
- The relay forwards to whichever environment its `Dataverse:Url` points at; for many tenants you
  run one relay per environment, or a shared relay keyed by configuration.

No tenant identity is hard-coded; adding a customer is **data only**.

## 9. Security architecture

```mermaid
flowchart LR
    P[(019)] -->|"shared secret (?s= or X-019-Secret) + IP allow-list + TLS1.2"| F[Relay]
    F -->|client secret / managed identity| E[Entra app reg]
    E --> U[App user + least-priv roles]
    U --> DV[Dataverse]
    OP[OutboundPlugin] -->|Bearer token from secured column| P
```

| Control | Mechanism |
| --- | --- |
| 019 → relay auth | Shared secret (`?s=` or `X-019-Secret`) + 019 IP allow-list + TLS 1.2. |
| Relay → Dataverse | Entra app registration → application user with least-privilege roles. |
| 019 token at rest | **Secured Dataverse column** (field-level security). |
| Plug-in → 019 | `Authorization: Bearer <token>`, TLS 1.2 forced. |
| Hardening path | Move secrets to **Azure Key Vault** (`@Microsoft.KeyVault(...)`). |

**Prompt-injection / abuse note:** the relay treats all 019 push fields as untrusted input —
it validates the shared secret first and only forwards well-formed payloads to typed custom APIs;
it never executes provider-supplied content.

## 10. Design decisions & trade-offs

| Decision | Why | Trade-off |
| --- | --- | --- |
| **Relay (Function) for callbacks** | 019 pushes are unauthenticated form-POSTs; Dataverse needs authenticated typed calls. | One extra piece of Azure infra per environment. |
| **019 XML for send** | Lets each recipient carry `<phone id="external_id">` for correlation. | XML rather than the simpler JSON send. |
| **Sender encoded in `external_id`** | 019 DLR never returns the source, but CIJ requires it. | `external_id` is slightly longer; needs encode/decode. |
| **Two status dictionaries** | Send and DLR code spaces differ. | Two maps to maintain. |
| **Credentials as Dataverse data** | Zero-code onboarding, multi-tenant. | Token in a secured column until Key Vault upgrade. |
| **Ack (200) on permanent DLR rejects** | Stop 019's infinite retry storm for legacy/unknown reports. | Such reports are dropped (cannot become Delivered). |
| **Managed solution per customer** | ISV distribution, clean upgrades. | Per-environment relay + identity still manual. |

---

*See [developer.md](developer.md) for code-level details, [deployment.md](deployment.md) for the
environment runbook, and [operations.md](operations.md) for day-2 operations.*
