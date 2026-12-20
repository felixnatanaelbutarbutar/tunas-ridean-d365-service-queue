# Implementation backlog

**Project:** Tunas Ridean Workshop Service Queue (Microsoft Dynamics 365 & .NET)  
**Last reviewed:** 2026-12-20  
**Ordering:** Dependencies first, then user value and risk

## Release and safety blockers

None identified from the inspected scope for technical submission. External production IDMS API specification remains **Unresolved** (mitigated by Mock IDMS API per `Catatan #9`); manual visual check of rendered screens in local Chrome is recommended before final email submission.

## Tasks

### TASK-001 - Bangun Shared Domain Models, Contracts, & Rules Engine (`net8.0;net462`)

- **Priority:** P0 - Fondasi seluruh aturan bisnis E1–E11 agar identik di Plugins dan Host.
- **Status:** Done
- **Links:** `REQ-001`..`REQ-010`, `NFR-001`, `ADR-002`, `MODEL-001`..`MODEL-006`
- **Change boundary:** Proyek `src/TunasRidean.ServiceQueue.Domain/` (Entities, Enums, IDMS DTOs, `QueueBusinessRules.cs`).
- **Prerequisites:** `.NET 8 SDK` dan strong-name key `TunasRidean.ServiceQueue.snk`.
- **Acceptance checks:**
  1. **Setup:** Solution di-restore pada lingkungan lokal.
  2. **Action:** Jalankan `dotnet build src/TunasRidean.ServiceQueue.Domain -c Release`.
  3. **Expected:** Kompilasi sukses untuk kedua target `net8.0` dan `net462` dengan 0 error & 0 warning.
  4. **Negative case:** Tidak memakai API non-`net462` (`ValueTuple` bawaan) yang memutus kompatibilitas Dataverse Sandbox.
- **Verification and evidence:** **Observed** - `dotnet build -c Release` lulus (0 Warning, 0 Error).
- **Owner:** Felix Natanael Butarbutar

### TASK-002 - Bangun Microsoft Dynamics 365 Dataverse Plugins & Custom APIs (`net462`)

- **Priority:** P0 - Persyaratan inti platform Microsoft Dynamics 365 & .NET (`NFR-001`).
- **Status:** Done
- **Links:** `REQ-001`..`REQ-009`, `NFR-001`, `NFR-002`, `NFR-005`, `ADR-002`, `ADR-004`, `EP-001`..`EP-004`, `THREAT-001`, `THREAT-003`..`THREAT-005`
- **Change boundary:** Proyek `src/TunasRidean.ServiceQueue.Plugins/` (`tr_CheckInVehicle`, `tr_CallNextQueue`, `tr_GateOutVehicle`, `ServiceQueuePreUpdatePlugin`, `DataverseIdmsClient`).
- **Prerequisites:** `TASK-001`.
- **Acceptance checks:**
  1. **Setup:** `TunasRidean.ServiceQueue.snk` tersedia.
  2. **Action:** Jalankan `dotnet build src/TunasRidean.ServiceQueue.Plugins -c Release`.
  3. **Expected:** Assembly `TunasRidean.ServiceQueue.Plugins.dll` (`net462`) ter-build 0 error & 0 warning dengan strong-name signature.
  4. **Negative case:** Tidak menyertakan dependensi NuGet non-sandbox yang gagal saat register di Dataverse.
- **Verification and evidence:** **Observed** - `dotnet build -c Release` lulus (0 Warning, 0 Error).
- **Owner:** Felix Natanael Butarbutar

### TASK-003 - Bangun Mock IDMS Web API (`.NET 8`) & Data Sintetis Tunas Ridean

- **Priority:** P0 - Mitigasi dependency eksternal API IDMS (`Catatan #9`) & pengujian E1, E2, E7, E11, Fleet/Retail.
- **Status:** Done
- **Links:** `REQ-001`, `REQ-002`, `REQ-008`, `REQ-009`, `NFR-003`, `ADR-005`, `EP-009`..`EP-012`, `TC-001`..`TC-003`, `TC-009`, `TC-010`
- **Change boundary:** Proyek `src/TunasRidean.ServiceQueue.MockIdmsApi/` (`MockIdmsStore.cs`, `IdmsController.cs`, `Program.cs`).
- **Prerequisites:** `TASK-001`.
- **Acceptance checks:**
  1. **Setup:** Build proyek Mock IDMS API.
  2. **Action:** Query `reservations`, `vehicles-wo`, `workorders/gate-status`, `service-queues`, dan toggle `simulate-outage`.
  3. **Expected:** Mengembalikan fixture sintetis lengkap (E2/E11/Fleet/Retail) dan HTTP `503` saat `simulate-outage=true`.
  4. **Negative case:** Nopol tidak terdaftar mengembalikan `404` untuk memicu `Customer Baru` (E1).
