# Operations & Deployment Runbook - Tunas Ridean Workshop Service Queue

## Observed topology

- **Local Development & Reviewer Runtime (Observed/Target):**
  - `TunasRidean.ServiceQueue.Host` (`http://localhost:5000`) - melayani 4 Web Resources, REST API, Swagger UI (`/swagger`), SignalR Hub (`/hubs/queue`), Embedded Mock IDMS API, SQLite database lokal (`data/servicequeue.db`), dan 3 Scheduled Background Services.
  - `TunasRidean.ServiceQueue.MockIdmsApi` (opsional berdiri sendiri di `http://localhost:5100`) - dapat diaktifkan dengan mengisi `Idms:BaseUrl` di `appsettings.json`.
- **Microsoft Dynamics 365 / Power Platform Target Topology (Proposed):**
  - Dataverse Environment (Developer / Sandbox / Production) yang meng-import `d365-solution/dist/TunasRideanServiceQueue.zip` (Unmanaged) atau `TunasRideanServiceQueue_managed.zip` (Managed).
  - Plugin Assembly `TunasRidean.ServiceQueue.Plugins.dll` (`net462`, strong-name signed) diregistrasikan via Plugin Registration Tool / `pac plugin push` dengan step Pre-Operation Update (`tr_servicequeue`) dan 3 Custom APIs (`tr_CheckInVehicle`, `tr_CallNextQueue`, `tr_GateOutVehicle`).
  - Azure Functions Timer Trigger / Power Automate Scheduled Cloud Flows menjalankan job 00:00 (E9), 17:00 (E5), dan retry IDMS tiap 1–5 menit (E7).

## Configuration and startup

### Menjalankan Local Runtime (Zero-Config Demo atau Docker Compose)
```powershell
# Opsi A: One-click PowerShell demo script (build + 13/13 tests + run)
.\scripts\run-demo.ps1

# Opsi B: Multi-service Docker Compose (Host :5000 <-> MockIdmsApi :5100)
docker compose up --build
```
Buka `http://localhost:5000` untuk memilih peran: Security Gate, SA Console, Monitor TV #1/#2, Admin & KPI Portal, System Health (`/health`), atau Swagger API (`/swagger`).

### Variabel Konfigurasi (`appsettings.json`)
- `ConnectionStrings:DefaultConnection` - path SQLite lokal (default `Data Source=data/servicequeue.db`).
- `Idms:BaseUrl` - kosong = gunakan Embedded Mock IDMS; isi `http://localhost:5100` atau URL IDMS aktual untuk mode HTTP eksternal.
- `TimeZoneOffsetHours` - default `7` (WIB / Asia/Jakarta).

## Deploy and recovery

### Deploy ke Microsoft Dynamics 365 via `pac` CLI atau Skrip ALM
```powershell
# Opsi otomatis menggunakan skrip ALM
.\scripts\deploy-d365.ps1 -EnvironmentUrl "https://<org>.crm5.dynamics.com" -PackageType Unmanaged

# Atau manual per langkah:
pac auth create --environment https://<org>.crm5.dynamics.com
pac solution import --path d365-solution/dist/TunasRideanServiceQueue.zip --activate-plugins --force-overwrite
pac solution publish
```
CI/CD otomatis berjalan pada setiap push ke `main` melalui `.github/workflows/ci-alm.yml` (build `.NET 8` + `net462` Plugins, 13/13 xUnit tests, `pac solution pack`, dan upload artifact `.zip` + signed Plugin DLL).
- **Plugin Registration:** Registrasikan `src/TunasRidean.ServiceQueue.Plugins/bin/Release/net462/TunasRidean.ServiceQueue.Plugins.dll` (gunakan ILMerge/Plugin Package `.nupkg` jika menyertakan `TunasRidean.ServiceQueue.Domain.dll`, atau `pac plugin init` package deployment) dan isi **Unsecure Configuration** dengan Base URL IDMS API.
- **Recovery:** Jika import Managed gagal, Dataverse otomatis rollback transaksi import; untuk Local Host, hapus `data/servicequeue.db` dan restart untuk inisialisasi ulang.

## Monitoring and incidents

- **Health & Observability:** Endpoint `GET /health` melaporkan status konektivitas SQLite DB, status IDMS (`Healthy`/`Degraded`), jumlah `pendingIdmsSyncCount`, dan `correlationId` (`X-Correlation-Id` + `X-Response-Time-Ms` headers pada setiap response). Tab `IDMS Sync & Scheduled Jobs` di Admin Dashboard menampilkan detail sync & kontrol manual.
- **Audit Trail:** Semua perubahan nopol (E4), transfer SA (E8), pembatalan, dan Gate Out tercatat pada `tr_queueauditlog`.
- **Insiden IDMS Down (E7):** Sistem otomatis beralih ke mode lokal (`IsUnverified = true`, `PendingSync`); Security tetap dapat melayani check-in tanpa antrean fisik berhenti, lalu `IdmsRetrySyncJob` menyinkronkan ulang saat IDMS pulih.

## Not applicable or unresolved

- **Unresolved:** Konfigurasi Azure Application Insights / Dataverse Plug-in Trace Log retention untuk lingkungan produksi Tunas Ridean.
- **Not applicable:** Multi-region geo-replication - brief menetapkan skala 1 cabang dengan 2 monitor lokal.
