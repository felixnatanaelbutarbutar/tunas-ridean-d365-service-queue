# Traceability Matrix — Tunas Ridean Workshop Service Queue

## Coverage graph

| Requirement | Decisions (ADR) | Data Models | Interfaces (EP) | UI / Flows | Threats | Acceptance (US) | Tests (TC) | Backlog Tasks |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **REQ-001** | `ADR-001`, `ADR-002`, `ADR-005` | `MODEL-001`, `MODEL-003`, `MODEL-004` | `EP-001`, `EP-009` | `UI-002`, `FLOW-001` | `THREAT-006` | `US-001` | `TC-001`, `TC-002` | `TASK-001`, `TASK-002`, `TASK-003`, `TASK-005` |
| **REQ-002** | `ADR-002`, `ADR-005` | `MODEL-004` | `EP-001`, `EP-005`, `EP-010` | `UI-002`, `UI-003`, `FLOW-001`, `FLOW-004` | `THREAT-006` | `US-001` | `TC-003` | `TASK-002`, `TASK-003`, `TASK-005`, `TASK-006` |
| **REQ-003** | `ADR-002`, `ADR-004` | `MODEL-003`, `MODEL-004` | `EP-001`, `EP-008` | `UI-005`, `FLOW-001` | `THREAT-005` | `US-001`, `US-004` | `TC-001`, `TC-011` | `TASK-002`, `TASK-004`, `TASK-008` |
| **REQ-004** | `ADR-002` | `MODEL-004`, `MODEL-005` | `EP-001`, `EP-004` | `UI-002`, `UI-003`, `FLOW-002` | `THREAT-004`, `THREAT-006` | `US-001`, `US-002` | `TC-004`, `TC-005` | `TASK-002`, `TASK-004`, `TASK-005` |
| **REQ-005** | `ADR-002`, `ADR-004` | `MODEL-002`, `MODEL-004`, `MODEL-006` | `EP-002` | `UI-003`, `FLOW-003` | `THREAT-001`, `THREAT-005` | `US-003` | `TC-006`, `TC-007` | `TASK-002`, `TASK-004`, `TASK-006` |
| **REQ-006** | `ADR-002` | `MODEL-004`, `MODEL-005` | `EP-005`, `EP-008` | `UI-003`, `FLOW-003`, `FLOW-004` | `THREAT-004` | `US-004` | `TC-008` | `TASK-002`, `TASK-004`, `TASK-006` |
| **REQ-007** | `ADR-003`, `ADR-006` | `MODEL-001`, `MODEL-004`, `MODEL-006` | `EP-006` | `UI-004`, `FLOW-003`, `FLOW-005` | `THREAT-002` | `US-005` | `TC-012` | `TASK-004`, `TASK-005`, `TASK-008` |
| **REQ-008** | `ADR-002`, `ADR-005`, `ADR-006` | `MODEL-004`, `MODEL-005`, `MODEL-006` | `EP-003`, `EP-005`, `EP-011` | `UI-002`, `UI-003`, `UI-004`, `FLOW-005`, `FLOW-006` | `THREAT-003` | `US-006` | `TC-009` | `TASK-002`, `TASK-004`, `TASK-005`, `TASK-006` |
| **REQ-009** | `ADR-005` | `MODEL-004`, `MODEL-005` | `EP-001`, `EP-002`, `EP-008`, `EP-012` | `UI-005`, `FLOW-001` | `THREAT-006` | `US-007` | `TC-010` | `TASK-003`, `TASK-004`, `TASK-006` |
| **REQ-010** | `ADR-003` | `MODEL-001`, `MODEL-002`, `MODEL-004`, `MODEL-005` | `EP-007`, `EP-008` | `UI-005` | `THREAT-001`, `THREAT-004` | `US-007` | `TC-011` | `TASK-004`, `TASK-006`, `TASK-008` |
| **NFR-001** | `ADR-001`, `ADR-002`, `ADR-003` | `MODEL-001`..`MODEL-006` | `EP-001`..`EP-003` | `UI-001`..`UI-005` | — | `US-007` | `TC-001`..`TC-012` | `TASK-001`, `TASK-002`, `TASK-007` |
| **NFR-002** | `ADR-004` | `MODEL-003`, `MODEL-004` | `EP-001`, `EP-002` | `FLOW-001`, `FLOW-003` | `THREAT-005` | `US-003` | `TC-007` | `TASK-002`, `TASK-004`, `TASK-008` |
| **NFR-003** | `ADR-005` | `MODEL-004` | `EP-001`, `EP-008`, `EP-012` | `FLOW-001`, `UI-005` | — | `US-007` | `TC-010` | `TASK-003`, `TASK-004`, `TASK-008` |
| **NFR-004** | `ADR-006` | `MODEL-004`, `MODEL-006` | `EP-006` | `UI-004` | `THREAT-002` | `US-005` | `TC-012` | `TASK-004`, `TASK-005`, `TASK-008` |
| **NFR-005** | `ADR-002` | `MODEL-005` | `EP-004`, `EP-005`, `EP-007` | `FLOW-002`, `FLOW-004`, `UI-005` | `THREAT-004` | `US-002`, `US-004` | `TC-005`, `TC-008` | `TASK-002`, `TASK-004`, `TASK-008` |
| **NFR-006** | `ADR-003` | — | — | `UI-001`..`UI-005` | `THREAT-006` | `US-005`, `US-006` | `TC-012` | `TASK-005`, `TASK-006`, `TASK-009` |

## Non-applicable mappings

- **Runtime AI / `EVAL` IDs:** **Not applicable** karena sistem tidak memiliki runtime LLM/agent (`docs/PROMPTS.md`).
- **Payment Gateway PCI Scope:** **Not applicable** karena pelunasan dilakukan di kasir/IDMS eksternal; sistem hanya mencatat status lunas & menerbitkan QR Gate Pass.

## Unresolved mappings

- **IDMS Production Auth & Endpoints (`ADR-005`):** Pemetaan endpoint produksi IDMS Tunas Ridean berstatus **Unresolved** karena API IDMS belum tersedia (`Catatan #9`); saat ini dipetakan ke `EP-009`..`EP-012` (Mock IDMS API).

## Audit counts

- Functional Requirements (`REQ`): **10** (100% terpetakan ke ADR, MODEL, EP, US, TC, dan TASK; 0 orphan)
- Non-Functional Requirements (`NFR`): **6** (100% terpetakan)
- Architecture Decision Records (`ADR`): **6**
- Data Models (`MODEL`): **6**
- API Endpoints (`EP`): **12**
- UI Screens (`UI`): **5**; UX Flows (`FLOW`): **6**
- Threats (`THREAT`): **6**
- Acceptance Cases (`US`): **7**
- Test Cases (`TC`): **12**
- Backlog Tasks (`TASK`): **9**
