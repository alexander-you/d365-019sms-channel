# Distributable solution packages

Ready-to-import Dataverse solution packages, built from `solution/Alex.O19SmsChannel/`.

| File | Type | Use when |
| --- | --- | --- |
| `Alex.O19SmsChannel_managed.zip` | **Managed** | Importing into a **customer / production** environment. Components are locked; clean uninstall. |
| `Alex.O19SmsChannel_unmanaged.zip` | **Unmanaged** | Importing into a **development** environment where you intend to edit components. |

## Import

```powershell
pac auth create --url https://<your-env>.crm4.dynamics.com
pac solution import --path dist/Alex.O19SmsChannel_managed.zip   # production
# or
pac solution import --path dist/Alex.O19SmsChannel_unmanaged.zip # development
```

Or import through **Power Apps maker portal → Solutions → Import solution**.

## Rebuild these packages

```powershell
./scripts/pack.ps1   # builds the assembly, then packs Both (managed + unmanaged) into out/
```

Then copy the two zips from `out/` into this folder. See [../docs/deployment.md](../docs/deployment.md)
for the full per-environment runbook.

> These are convenience artifacts. The **source of truth** is the unpacked solution under
> `solution/Alex.O19SmsChannel/`.
