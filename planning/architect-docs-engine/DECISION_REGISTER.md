# Project decision register

**Project:** Tunas Ridean Workshop Service Queue (Microsoft Dynamics 365 & .NET)  
**Last reviewed:** 2026-12-20  
**Evidence scope:** [Proses Bisnis Sistem Antrian Service Bengkel.txt](../../Proses%20Bisnis%20Sistem%20Antrian%20Service%20Bengkel.txt), konfirmasi email & WhatsApp HR MSBU, [docs/DECISIONS.md](../../docs/DECISIONS.md), dan kode `src/TunasRidean.ServiceQueue.*`

## Decisions needing attention

| ID | Question | Status | Priority | What is blocked | Evidence or person needed |
| --- | --- | --- | --- | --- | --- |
| ADR-005 | Kontrak & autentikasi API IDMS produksi Tunas Ridean | Proposed | High | Integrasi ke server IDMS produksi (tidak memblokir demo lokal & paket D365) | Spesifikasi OpenAPI/OAuth2 dari tim IT IDMS Tunas Ridean |
| ADR-003 | Pola UI mobile Security di produksi (Responsive D365 Web Resource vs Power Apps Canvas App) | Proposed | Medium | Keputusan packaging mobile produksi | Stakeholder Power Platform Tunas Ridean |
| ADR-006 | Engine suara TTS produksi (Browser Web Speech `id-ID` vs Azure AI Speech Neural) | Proposed | Low | Kualitas konsistensi suara pada hardware TV signage | Tim operasional cabang Tunas Ridean |

## Decision record details

### ADR-001 — Pemilihan platform Microsoft Dynamics 365 & .NET (mengabaikan Odoo)

