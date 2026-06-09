# Developer Guide

This document explains how the channel is built so you can extend or maintain it.

## Architecture

```mermaid
flowchart LR
    subgraph CIJ[Customer Insights - Journeys]
        J[Journey] -->|alex_Outbound| OP[Outbound plug-in]
    end
    OP -->|XML + Bearer token| P019[(019 SMS API)]
    P019 -->|DLR push| RLY
    P019 -->|inbound push| RLY
    subgraph AZ[Azure Functions relay]
        RLY[Dlr / Inbound functions]
    end
    RLY -->|alex_DeliveryReport| DRP[DeliveryReport plug-in]
    RLY -->|alex_Inbound| INP[Inbound plug-in]
    DRP -->|msdyn_D365ChannelsNotification| CIJ
    INP -->|msdyn_D365ChannelsInbound| CIJ
```

## Repository layout

| Path | Purpose |
| --- | --- |
| `src/Alex.O19Sms.Plugins` | Signed Dataverse plug-in assembly (net471). |
| `relay/Alex.O19Sms.Relay` | Azure Functions relay (net8 isolated). |
| `solution/Alex.O19SmsChannel/unmanaged` | Unpacked Dataverse solution source. |
| `scripts` | `build.ps1`, `pack.ps1`, `import.ps1`. |
| `docs` | Setup, developer and troubleshooting guides. |

## Plug-ins

All three plug-ins live in one signed assembly and are registered as custom-API handlers.

- **`OutboundPlugin`** (`alex_Outbound`): reads the `payload` input, resolves credentials from
  the instance/account records by sender, normalizes the phone number, sends via the 019 API,
  and writes a `response` describing `Sent` / `NotSent`.
- **`DeliveryReportPlugin`** (`alex_DeliveryReport`): translates a provider DLR into the base
  API `msdyn_D365ChannelsNotification` (`notificationPayLoad`).
- **`InboundPlugin`** (`alex_Inbound`): translates a provider inbound message into the base API
  `msdyn_D365ChannelsInbound` (`inboundPayLoad`).

### Credential resolution

`CredentialResolver` walks: `alex_smsinstance` (matched on `alex_source`) → base
`msdyn_channelinstance` (via `msdyn_extendedentityid`) → its account → base
`msdyn_channelinstanceaccount` → its `msdyn_extendedentityid` → `alex_smsaccount` credentials.
This keeps every customer's credentials data-driven with no code change.

### 019 client

`Sms019Client` posts **XML** (not JSON) so each recipient can carry
`<phone id="...">number</phone>`, where the id is the CIJ `RequestId`. 019 echoes that id back
as `external_id` on the DLR, which is how delivery reports are correlated. The client forces
TLS 1.2 and sends `Authorization: Bearer <token>`.

### Phone normalization

`PhoneNumberFormatter` supports two modes set per instance (`alex_phonemode`):

- **Israel** — lenient; accepts `054-1234511`, `54-1234511`, `+972541234511` and normalizes to
  the local `0XXXXXXXXX` form.
- **E.164** — strict; requires `^\+[1-9]\d{6,14}$` and rejects anything else (`NotSent` /
  `InvalidPhoneFormat`).

## JSON contracts

The plug-ins use `DataContractJsonSerializer` with `UseSimpleDictionaryFormat = true` so the
message dictionary serializes as `{"text":"..."}`. Keep this flag when adding fields.

## Building

```powershell
./scripts/build.ps1     # compiles plug-ins + relay
./scripts/pack.ps1      # builds, then packs managed + unmanaged solutions to out/
```

The plug-in `csproj` has a post-build target that copies the signed DLL into the unmanaged
solution folder so `pack.ps1` always packs the latest assembly.

## Schema names

`Schema.cs` centralizes every logical name. Base-channel lookup names
(`msdyn_channelinstanceaccountid`, `msdyn_extendedentityid`) are flagged to be verified against
live environment metadata before release.
