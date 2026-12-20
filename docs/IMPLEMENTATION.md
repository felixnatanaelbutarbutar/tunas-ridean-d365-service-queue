# Implementation Plan — Tunas Ridean Workshop Service Queue

Daftar tugas rinci, dependensi, batas perubahan, dan kriteria penerimaan dikelola di companion artifact: [IMPLEMENTATION_BACKLOG.md](../planning/architect-docs-engine/IMPLEMENTATION_BACKLOG.md).

## Current state

- **Observed (Selesai & Terverifikasi):**
  - `.NET 8.0.428` SDK & `pac` CLI `1.44.2` terpasang dan terverifikasi.
  - Strong-name signing key `TunasRidean.ServiceQueue.snk` terbuat.
  - `TunasRidean.ServiceQueue.Domain` (`net8.0;net462`), `TunasRidean.ServiceQueue.Plugins` (`net462` Dataverse Plugins & Custom APIs), `TunasRidean.ServiceQueue.MockIdmsApi`, `TunasRidean.ServiceQueue.Host` (EF Core SQLite + SignalR + 3 Background Jobs E5/E7/E9), dan `TunasRidean.ServiceQueue.Tests` terkompilasi bersih (0 Error, 0 Warning).
  - 5 Dual-Mode Web Resources (`index.html`, `security-mobile.html`, `sa-console.html`, `tv-monitor.html`, `admin-dashboard.html`) + `tr_dataverse_client.js` + `tr_servicequeue_form.js` selesai dan terverifikasi HTTP `200 OK`.
  - Paket Dynamics 365 Solution via `pac solution pack --packagetype Both` lulus bersih (`TunasRideanServiceQueue.zip` & `TunasRideanServiceQueue_managed.zip`).
  - Automated `xUnit` suite: **12/12 Passed** (`TC-001`..`TC-012` & `THREAT-001`..`THREAT-006`) + Live E2E API smoke test lulus penuh.
- **Pending User Action:**
  - Inspeksi visual cepat di browser lokal (`http://localhost:5000`), pembuatan repositori GitHub publik, `git push`, dan pengiriman link GitHub ke HR MSBU.

## Milestones

1. **M1 — Architecture, Domain & D365 Plugins (`TASK-001`, `TASK-002`):** Schema Dataverse, rules engine E1–E11, strong-name signed `net462` Plugins & Custom APIs.
2. **M2 — Mock IDMS API, Runtime Host & Scheduled Jobs (`TASK-003`, `TASK-004`):** Persistence SQLite mirror, concurrency lock E6, SignalR hub, dan 3 background jobs (00:00 reset, 17:00 NoShow, IDMS retry).
3. **M3 — Dual-Mode Dynamics 365 Web Resources (`TASK-005`, `TASK-006`):** Mobile Security (Check-In + QR/Fleet Gate Out), SA Console, Monitor TV (TTS FIFO E10, nol PII), dan Admin & KPI Portal.
4. **M4 — Dataverse Solution Packaging & Automated Verification (`TASK-007`, `TASK-008`, `TASK-009`):** `pac solution pack` Unmanaged/Managed ZIP, xUnit test suite, E2E verification, dan kesiapan repo GitHub.

## Verification and rollback

- **Verification:** `dotnet build -c Release`, `dotnet test`, `pac solution pack`, dan uji API + UI live di Local Host.
- **Rollback:**
  - Di Dynamics 365: Managed Solution mendukung uninstall bersih; Unmanaged Solution di-rollback lewat versi solusi sebelumnya atau backup environment.
  - Di Local Host: hapus file SQLite lokal (`data/servicequeue.db`) untuk reset bersih ke seed awal.

## Open dependencies

- **Unresolved:** Spesifikasi API IDMS produksi Tunas Ridean (dimitigasi dengan `MockIdmsApi` + `HybridIdmsGateway` sesuai Catatan #9).
- **Unresolved:** Hak System Administrator pada environment Power Platform kandidat (default environment universitas mungkin membatasi import solusi; paket `.zip` tetap siap di-import di environment Dataverse mana pun).
