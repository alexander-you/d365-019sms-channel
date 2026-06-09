# Documentation

Documentation for the **019 SMS custom channel** for Dynamics 365 Customer Insights – Journeys.

## Start here

| Read this | If you are… | Covers |
| --- | --- | --- |
| [solution-overview.md](solution-overview.md) | Decision maker / architect | The problem, the solution, business value, advantages. |
| [architecture.md](architecture.md) | Architect / engineer | Business + technical architecture, flows, diagrams, decisions. |
| [deployment.md](deployment.md) | Implementer | Per-environment runbook + checklist (relay, identity, 019 panel). |
| [setup.md](setup.md) | Admin | Install + simple per-customer onboarding (paste token + sender). |
| [operations.md](operations.md) | Operator | Day-2: statuses, monitoring, routine tasks, continuity. |
| [troubleshooting.md](troubleshooting.md) | Support | Symptom → cause → fix. |
| [developer.md](developer.md) | Developer | Code structure, contracts, build, extension. |

## Reading order by goal

```mermaid
flowchart LR
    A[solution-overview] --> B[architecture]
    B --> C[deployment]
    C --> D[setup]
    D --> E[operations]
    E --> F[troubleshooting]
    B --> G[developer]
```

- **Evaluating the solution:** solution-overview → architecture.
- **Deploying it:** deployment → setup → operations.
- **Running / supporting it:** operations → troubleshooting.
- **Extending the code:** developer → architecture.
