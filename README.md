# Tunas Ridean — Sistem Antrian Service Bengkel (Microsoft Dynamics 365 & .NET)

Solusi **Sistem Antrian Service Bengkel** untuk **Tunas Ridean** yang dirancang native di atas **Microsoft Dynamics 365 (Dataverse, C# .NET Plugins & Custom APIs, Dual-Mode Web Resources, Solution Package)** dan **.NET 8**.

> **Catatan Platform:** Sesuai arahan seleksi untuk posisi **System Engineer .NET 365 (klien Tunas Ridean)**, implementasi menggunakan **Microsoft Dynamics 365 + .NET** (mengabaikan instruksi Odoo).

---

## Fitur Utama & Cakupan Bisnis

| Area | Implementasi |
| --- | --- |
| **Dynamics 365 Dataverse Solution** | Unpacked Solution (`d365-solution/src/`) & paket `pac solution pack` siap import (`Unmanaged` & `Managed` `.zip`) dengan publisher prefix `tr_`, Global OptionSets, Web Resources, & Dataverse Schema (`tr_branch`, `tr_serviceadvisor`, `tr_queuecounter`, `tr_servicequeue`, `tr_queueauditlog`, `tr_voiceannouncement`). |
| **C# .NET Dynamics 365 Plugins (`net462`)** | Assembly strong-name signed (`TunasRidean.ServiceQueue.Plugins.dll`, `.snk`) berbasis `Microsoft.Xrm.Sdk`: Custom APIs `tr_CheckInVehicle`, `tr_CallNextQueue`, `tr_GateOutVehicle`, dan Pre-Operation Update Plugin (`ServiceQueuePreUpdatePlugin`). |
| **Shared Rules Engine (`net8.0;net462`)** | `TunasRidean.ServiceQueue.Domain` menjaga aturan bisnis E1–E11, normalisasi nopol, format `B-001`/`N-001`, TTS Bahasa Indonesia, Gate Out Retail/Fleet, dan perhitungan KPI identik antara Dataverse Plugins & .NET 8 Runtime. |
| **Mobile Security (Check-In & Gate Out)** | Layar HP responsif (`security-mobile.html`): Check-In via input nopol + inquiry IDMS, Daftar Hari Ini + Edit Nopol pra-panggil (**E4**), serta Gate Out via **Kamera QR Scanner** (Retail wajib lunas) & **Input Nopol** (Fleet boleh tanpa lunas). |
| **Backend Service Advisor (SA)** | `sa-console.html` + Form Script `tr_servicequeue_form.js`: Login SA & Meja, `Panggil Berikutnya` prioritas Booking + pembatasan SA `Khusus Booking` + concurrency lock (**E6**), Panggil Ulang, Mulai Layani, Lengkapi Customer Baru (**E1**), Selesai (`Finish`), **Counter Call Pembayaran**, **QR Gate Pass**, Tidak Hadir (**E5**), Batal, & Transfer SA (**E8**). |
| **Monitor TV (2 Layar + TTS Indonesia)** | `tv-monitor.html`: Sinkronisasi real-time via **SignalR** (2 layar identik: depan meja SA & ruang tunggu), **bebas PII IDMS** (hanya nomor antrian & meja — Catatan #8), dan **FIFO Web Speech TTS Bahasa Indonesia** (*"Nomor antrian B 3, kendaraan B 1234 XYZ, silakan menuju meja 2"* — **E10**). |
| **Admin, Master & Laporan KPI per SA** | `admin-dashboard.html`: Master Cabang (toleransi booking `0..7` hari **E2**, jam tutup `17:00` **E5**, setting TTS), Master SA (`Khusus Booking`), **Laporan KPI Waktu Tunggu & Waktu Layanan per SA + Export CSV**, Audit Log, Simulator Outage IDMS (**E7**), & Trigger Jobs (**E5/E7/E9**). |
| **Mock IDMS Web API & Scheduled Jobs** | `TunasRidean.ServiceQueue.MockIdmsApi` (`.NET 8`) + `QueueMaintenanceHostedService` (`DailyQueueResetJob` 00:00 **E9**, `ClosingTimeNoShowJob` 17:00 **E5**, `IdmsRetrySyncJob` tiap 15 detik **E7**). |

---

## Cara Menjalankan Lokal (1 Perintah — Zero Setup)

Prasyarat: **.NET 8 SDK**

```powershell
# 1. Build seluruh solution (.NET 8 + net462 D365 Plugins)
dotnet build TunasRidean.ServiceQueue.sln -c Release

# 2. Jalankan seluruh automated tests (12/12 integration & security tests covering E1–E11)
dotnet test TunasRidean.ServiceQueue.sln -c Release --verbosity normal

# 3. Jalankan Local Dynamics 365 Runtime Host + Embedded Mock IDMS + 4 Web UIs + Swagger
dotnet run --project src/TunasRidean.ServiceQueue.Host
```

Lalu buka browser:
- **Portal Launcher & Panduan Uji:** `http://localhost:5000`
- **Mobile Security (Check-In & Gate Out):** `http://localhost:5000/security-mobile.html`
- **Backend Service Advisor (SA Console):** `http://localhost:5000/sa-console.html`
- **Monitor TV #1 (Depan Meja SA):** `http://localhost:5000/tv-monitor.html?screen=1`
- **Monitor TV #2 (Ruang Tunggu):** `http://localhost:5000/tv-monitor.html?screen=2`
- **Admin & Laporan KPI per SA:** `http://localhost:5000/admin-dashboard.html`
- **Swagger OpenAPI:** `http://localhost:5000/swagger`

---

## Deployment ke Microsoft Dynamics 365 (Dataverse)

```powershell
# 1. Login ke environment Dynamics 365 / Dataverse
pac auth create --environment https://<your-org>.crm5.dynamics.com

# 2. Import Solution (Unmanaged untuk Dev atau Managed untuk UAT/Prod)
pac solution import --path d365-solution/dist/TunasRideanServiceQueue_unmanaged.zip --activate-plugins --force-overwrite

# 3. Publish Customizations
pac solution publish
```

Registrasikan assembly strong-name signed `src/TunasRidean.ServiceQueue.Plugins/bin/Release/net462/TunasRidean.ServiceQueue.Plugins.dll` melalui **Plugin Registration Tool** / `pac plugin push` untuk:
- Custom APIs: `tr_CheckInVehicle`, `tr_CallNextQueue`, `tr_GateOutVehicle`
- Pre-Operation Update Step pada `tr_servicequeue`: `ServiceQueuePreUpdatePlugin`

Detail lengkap tersedia di [docs/OPERATIONS.md](docs/OPERATIONS.md).

---

## Data Uji Sintetis Mock IDMS (Skenario E1–E11)

| Nomor Polisi | Skenario | Hasil yang Diharapkan |
| --- | --- | --- |
| `B 1234 XYZ` | Booking Hari Ini (Retail) | Tiket `B-001`, Retail wajib lunas + scan QR Gate Pass untuk Gate Out |
| `B 8888 TRN` | **E11** Booking Ganda Hari Sama | Memilih reservasi dengan jam terdekat (`RSV-2026-00102B`) |
| `B 5678 E2T` | **E2** Booking +2 Hari | Booking bila toleransi `>= 2` atau `0`; Non-Booking bila toleransi `1` |
| `B 9012 FAR` | **E2** Booking +14 Hari | Booking **hanya** bila Admin mengatur toleransi `0` (tanpa batas) |
| `B 7777 FLT` | Booking **Fleet** | Gate Out via input nopol **diizinkan tanpa lunas** (cek PKB Fleet IDMS) |
| `B 2468 NBK` | Non-Booking dikenal IDMS | Tiket `N-001`, menarik data kendaraan & WO PKB terakhir (`PKB-2026-08812`) |
| `B 3344 FLX` | Non-Booking **Fleet** | Gate Out via input nopol tanpa QR/lunas |
| `D 9999 NEW` | **E1** Customer Baru | Tiket `N-xxx` + flag `Customer Baru`, dilengkapi SA di `sa-console.html` |

---

## Dokumentasi Arsitektur & Handoff Suite

Repositori ini dilengkapi **21 dokumen arsitektur kanonis** (`docs/`) dan **4 standalone handoff artifacts** (`planning/architect-docs-engine/`):

- **Architecture Documentation Hub:** [docs/README.md](docs/README.md)
- **Product Requirements (`REQ-001`..`REQ-010`, `NFR-001`..`NFR-006`):** [docs/PRD.md](docs/PRD.md)
- **Dataverse Data Model & ERD:** [docs/DATA_MODEL.md](docs/DATA_MODEL.md)
- **API & Custom API Contracts:** [docs/API_CONTRACT.md](docs/API_CONTRACT.md)
- **Security Threat Model:** [docs/SECURITY.md](docs/SECURITY.md)
- **Testing & Audit Report:** [docs/TESTING.md](docs/TESTING.md) | [docs/_AUDIT_REPORT.md](docs/_AUDIT_REPORT.md)
- **Traceability Matrix:** [docs/TRACEABILITY.md](docs/TRACEABILITY.md)
- **Companion Handoff Pack:**
  - [planning/architect-docs-engine/DECISION_REGISTER.md](planning/architect-docs-engine/DECISION_REGISTER.md)
  - [planning/architect-docs-engine/IMPLEMENTATION_BACKLOG.md](planning/architect-docs-engine/IMPLEMENTATION_BACKLOG.md)
  - [planning/architect-docs-engine/SECURITY_VERIFICATION_MATRIX.md](planning/architect-docs-engine/SECURITY_VERIFICATION_MATRIX.md)
  - [planning/architect-docs-engine/UI_REVIEW_SCORECARD.md](planning/architect-docs-engine/UI_REVIEW_SCORECARD.md)