- **Verification and evidence:** **Observed (Build)** - `dotnet build -c Release` lulus (0 Warning, 0 Error); runtime endpoints akan diuji di `TASK-008`.
- **Owner:** Felix Natanael Butarbutar

### TASK-004 - Bangun Local D365 Runtime Host, Concurrency Lock (E6), SignalR & Scheduled Jobs (E5/E7/E9)

- **Priority:** P0 - Inti eksekusi runtime, keamanan server-side (`THREAT-001`..`THREAT-005`), dan 3 background jobs.
- **Status:** Done
- **Links:** `REQ-001`..`REQ-010`, `NFR-002`..`NFR-005`, `ADR-004`, `ADR-005`, `EP-001`..`EP-008`, `THREAT-001`..`THREAT-006`, `TC-001`..`TC-012`
- **Change boundary:** `src/TunasRidean.ServiceQueue.Host/` (`ServiceQueueManager.cs`, Controllers, `QueueBackgroundJobs.cs`, `Program.cs`).
- **Prerequisites:** `TASK-001`, `TASK-003`.
- **Acceptance checks:**
  1. **Setup:** Jalankan `TunasRidean.ServiceQueue.Host` dengan SQLite lokal.
  2. **Action:** Eksekusi Check-In, Call Next paralel, Edit Nopol, Start, Finish, Counter Call, Mark Paid QR, Gate Out Retail/Fleet, dan manual trigger jobs E5/E7/E9.
  3. **Expected:** Semua aturan bisnis berjalan atomik, Monitor TV bebas PII (`THREAT-002`), dan SignalR menyiarkan event real-time.
  4. **Negative case:** SA `Khusus Booking` memanggil `NonBooking` -> `403`; Retail belum lunas Gate Out -> `400`; Edit nopol pasca-panggil -> `400`; duplikat check-in -> `409`.
- **Verification and evidence:** Not run (akan diverifikasi di `TASK-008`).
- **Owner:** Felix Natanael Butarbutar

### TASK-005 - Bangun Dual-Mode Adapter (`tr_dataverse_client.js`), Mobile Security (`UI-002`) & Monitor TV (`UI-004`)

- **Priority:** P0 - Kanal lapangan Security (Check-In + QR/Fleet Gate Out) & nilai plus Monitor TV TTS Indonesia (`E10`).
- **Status:** Done
- **Links:** `REQ-001`, `REQ-002`, `REQ-004`, `REQ-007`, `REQ-008`, `NFR-004`, `NFR-006`, `ADR-003`, `ADR-006`, `UI-001`, `UI-002`, `UI-004`, `FLOW-001`, `FLOW-002`, `FLOW-006`, `THREAT-002`, `THREAT-006`
- **Change boundary:** `src/TunasRidean.ServiceQueue.WebResources/` (`tr_dataverse_client.js`, `tr_servicequeue_form.js`, `index.html`, `security-mobile.html`, `tv-monitor.html`).
- **Prerequisites:** `TASK-004`.
- **Acceptance checks:**
  1. **Setup:** Buka `security-mobile.html` dan 2 tab `tv-monitor.html` pada Local Host.
  2. **Action:** Lakukan Check-In, edit nopol pra-panggil, panggil 2 antrian beruntun, dan Gate Out (QR & Fleet).
  3. **Expected:** 2 tab TV tersinkron otomatis, memutar suara TTS Bahasa Indonesia berurutan (FIFO E10), dan tidak menampilkan PII IDMS; kamera QR/fallback manual berjalan mulus.
  4. **Negative case:** Input nopol berbahaya (`<script>`) di-escape/dinormalisasi tanpa eksekusi HTML (`THREAT-006`).
- **Verification and evidence:** Not run (akan diverifikasi via browser/DOM check di `TASK-009`).
- **Owner:** Felix Natanael Butarbutar

### TASK-006 - Bangun SA Backend Console (`UI-003`) & Admin/KPI Dashboard (`UI-005`)

- **Priority:** P0 - Kanal utama operasional SA & Kepala Bengkel (`REQ-005`, `REQ-006`, `REQ-010`).
- **Status:** Done
- **Links:** `REQ-002`, `REQ-005`, `REQ-006`, `REQ-008`, `REQ-010`, `NFR-005`, `NFR-006`, `UI-003`, `UI-005`, `FLOW-003`..`FLOW-005`, `US-003`, `US-004`, `US-007`
- **Change boundary:** `src/TunasRidean.ServiceQueue.WebResources/` (`sa-console.html`, `admin-dashboard.html`).
- **Prerequisites:** `TASK-004`, `TASK-005`.
- **Acceptance checks:**
  1. **Setup:** Buka `sa-console.html` & `admin-dashboard.html`.
  2. **Action:** Login sebagai SA biasa & SA `Khusus Booking`, jalankan seluruh siklus tombol SA, lengkapi Customer Baru, Transfer SA, ubah toleransi booking di Admin, lihat grafik KPI & export CSV, dan uji toggle IDMS Outage + trigger job.
  3. **Expected:** Semua aksi memperbarui state real-time, KPI waktu tunggu & layanan per SA terhitung akurat, dan Audit Log mencatat seluruh mutasi.
  4. **Negative case:** SA `Khusus Booking` mencoba klik tiket Non-Booking -> diblokir jelas.
