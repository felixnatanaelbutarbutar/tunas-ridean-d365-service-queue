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

### Menjalankan Local Runtime (Zero-Config Demo)
```powershell
$env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet"
$env:Path = "$env:USERPROFILE\.dotnet;$env:USERPROFILE\.dotnet\tools;$env:Path"
dotnet run --project src/TunasRidean.ServiceQueue.Host
```
Buka `http://localhost:5000` untuk memilih peran: Security Mobile, SA Console, Monitor TV #1/#2, Admin & KPI Portal, atau Swagger API (`/swagger`).

### Variabel Konfigurasi (`appsettings.json`)
- `ConnectionStrings:DefaultConnection` - path SQLite lokal (default `Data Source=data/servicequeue.db`).
- `Idms:BaseUrl` - kosong = gunakan Embedded Mock IDMS; isi `http://localhost:5100` atau URL IDMS aktual untuk mode HTTP eksternal.
- `TimeZoneOffsetHours` - default `7` (WIB / Asia/Jakarta).

## Deploy and recovery

### Deploy ke Microsoft Dynamics 365 via `pac` CLI
```powershell
# 1. Authenticate ke environment Dataverse target
pac auth create --environment https://<org>.crm5.dynamics.com

# 2. Import Solution (Unmanaged untuk Dev, atau _managed.zip untuk UAT/Prod)
pac solution import --path d365-solution/dist/TunasRideanServiceQueue.zip --activate-plugins --force-overwrite

# 3. Publish semua customizations
pac solution publish
```
- **Plugin Registration:** Registrasikan `src/TunasRidean.ServiceQueue.Plugins/bin/Release/net462/TunasRidean.ServiceQueue.Plugins.dll` (gunakan ILMerge/Plugin Package `.nupkg` jika menyertakan `TunasRidean.ServiceQueue.Domain.dll`, atau `pac plugin init` package deployment) dan isi **Unsecure Configuration** dengan Base URL IDMS API.
- **Recovery:** Jika import Managed gagal, Dataverse otomatis rollback transaksi import; untuk Local Host, hapus `data/servicequeue.db` dan restart untuk inisialisasi ulang.

## Monitoring and incidents

- **Health & Sync Visibility:** Tab `IDMS Sync & Scheduled Jobs` di Admin Dashboard menampilkan jumlah antrian `PendingSync`/`Failed`, status simulasi IDMS, dan tombol trigger retry manual (`EP-008`).
- **Audit Trail:** Semua perubahan nopol (E4), transfer SA (E8), pembatalan, dan Gate Out tercatat pada `tr_queueauditlog`.
- **Insiden IDMS Down (E7):** Sistem otomatis beralih ke mode lokal (`IsUnverified = true`, `PendingSync`); Security tetap dapat melayani check-in tanpa antrean fisik berhenti, lalu `IdmsRetrySyncJob` menyinkronkan ulang saat IDMS pulih.

## Not applicable or unresolved

- **Unresolved:** Konfigurasi Azure Application Insights / Dataverse Plug-in Trace Log retention untuk lingkungan produksi Tunas Ridean.
- **Not applicable:** Multi-region geo-replication - brief menetapkan skala 1 cabang dengan 2 monitor lokal.
