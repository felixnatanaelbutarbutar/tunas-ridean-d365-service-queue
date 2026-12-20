# Tunas Ridean Workshop Service Queue - Architecture Documentation Hub

## Overview

Dokumentasi arsitektur berbasis bukti untuk **Sistem Antrian Service Bengkel Tunas Ridean** yang dibangun di atas platform **Microsoft Dynamics 365 (Dataverse, C# .NET Plugins & Custom APIs, Model-Driven App, Dual-Mode Web Resources)** dan **.NET 8**.

## Status

- **Tahap:** Implementasi & Verifikasi Teknis Selesai (0 Error, 0 Warning; 12/12 xUnit Tests Passed; `pac solution pack` Unmanaged & Managed ZIP sukses; Live E2E API & Privacy Check lulus). Siap untuk inspeksi browser lokal & push ke GitHub publik.
- **Status Audit Terkini:** **PASS_WITH_WARNINGS** - lihat [_AUDIT_REPORT.md](_AUDIT_REPORT.md).

## Scope

Mencakup alur ujung-ke-ujung antrian bengkel: Mobile Security Check-In & Gate Out (QR Retail & Nopol Fleet), integrasi Mock IDMS (`Reservation`, `Vehicle Information / Work Order`, `Service Queue`), Backend Service Advisor (prioritas Booking, `Khusus Booking`, concurrency lock), Monitor TV 2 layar tersinkron dengan suara TTS Bahasa Indonesia FIFO (tanpa PII IDMS), Portal Admin & KPI per SA, serta seluruh 11 edge cases (**E1–E11**).

## Quick start

```powershell
# Build seluruh solution (.NET 8 + net462 D365 Plugins)
dotnet build TunasRidean.ServiceQueue.sln -c Release

# Jalankan xUnit tests
dotnet test TunasRidean.ServiceQueue.sln -c Release

# Jalankan Local Dynamics 365 Runtime Host + Embedded Mock IDMS + 4 UI Web Resources
dotnet run --project src/TunasRidean.ServiceQueue.Host
```

## Architecture

```mermaid
flowchart LR
    SEC["Mobile Security\n(Check-In & QR/Fleet Gate Out)"] --> HOST["Microsoft Dynamics 365 / Dataverse\n+ .NET Plugins, Custom APIs & Jobs"]
    SA["Backend SA & Admin\n(D365 Model-Driven / Console)"] --> HOST
    HOST --> TV["2x Monitor TV\n(No PII + Indonesian TTS FIFO)"]
    HOST <--> IDMS["IDMS API\n(Reservation, Vehicle/WO, Service Queue)"]
```

## Project map

- `src/TunasRidean.ServiceQueue.Domain/` - Shared Domain Entities, Enums, Contracts, & Rules Engine (`net8.0;net462`).
- `src/TunasRidean.ServiceQueue.Plugins/` - Strong-name signed Dataverse Plugins & Custom APIs (`net462`).
- `src/TunasRidean.ServiceQueue.MockIdmsApi/` - Mock IDMS ASP.NET Core `.NET 8` API + Outage Simulator (E7).
- `src/TunasRidean.ServiceQueue.Host/` - Local D365 Runtime Host (EF Core SQLite, SignalR, Background Jobs E5/E7/E9).
- `src/TunasRidean.ServiceQueue.WebResources/` - Dual-Mode D365 HTML/JS Web Resources.
- `d365-solution/` - Unpacked Dataverse Solution & `pac solution pack` ZIP outputs.
- `tests/TunasRidean.ServiceQueue.Tests/` - Automated xUnit Test Suite.

## Glossary

- **IDMS:** Integrated Dealer Management System (sistem dealer/bengkel eksternal sumber Reservation, Vehicle Information, Work Order/PKB, dan penerima Service Queue).
- **PKB:** Perintah Kerja Bengkel (Work Order bengkel di IDMS).
- **SA:** Service Advisor (petugas meja penerimaan kendaraan).
- **Khusus Booking:** Penanda pada master SA yang membatasi SA tersebut hanya boleh memanggil antrian Booking (`B-xxx`).
- **Counter Call:** Panggilan suara & layar TV setelah status `Finish` agar customer menuju kasir/meja untuk proses pembayaran.
- **Gate Out:** Proses pencatatan kendaraan keluar bengkel oleh Security via scan QR Gate Pass (Retail wajib lunas) atau input nomor polisi (Fleet boleh tanpa lunas).

## Document index

### 21 Canonical Architecture Documents (`docs/`)
1. [README.md](README.md) - Architecture Documentation Hub
2. [PRD.md](PRD.md) - Product Requirements (`REQ-001`..`REQ-010`, `NFR-001`..`NFR-006`)
3. [TECH_STACK.md](TECH_STACK.md) - Observed & Proposed Tech Stack
4. [DECISIONS.md](DECISIONS.md) - Architecture Decision Records (`ADR-001`..`ADR-006`)
5. [DATA_MODEL.md](DATA_MODEL.md) - Dataverse Schema & ERD (`MODEL-001`..`MODEL-006`)
6. [VALIDATION_RULES.md](VALIDATION_RULES.md) - Validation & Edge Case Rules (E1–E11)
7. [API_CONTRACT.md](API_CONTRACT.md) - D365 Custom APIs, Host REST, & Mock IDMS (`EP-001`..`EP-012`)
8. [UI.md](UI.md) - Design Tokens, Screens (`UI-001`..`UI-005`), & Visual Checklist
9. [UX.md](UX.md) - User Journeys & Flows (`FLOW-001`..`FLOW-006`)
10. [AGENTS.md](AGENTS.md) - Repository Guide, Working Rules, & Commands
11. [PROMPTS.md](PROMPTS.md) - Runtime AI Inventory (Not Applicable) & TTS Template Safeguards
12. [SECURITY.md](SECURITY.md) - Threat Model (`THREAT-001`..`THREAT-006`) & Controls
13. [SEED.md](SEED.md) - Synthetic Fixtures & Seed Data
14. [IMPLEMENTATION.md](IMPLEMENTATION.md) - Milestones, Current State, & Rollback
15. [TESTING.md](TESTING.md) - Verification Commands & Test Cases (`TC-001`..`TC-012`)
16. [ACCEPTANCE.md](ACCEPTANCE.md) - User Jobs & Acceptance Cases (`US-001`..`US-007`)
17. [TRACEABILITY.md](TRACEABILITY.md) - End-to-End Traceability Matrix & Audit Counts
18. [OPERATIONS.md](OPERATIONS.md) - Topology, Startup, D365 Deploy (`pac`), & Incident Runbook
19. [AUDIT.md](AUDIT.md) - Audit States, Rubric, & Hard Fails
20. [_AUDIT_REPORT.md](_AUDIT_REPORT.md) - Evidence-Based Audit Report
21. [_CHANGELOG.md](_CHANGELOG.md) - Release & Change History

### 4 Standalone Companion Handoff Artifacts (`planning/architect-docs-engine/`)
1. [DECISION_REGISTER.md](../planning/architect-docs-engine/DECISION_REGISTER.md)
2. [IMPLEMENTATION_BACKLOG.md](../planning/architect-docs-engine/IMPLEMENTATION_BACKLOG.md)
3. [SECURITY_VERIFICATION_MATRIX.md](../planning/architect-docs-engine/SECURITY_VERIFICATION_MATRIX.md)
4. [UI_REVIEW_SCORECARD.md](../planning/architect-docs-engine/UI_REVIEW_SCORECARD.md)
