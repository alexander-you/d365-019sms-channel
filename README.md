# 019 SMS — Custom Channel for Dynamics 365 Customer Insights – Journeys

A multi‑tenant **custom SMS channel** that connects the Israeli SMS provider
**[019 SMS](https://019sms.co.il)** to **Dynamics 365 Customer Insights – Journeys** (CIJ).

Onboarding a new customer is a single action: **paste their 019 username + API token**.
No code changes, no redeploy.

> **New here?** Read the [solution overview](docs/solution-overview.md) and
> [architecture](docs/architecture.md). Full engineering plan: [PLAN.md](PLAN.md).

## Capabilities

- ✅ **Outbound SMS** from CIJ journeys through the 019 gateway.
- ✅ **Delivery reports (DLR)** pushed back into CIJ analytics.
- ✅ **Inbound (MO) replies** routed into CIJ.
- ✅ **Multi‑tenant**: credentials live on a Dataverse record per customer.
- ✅ **Configurable phone handling**: Israel‑only (lenient) or strict E.164.
- ✅ **Hebrew + English** admin UI.

## How it works

```mermaid
flowchart LR
    subgraph CIJ[Dynamics 365 CIJ]
        J[Journey SMS step] --> PL[019 plug-ins]
    end
    PL -->|send| P[(019 SMS gateway)]
    P -->|DLR + inbound| F[Azure Functions relay]
    F --> PL
    PL -->|status + replies| J
```

1. **Plug-ins** (in Dataverse) translate between CIJ and 019, resolve per-customer credentials,
   format phone numbers, and map statuses.
2. **Relay** (Azure Functions) absorbs 019's delivery-report and inbound push callbacks and
   forwards them securely into Dataverse.
3. **019 gateway** is the SMS provider.

See [docs/architecture.md](docs/architecture.md) for full diagrams and message contracts.

## Documentation

| Doc | For | Covers |
|-----|-----|--------|
| [Solution overview](docs/solution-overview.md) | Decision makers | Problem, solution, business value. |
| [Architecture](docs/architecture.md) | Architects / engineers | Business + technical architecture, flows, decisions. |
| [Deployment](docs/deployment.md) | Implementers | Per-environment runbook + checklist. |
| [Setup & onboarding](docs/setup.md) | Admins | Install + paste-the-token onboarding. |
| [Operations](docs/operations.md) | Operators | Statuses, monitoring, routine tasks. |
| [Troubleshooting](docs/troubleshooting.md) | Support | Symptom → cause → fix. |
| [Developer guide](docs/developer.md) | Developers | Code, contracts, build, extend. |

Full index: [docs/README.md](docs/README.md).

## Repository layout

| Path | Contents |
|------|----------|
| `src/Alex.O19Sms.Plugins/` | Dataverse plug‑ins (net471): outbound, delivery‑report, inbound; 019 client; contracts; phone utils. |
| `solution/Alex.O19SmsChannel/` | Dataverse solution (entities, forms, custom APIs, message part, channel definition). |
| `relay/Alex.O19Sms.Relay/` | Azure Functions relay for 019 DLR + inbound push callbacks. |
| `scripts/` | `build.ps1`, `pack.ps1`, `import.ps1`. |
| `docs/` | Admin setup, developer guide, troubleshooting. |
| `PLAN.md` | Full design & delivery plan. |

## Quick start (developer)

```powershell
# 1. Build the plug‑in assembly (copies the DLL into the solution)
./scripts/build.ps1

# 2. Pack the Dataverse solution (managed + unmanaged)
./scripts/pack.ps1

# 3. Import into your CIJ environment
./scripts/import.ps1
```

> **Just want to install it?** Download pre-built packages from the
> [latest Release](../../releases/latest) — `Alex.O19SmsChannel_managed.zip` (production) and
> `Alex.O19SmsChannel_unmanaged.zip` (development).

See [docs/setup.md](docs/setup.md) for the **admin onboarding** flow (paste token + configure push URLs).

## Security

- The 019 API token is stored in a **secured Dataverse column** (field‑level security).
  A **future upgrade to Azure Key Vault** is documented in [docs/setup.md](docs/setup.md).
- The relay is protected by a **shared secret** + IP allow‑list; 019 requires **TLS 1.2+**
  and an **authorized‑IP allow‑list** on the account.

## Publisher

Prefix **`alex`** (publisher *Alexander Yurpolsky*). Logical names: `alex_smsaccount`,
`alex_smsinstance`, custom APIs `alex_Outbound` / `alex_DeliveryReport` / `alex_Inbound`.

## License

[MIT](LICENSE).
