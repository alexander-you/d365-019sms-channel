# Troubleshooting

## Outbound sends fail

| Symptom | Likely cause | Fix |
| --- | --- | --- |
| `NotSent` / `InvalidPhoneFormat` | Number doesn't match the instance's phone mode | Use a valid Israeli number, or switch the instance to **Israel** mode |
| 019 status `3` (bad credentials / invalid token) | Wrong username or API token | Re-enter the token on the `alex_smsaccount` record |
| 019 status `10` (expired token) | Token expired | Generate a new token in 019 and update the account |
| 019 status `4` / `12` (no credit) | Account out of balance | Top up the 019 account |
| 019 status `9` (bad destination length) | Malformed recipient | Check the contact's phone number |
| 019 status `515` (unverified source) | Sender ID not approved | Approve the sender ID with 019, then set it on the instance |
| Connection times out | Relay/plug-in IP not allowlisted | Add the IP to the 019 **authorized-IP allowlist** |

The outbound plug-in writes a trace with the 019 status and message — open the **Plug-in Trace
Logs** in the environment to see the exact provider response.

## Delivery reports never arrive

- Confirm 019 is configured to push DLRs to `POST /api/dlr?s=<Push:Secret>`.
- A `401` from the relay means the shared secret (`s` query or `X-019-Secret` header) doesn't
  match `Push:Secret`.
- A `502` from the relay means it reached the relay but couldn't call Dataverse — check the
  Function App's Application Insights and the app registration's roles.
- Verify `Channel:DefinitionId` matches the imported `msdyn_channeldefinition` GUID.

## Inbound replies don't appear

- Confirm 019 pushes incoming messages to `POST /api/inbound?s=<Push:Secret>`.
- The `dest` field 019 sends must match the channel's **source / sender ID**.
- Same `401` / `502` diagnostics as delivery reports apply.

## Relay can't connect to Dataverse

- `Could not connect to Dataverse` on startup: check `Dataverse:Url`, `Dataverse:ClientId`,
  `Dataverse:ClientSecret`.
- Ensure the app registration has a Dataverse **application user** with the *Marketing Services
  User* and *Marketing Services User Extensible* roles.

## Solution import errors

- Verify the environment has **Customer Insights – Journeys** provisioned.
- Base-channel lookup names in `Schema.cs` must match the live environment; mismatches surface
  as runtime errors in the plug-ins, not at import time.
