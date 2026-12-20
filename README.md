# Tunas Ridean - Sistem Antrian Service Bengkel (Microsoft Dynamics 365 & .NET)

[![CI & Dynamics 365 ALM](https://github.com/felixnatanaelbutarbutar/tunas-ridean-d365-service-queue/actions/workflows/ci-alm.yml/badge.svg)](https://github.com/felixnatanaelbutarbutar/tunas-ridean-d365-service-queue/actions/workflows/ci-alm.yml)
![Platform](https://img.shields.io/badge/Platform-Microsoft%20Dynamics%20365%20%7C%20.NET%208%20%26%20net462-0F3D75)
![Tests](https://img.shields.io/badge/Tests-13%2F13%20xUnit%20Passing-15803D)
![Docker](https://img.shields.io/badge/Docker-Multi--Service%20Compose-2496ED)

Solusi **Sistem Antrian Service Bengkel** untuk **PT Tunas Ridean Tbk** (seleksi posisi **System Engineer .NET 365** via **PT MSBU Konsultan Indonesia**) yang dibangun native di atas **Microsoft Dynamics 365 (Dataverse, C# .NET Plugins & Custom APIs, Dual-Mode Web Resources, Solution Package)** dan **.NET 8**.

> **Dokumen Lengkap Development & Panduan Pengguna (PDF - Format LaTeX Hitam-Putih dengan Daftar Isi & 16 Tangkapan Layar Lengkap):**  
> **[Unduh / Baca `TunasRidean_D365_ServiceQueue_Guide.pdf`](documentation/TunasRidean_D365_ServiceQueue_Guide.pdf)** (Source LaTeX: [`TunasRidean_D365_ServiceQueue_Guide.tex`](documentation/TunasRidean_D365_ServiceQueue_Guide.tex))

---

## Ringkasan Cepat untuk Penilai (Reviewer Guide)

| Item | Status & Bukti | Lokasi |
| --- | --- | --- |
| **Platform** | Microsoft Dynamics 365 (Dataverse) + C# `.NET Framework 4.6.2` Plugins + `.NET 8 LTS` | [`TunasRidean.ServiceQueue.sln`](TunasRidean.ServiceQueue.sln) |
| **Paket Solusi D365** | `pac solution pack` (0 warning/error) - Unmanaged & Managed `.zip` | [`d365-solution/dist/`](d365-solution/dist/) |
| **C# Dataverse Plugins** | Strong-name signed (`.snk`), `net462` (`Microsoft.Xrm.Sdk`), 3 Custom APIs + PreUpdate | [`src/TunasRidean.ServiceQueue.Plugins/`](src/TunasRidean.ServiceQueue.Plugins/) |
| **Automated Tests** | **13/13 Passed** (`xUnit`: E1-E11, Concurrency Lock 10 SA E6, Privasi TV, Gate Out, `/health`) | [`tests/TunasRidean.ServiceQueue.Tests/`](tests/TunasRidean.ServiceQueue.Tests/) |
| **CI/CD & Power Platform ALM** | GitHub Actions otomatis build `.NET 8` + `net462`, test, & `pac solution pack` artifacts | [`.github/workflows/ci-alm.yml`](.github/workflows/ci-alm.yml) · [`scripts/`](scripts/) |
| **Observability & Container** | Endpoint `/health`, `X-Correlation-Id` middleware, & multi-service `docker-compose.yml` | [`docker-compose.yml`](docker-compose.yml) |
| **Frontend Dual-Mode** | 5 layar (Portal, Security Desktop & HP, SA Console, Monitor TV x2 + TTS ID, Admin KPI) | [`src/TunasRidean.ServiceQueue.WebResources/`](src/TunasRidean.ServiceQueue.WebResources/) |
| **Dokumentasi Lengkap** | PDF LaTeX 33+ hlm + 21 dokumen arsitektur kanonis + 4 companion handoff artifacts | [`documentation/`](documentation/) · [`docs/README.md`](docs/README.md) |

---

## Pratinjau Antarmuka Frontend (Live Captures)

### 1. Portal Utama & Pos Security (Desktop 2-Kolom + Responsif Mobile HP)
| Portal Launcher | Pos Security Check-In & Daftar Hari Ini (E4) |
| :---: | :---: |
| ![Portal Launcher](assets/screenshots/01_portal_launcher.png) | ![Security Check-In Desktop](assets/screenshots/02_security_checkin_desktop.png) |

| Pos Security - Mode Layar HP | Pos Security - Gate Out (QR Retail & Fleet PKB) |
| :---: | :---: |
| <img src="assets/screenshots/03_security_mobile_phone.png" width="260" alt="Security Mobile Phone View" /> | ![Security Gate Out](assets/screenshots/04_security_gateout_qr_fleet.png) |

### 2. Backend Service Advisor (Prioritas Booking, QR Gate Pass & Customer Baru E1)
| SA Console - Panggil Berikutnya & Detail IDMS | SA Console - Finish, Counter Call & QR Gate Pass |
| :---: | :---: |
| ![SA Console Active Call](assets/screenshots/05_sa_console_active_call.png) | ![SA Console QR Gate Pass](assets/screenshots/06_sa_console_qr_gatepass.png) |

### 3. Monitor TV Showroom (2 Layar SignalR + Suara TTS Bahasa Indonesia, Nol PII)
![Monitor TV Live](assets/screenshots/08_tv_monitor_live.png)

### 4. Portal Admin & Kepala Bengkel (KPI per SA, Audit Log, IDMS Sync) & Power Apps Solutions
| Laporan KPI Waktu Tunggu & Layanan per SA | Audit Log & IDMS Sync / Scheduled Jobs |
| :---: | :---: |
| ![Admin KPI per SA](assets/screenshots/09_admin_kpi_per_sa.png) | ![Admin IDMS Sync & Jobs](assets/screenshots/13_admin_idms_sync_jobs.png) |

| Microsoft Power Apps / Dataverse Solutions | OpenAPI Swagger Documentation |
| :---: | :---: |
| ![Power Apps Solutions](assets/screenshots/15_powerapps_d365_solutions.png) | ![Swagger OpenAPI](assets/screenshots/14_swagger_openapi.png) |

*(Seluruh 16 tangkapan layar resolusi tinggi tersedia di [`assets/screenshots/`](assets/screenshots/) dan dijelaskan lengkap langkah-demi-langkah di [`TunasRidean_D365_ServiceQueue_Guide.pdf`](documentation/TunasRidean_D365_ServiceQueue_Guide.pdf).)*

---

## Cara Menjalankan Lokal (1 Perintah - Zero Setup)

Prasyarat: **.NET 8 SDK**

```powershell
# 1. Clone repositori
git clone https://github.com/felixnatanaelbutarbutar/tunas-ridean-d365-service-queue.git
cd tunas-ridean-d365-service-queue

# 2. Build seluruh solution (.NET 8 + net462 Dynamics 365 Plugins)
dotnet build TunasRidean.ServiceQueue.sln -c Release

# 3. Jalankan seluruh 13 automated tests (E1-E11, Concurrency E6, Security, Health)
dotnet test TunasRidean.ServiceQueue.sln -c Release --verbosity normal

# 4. Jalankan Local Dynamics 365 Runtime Host + Embedded Mock IDMS + 5 Web UIs + Swagger
dotnet run --project src/TunasRidean.ServiceQueue.Host
# atau gunakan skrip one-click reviewer:
.\scripts\run-demo.ps1
```

Atau jalankan sebagai **2 layanan terpisah via Docker Compose** (`service-queue-host` :5000 <-> `mock-idms-api` :5100):

```powershell
docker compose up --build
```

Akses di browser:
- **Portal Utama & Panduan Data Uji:** `http://localhost:5000`
- **Pos Security (Check-In, Edit Nopol E4 & Gate Out QR/Fleet):** `http://localhost:5000/security-mobile.html`
- **Service Advisor Console:** `http://localhost:5000/sa-console.html`
- **Monitor TV #1 (Depan Meja SA) & #2 (Ruang Tunggu):** `http://localhost:5000/tv-monitor.html?screen=1` & `?screen=2`
- **Admin & Laporan KPI per SA:** `http://localhost:5000/admin-dashboard.html`
- **System Health & Observability (`X-Correlation-Id`):** `http://localhost:5000/health`
- **Swagger OpenAPI:** `http://localhost:5000/swagger`

---

## Deployment ke Microsoft Dynamics 365 (Dataverse)

```powershell
# 1. Autentikasi ke environment Dynamics 365 / Power Platform
pac auth create --environment https://<your-org>.crm5.dynamics.com

# 2. Import Solution (Unmanaged untuk Dev, atau _managed.zip untuk UAT/Prod)
pac solution import --path d365-solution/dist/TunasRideanServiceQueue.zip --activate-plugins --force-overwrite

# 3. Publish Customizations
pac solution publish
```

Registrasikan assembly strong-name signed `src/TunasRidean.ServiceQueue.Plugins/bin/Release/net462/TunasRidean.ServiceQueue.Plugins.dll` melalui **Plugin Registration Tool** / `pac plugin push` untuk:
- Custom APIs: `tr_CheckInVehicle`, `tr_CallNextQueue`, `tr_GateOutVehicle`
- Pre-Operation Update Step pada `tr_servicequeue`: `ServiceQueuePreUpdatePlugin`

---

## Cakupan Alur Bisnis & Edge Cases (E1–E11)

| Kode | Skenario | Implementasi & Uji |
| --- | --- | --- |
| **E1** | Nopol tidak ditemukan di IDMS (Customer Baru) | Tiket Non-Booking + flag `Customer Baru`; dilengkapi inline oleh SA (`TC-003`) |
| **E2** | Booking datang lebih awal/terlambat/beda hari | Config `BookingToleranceDays`: `0` = tanpa batas, `1..7` = ±N hari (`TC-002`) |
| **E3** | Nopol sama check-in dua kali di hari sama | Ditolak HTTP `409` dengan nomor antrian eksisting (`TC-004`) |
| **E4** | Salah ketik nomor polisi | Edit diizinkan hanya sebelum dipanggil + otomatis tercatat di Audit Log (`TC-005`) |
| **E5** | Customer tidak hadir saat dipanggil | Status `Absent` bisa dipanggil ulang s/d jam tutup `17:00`, lalu auto `NoShow` (`TC-008`) |
| **E6** | Dua SA klik `Panggil Berikutnya` bersamaan | Optimistic concurrency (`IfRowVersionMatches`) & atomic lock (`TC-007`: 10 SA paralel -> 1 klaim) |
| **E7** | API IDMS down / timeout | Fallback lokal (`Belum Terverifikasi` / `PendingSync`) + `IdmsRetrySyncJob` otomatis (`TC-010`) |
| **E8** | Customer pindah SA / SA berhalangan | Fitur Transfer SA + Audit Log + sinkronisasi ulang IDMS (`TC-008`) |
| **E9** | Antrian masih menunggu saat reset 00:00 | `DailyQueueResetJob` menutup sisa antrian sebagai `Cancelled` & counter mulai `001` (`TC-011`) |
| **E10** | Beberapa panggilan suara bersamaan | Monotonic `SequenceNo` + FIFO Web Speech API Queue `id-ID` (`TC-012`) |
| **E11** | Booking ganda nopol sama di hari sama | Otomatis memilih reservasi dengan jam terdekat (`TC-002`) |

---

## Data Uji Sintetis Mock IDMS

| Nomor Polisi | Skenario | Hasil yang Diharapkan |
| --- | --- | --- |
| `B 1234 XYZ` | Booking Hari Ini (Retail) | Tiket `B-xxx`, Retail wajib lunas + scan QR Gate Pass untuk Gate Out |
| `B 8888 TRN` | **E11** Booking Ganda Hari Sama | Otomatis memilih reservasi dengan jam terdekat (`RSV-2026-00102B`) |
| `B 5678 E2T` | **E2** Booking +2 Hari | Booking bila toleransi `>= 2` atau `0`; Non-Booking bila toleransi `1` |
| `B 9012 FAR` | **E2** Booking +14 Hari | Booking **hanya** bila toleransi diatur `0` (tanpa batas) |
| `B 7777 FLT` | Booking **Fleet** | Gate Out via input nopol **diizinkan tanpa lunas** (cek PKB Fleet IDMS) |
| `B 2468 NBK` | Non-Booking dikenal IDMS | Tiket `N-xxx`, menarik data Vehicle Info & WO PKB terakhir (`PKB-2026-08812`) |
| `B 3344 FLX` | Non-Booking **Fleet** | Gate Out via input nopol tanpa QR/lunas |
| `D 9999 NEW` | **E1** Customer Baru | Tiket `N-xxx` + flag `Customer Baru`, dilengkapi SA di `sa-console.html` |

---

## Peta Struktur Repositori & Dokumentasi Arsitektur

- **PDF Development & User Guide (Monochrome LaTeX):** [`documentation/TunasRidean_D365_ServiceQueue_Guide.pdf`](documentation/TunasRidean_D365_ServiceQueue_Guide.pdf)
- **21 Dokumen Arsitektur Kanonis (`docs/`):** [`docs/README.md`](docs/README.md) ([PRD](docs/PRD.md) · [Data Model](docs/DATA_MODEL.md) · [API Contract](docs/API_CONTRACT.md) · [Security](docs/SECURITY.md) · [Testing](docs/TESTING.md) · [Traceability](docs/TRACEABILITY.md) · [Operations](docs/OPERATIONS.md) · [Audit Report](docs/_AUDIT_REPORT.md))
- **4 Companion Handoff Artifacts (`planning/architect-docs-engine/`):**
  - [Decision Register](planning/architect-docs-engine/DECISION_REGISTER.md)
  - [Implementation Backlog](planning/architect-docs-engine/IMPLEMENTATION_BACKLOG.md)
  - [Security Verification Matrix](planning/architect-docs-engine/SECURITY_VERIFICATION_MATRIX.md)
  - [UI Review Scorecard](planning/architect-docs-engine/UI_REVIEW_SCORECARD.md)