- **Status:** Approved
- **Context and evidence:** **User-specified** — Email HR MSBU (18 Des 2026) menyatakan *"khusus untuk Developer .NET 365, mohon untuk mengerjakan di platform Microsoft Dynamics 365"* dan dikonfirmasi ulang oleh HR Theodora (19 Des 2026): *"Betul pak, khusus untuk .NET 365 menggunakan platform Microsoft Dynamics 365, bisa abaikan perintah penggunaan Odoo"*.
- **Options considered:**
  1. Odoo 14–18 (Python/XML) — ditolak karena bertentangan dengan instruksi khusus posisi System Engineer .NET 365.
  2. Microsoft Dynamics 365 (Dataverse + C# `.NET` Plugins/Custom APIs + Web Resources + Solution `.zip`) — selaras penuh dengan posisi dan ekosistem IDMS Tunas Ridean.
- **Recommendation:** Microsoft Dynamics 365 + .NET (**Approved** oleh HR MSBU).
- **Impact:** `REQ-001`..`REQ-010`, `NFR-001`, `TASK-001`..`TASK-009`.
- **Approval:** HR Recruitment MSBU (Theodora, 19 Des 2026).
- **Revisit when:** Hanya jika lowongan/penempatan berubah platform.

### ADR-002 — Shared Multi-Target Domain Library (`net8.0;net462`) & Strong-Name Signed Dataverse Plugins

- **Status:** Proposed
- **Context and evidence:** **Observed** di `src/TunasRidean.ServiceQueue.Domain/TunasRidean.ServiceQueue.Domain.csproj` dan `src/TunasRidean.ServiceQueue.Plugins/TunasRidean.ServiceQueue.Plugins.csproj` (keduanya kompilasi bersih 0 error). Dataverse Sandbox Plugins mensyaratkan assembly `net462` bertanda tangan kuat (`.snk`), sedangkan runtime modern, Mock IDMS, dan test suite berjalan optimal di `.NET 8 LTS`.
- **Options considered:**
  1. Duplikasi logika bisnis di Plugins (`net462`) dan Web API (`.NET 8`) — berisiko aturan E1–E11 menyimpang.
  2. Shared multi-target Domain (`net8.0;net462`) — single source of truth, bebas drift, dapat di-unit test langsung di `.NET 8`.
- **Recommendation:** **Proposed** — pertahankan shared multi-target `Domain` (`net8.0;net462`).
- **Impact:** `NFR-001`, `NFR-002`, `MODEL-001`..`MODEL-006`, `TASK-001`, `TASK-002`.
- **Approval:** Unresolved (menunggu review teknis MSBU/Tunas Ridean).
- **Revisit when:** Microsoft merilis dukungan GA plugin Dataverse berbasis `.NET 8+`.

### ADR-003 — Dual-Mode Dynamics 365 Web Resources (`Xrm.WebApi` + Local `.NET 8` Host Fallback)

- **Status:** Proposed
- **Context and evidence:** **Observed** — Lingkungan reviewer bisa saja meng-import Solution `.zip` ke Dataverse ATAU menjalankan proyek langsung secara lokal lewat `dotnet run`.
- **Options considered:**
  1. Hanya bergantung pada `Xrm.WebApi` (tidak bisa dijalankan reviewer tanpa provisioning tenant Dataverse).
  2. Dual-mode `tr_dataverse_client.js` (otomatis mendeteksi `window.parent.Xrm.WebApi` saat di dalam Dynamics 365, dan memakai Local Host REST + SignalR saat dijalankan standalone).
- **Recommendation:** **Proposed** — Dual-mode Web Resources memaksimalkan portabilitas di Dynamics 365 sekaligus memudahkan verifikasi reviewer dalam 1 perintah.
- **Impact:** `NFR-001`, `NFR-006`, `UI-001`..`UI-005`, `EP-001`..`EP-008`, `TASK-005`, `TASK-006`.
- **Approval:** Unresolved.
- **Revisit when:** Jika Tunas Ridean menetapkan standar wajib Power Apps Canvas App untuk aplikasi Security Mobile.

### ADR-004 — Optimistic Concurrency (`IfRowVersionMatches` / `RowVersion`) + Atomic Lock untuk E6

- **Status:** Proposed
- **Context and evidence:** **User-specified** (`E6`: *"Dua SA menekan Panggil bersamaan -> Locking: satu nomor hanya bisa diambil satu SA"*). **Observed** pada `ServiceQueueCallNextPlugin.cs` dan `ServiceQueueDbContext.cs`.
- **Options considered:**
  1. Last-write-wins tanpa lock — gagal memenuhi E6 dan berpotensi double-assign.
  2. Dataverse `ConcurrencyBehavior.IfRowVersionMatches` (retry loop) + `SemaphoreSlim` & EF Core concurrency token di Local Host.
- **Recommendation:** **Proposed** — Optimistic Concurrency + atomic lock menjamin zero double-assignment tanpa deadlock berkepanjangan.
- **Impact:** `REQ-003`, `REQ-005`, `NFR-002`, `THREAT-005`, `TC-007`, `TASK-002`, `TASK-004`.
- **Approval:** Unresolved.
- **Revisit when:** Jika deployment non-Dataverse di-scale horizontal ke multi-node (perlu distributed lock Redis/SQL).

### ADR-005 — Mock IDMS API & Hybrid Gateway dengan Outage Simulator (E7)

- **Status:** Proposed
- **Context and evidence:** **User-specified** (`Catatan #9`: *"API IDMS belum ada (dependency, mockup pakai data contoh)"* dan `E7`: *"API IDMS down / timeout -> Antrian tetap dibuat lokal... sinkron ulang otomatis"*). **Observed** pada `MockIdmsStore.cs` dan `HybridIdmsGateway.cs`.
- **Options considered:**
  1. Hardcode data dummy di dalam controller antrian — menyembunyikan batas integrasi HTTP & menyulitkan penggantian ke IDMS asli.
  2. `MockIdmsApi` terpisah + `HybridIdmsGateway` (mode embedded default atau HTTP eksternal via `Idms:BaseUrl`) + toggle `simulate-outage`.
- **Recommendation:** **Proposed** — Memisahkan kontrak IDMS secara bersih dan memungkinkan pengujian live skenario E7.
- **Impact:** `REQ-001`, `REQ-002`, `REQ-008`, `REQ-009`, `NFR-003`, `EP-009`..`EP-012`, `TC-010`.
- **Approval:** Unresolved (tim IT IDMS Tunas Ridean).
- **Revisit when:** API IDMS produksi Tunas Ridean tersedia.

### ADR-006 — Indonesian TTS Web Speech API dengan Monotonic FIFO Announcement Queue (E10)

- **Status:** Proposed
- **Context and evidence:** **User-specified** (`E10`: *"Beberapa panggilan suara bersamaan -> Suara diantrikan di monitor, diputar berurutan"* dan `Catatan #11`: suara Bahasa Indonesia menyebut nomor antrian, nopol, nomor meja).
- **Options considered:**
  1. Memanggil `speechSynthesis.speak()` langsung per event — rawan terpotong atau tidak sinkron antar 2 monitor.
  2. Record `tr_voiceannouncement` dengan `SequenceNo` monotonik + FIFO client queue pada `tv-monitor.html` yang memutar satu per satu hingga `onend`.
- **Recommendation:** **Proposed** — Gratis, zero-secret, mematuhi E10 dan Catatan #11, dan mudah di-swap ke Azure AI Speech bila diperlukan.
- **Impact:** `REQ-007`, `REQ-008`, `NFR-004`, `UI-004`, `THREAT-002`, `TC-012`.
- **Approval:** Unresolved.
- **Revisit when:** Perangkat TV signage cabang tidak memiliki voice pack `id-ID` lokal.
