# Changelog - Tunas Ridean Workshop Service Queue

## Unreleased

- Menunggu publikasi repositori GitHub dan review teknis MSBU / Tunas Ridean.

## Version history

- `v1.0.0` (2026-12-20):
  - Suite dokumentasi arsitektur `architect-docs-engine-premium` lengkap: 21 dokumen kanonis (`docs/`) + 4 companion handoff artifacts (`planning/architect-docs-engine/`).
  - `TunasRidean.ServiceQueue.Domain` (`net8.0;net462`) & `TunasRidean.ServiceQueue.Plugins` (`net462`, strong-name signed) untuk Custom APIs `tr_CheckInVehicle`, `tr_CallNextQueue`, `tr_GateOutVehicle`, dan `ServiceQueuePreUpdatePlugin`.
  - `TunasRidean.ServiceQueue.MockIdmsApi` (`.NET 8`) dengan fixture sintetis Tunas Ridean & Outage Simulator (E7).
  - `TunasRidean.ServiceQueue.Host` (`.NET 8` + EF Core SQLite + SignalR + 3 Scheduled Jobs E5/E7/E9) dan 5 Dual-Mode Web Resources (`index.html`, `security-mobile.html`, `sa-console.html`, `tv-monitor.html`, `admin-dashboard.html`).
  - Paket Dynamics 365 Solution (`d365-solution/dist/TunasRideanServiceQueue.zip` & `_managed.zip`) via `pac solution pack`.
  - GitHub Actions CI & Dynamics 365 ALM pipeline (`.github/workflows/ci-alm.yml`), Multi-Service Docker Compose (`Dockerfile.host`, `Dockerfile.idms`, `docker-compose.yml`), `/health` + `X-Correlation-Id` observability middleware, dan skrip ALM (`scripts/run-demo.ps1`, `scripts/deploy-d365.ps1`).
  - Dokumentasi lengkap: PDF monokrom XeLaTeX 33 halaman dengan Daftar Isi & 16 screenshot HD (`documentation/TunasRidean_D365_ServiceQueue_Guide.pdf`).
  - 13/13 `xUnit` integration, security & observability tests lulus + CI Passing + live E2E smoke test terverifikasi.