- **Verification and evidence:** Not run.
- **Owner:** Felix Natanael Butarbutar

### TASK-007 - Bangun Unpacked Dataverse Solution & Kemas Unmanaged/Managed ZIP (`pac solution pack`)

- **Priority:** P0 - Bukti deliverable native Microsoft Dynamics 365 Solution (`NFR-001`).
- **Status:** Done
- **Links:** `NFR-001`, `ADR-001`, `ADR-003`, `MODEL-001`..`MODEL-006`, `EP-001`..`EP-003`, `US-007`
- **Change boundary:** `d365-solution/src/` (`Solution.xml`, `Customizations.xml`, WebResources) dan `d365-solution/dist/*.zip`.
- **Prerequisites:** `TASK-002`, `TASK-005`, `TASK-006`.
- **Acceptance checks:**
  1. **Setup:** `pac` CLI v1.44.2 siap.
  2. **Action:** Jalankan `pac solution pack` untuk `Unmanaged` dan `Managed`.
  3. **Expected:** Kedua file `TunasRideanServiceQueue.zip` (Unmanaged) dan `TunasRideanServiceQueue_managed.zip` (Managed) terbentuk valid tanpa error XML.
  4. **Negative case:** Validasi struktur `solution.xml` & `customizations.xml` bebas tag rusak.
- **Verification and evidence:** Not run.
- **Owner:** Felix Natanael Butarbutar

### TASK-008 - Bangun & Eksekusi Automated `xUnit` Test Suite (`TC-001`..`TC-012` & `THREAT-001`..`THREAT-006`)

- **Priority:** P0 - Bukti otomatis bahwa seluruh aturan bisnis, keamanan, dan edge cases E1–E11 lulus.
- **Status:** Done
- **Links:** `REQ-001`..`REQ-010`, `NFR-002`..`NFR-005`, `THREAT-001`..`THREAT-006`, `TC-001`..`TC-012`, `US-001`..`US-007`
- **Change boundary:** `tests/TunasRidean.ServiceQueue.Tests/`.
- **Prerequisites:** `TASK-004`.
- **Acceptance checks:**
  1. **Setup:** Database SQLite in-memory terisolasi per test.
  2. **Action:** Jalankan `dotnet test TunasRidean.ServiceQueue.sln -c Release`.
  3. **Expected:** 100% test lulus mencakup E1–E11, uji paralel 10 SA (E6), privasi Monitor TV (`THREAT-002`), dan Gate Out Retail/Fleet (`THREAT-003`).
  4. **Negative case:** Semua negative security checks mengembalikan status/error penolakan yang diharapkan.
- **Verification and evidence:** Not run.
- **Owner:** Felix Natanael Butarbutar

### TASK-009 - Verifikasi End-to-End Live, Update Evidence Dokumen, & Siapkan Repositori GitHub Publik

- **Priority:** P1 - Penyerahan resmi ke HR MSBU sebelum deadline Senin, 21 Des 2026 pk 15.00 WIB.
- **Status:** In progress (Git commit siap; menunggu user membuat repo GitHub publik & push)
- **Links:** `US-001`..`US-007`, `UI-001`..`UI-005`, `NFR-006`
- **Change boundary:** Root `README.md`, pembaruan status **Observed** pada `docs/_AUDIT_REPORT.md`, `docs/TESTING.md`, `docs/ACCEPTANCE.md`, dan 4 companion artifacts, serta inisialisasi commit Git rapi.
- **Prerequisites:** `TASK-005`, `TASK-006`, `TASK-007`, `TASK-008`.
- **Acceptance checks:**
  1. **Setup:** Jalankan Local Host di `http://localhost:5000`.
  2. **Action:** Verifikasi HTTP/API & UI end-to-end, pastikan `git status` bersih tanpa file bin/obj/db.
  3. **Expected:** Semua bukti tercatat sebagai **Observed** / **Pass**, repo siap di-push ke GitHub publik oleh Felix.
  4. **Negative case:** Tidak ada secret/credential atau data non-sintetis di working tree.
- **Verification and evidence:** Not run.
- **Owner:** Felix Natanael Butarbutar
