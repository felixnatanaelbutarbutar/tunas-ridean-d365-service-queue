# Technology Stack — Tunas Ridean Workshop Service Queue

## Observed stack

Komponen yang terverifikasi langsung pada workspace (`c:\my-project\MSBU Technical Test`) dan mesin lokal:

- **Runtime & SDK (Observed):** `.NET SDK 8.0.428` (`%USERPROFILE%\.dotnet\dotnet.exe`), Node.js `v24.16.0`, Git `2.54.0`, Python `3.13`.
- **Microsoft Power Platform CLI (Observed):** `pac` CLI `v1.44.2+gabfea56` (`Microsoft.PowerApps.CLI.Tool`).
- **Dataverse Plugin SDK (Observed):** `TunasRidean.ServiceQueue.Plugins` menargetkan `net462` dengan NuGet `Microsoft.CrmSdk.CoreAssemblies 9.0.2.56` dan `Microsoft.NETFramework.ReferenceAssemblies 1.0.3`, ditandatangani dengan strong-name key `TunasRidean.ServiceQueue.snk`.
- **Shared Domain Library (Observed):** `TunasRidean.ServiceQueue.Domain` multi-target `net8.0;net462` agar aturan bisnis inti (E1–E11, TTS builder, KPI) identik antara Dataverse Plugins (`net462`) dan Runtime/API (`.NET 8`).
- **Mock IDMS API (Observed):** `TunasRidean.ServiceQueue.MockIdmsApi` berbasis ASP.NET Core `.NET 8` + `Swashbuckle.AspNetCore 6.6.2`.
- **Local Dynamics 365 Runtime Host (Observed):** `TunasRidean.ServiceQueue.Host` berbasis ASP.NET Core `.NET 8`, `Microsoft.EntityFrameworkCore.Sqlite 8.0.11`, ASP.NET Core SignalR (built-in), dan `IHostedService` background jobs.
- **Testing Framework (Observed):** `xUnit` pada `tests/TunasRidean.ServiceQueue.Tests`.

## Proposed choices

- **Frontend / D365 Web Resources (Proposed):** HTML5 + CSS3 + Vanilla ES6 JavaScript tanpa bundler berat agar dapat langsung di-upload sebagai native Dynamics 365 Web Resources (`tr_/html/*`, `tr_/js/*`) dan bekerja dual-mode via adapter `tr_dataverse_client.js` (`Xrm.WebApi` di dalam D365, REST + SignalR di Local Host).
- **QR Code Generation & Scanning (Proposed):** Generasi QR SVG/Canvas ringan + pembacaan kamera via `BarcodeDetector` API / `html5-qrcode` dengan fallback input kode QR manual agar tetap berjalan di desktop tanpa kamera maupun HP Security.
- **Indonesian Voice Synthesis (Proposed):** Browser `window.speechSynthesis` (Web Speech API) ber-bahasa `id-ID` yang dikendalikan oleh FIFO Queue di sisi Monitor TV (E10) dengan pengaturan kecepatan/pitch dari konfigurasi cabang.
- **Dynamics 365 Packaging (Proposed):** Unpacked Dataverse Solution XML (`d365-solution/src/`) dikemas dengan `pac solution pack` menjadi paket Unmanaged dan Managed `.zip`.

## Alternatives and risks

| Area | Alternatif Dipertimbangkan | Risiko / Trade-off |
| --- | --- | --- |
| Dataverse Plugin vs Power Automate Only | Memakai Power Automate Cloud Flows untuk seluruh logika Check-In & Call Next | **Risiko:** Latency flow lebih tinggi dan sulit menjamin atomic optimistic locking (E6) saat 2 SA klik bersamaan. C# Plugin/Custom API memberikan eksekusi sinkron atomik dan strongly-typed. |
| Vanilla Web Resources vs PCF React | Membangun seluruh layar (TV Monitor, Security, SA, Admin) sebagai React PCF | **Trade-off:** PCF ideal untuk kontrol dalam form, tetapi layar penuh seperti Monitor TV (2 layar) dan Mobile Security lebih cepat, ringan, dan bebas konflik CSS bila memakai Custom Page / HTML Web Resource. |
| Browser Web Speech API vs Azure AI Speech | Azure Cognitive Services Speech TTS | **Trade-off:** Azure Speech menghasilkan suara lebih natural dan konsisten lintas browser, namun membutuhkan subscription & API key berbayar. Web Speech API gratis, zero-secret, dan dapat di-upgrade ke Azure Speech melalui abstraksi TTS provider. |
| SQLite Local Host vs SQL Server | SQL Server Express lokal | **Trade-off:** SQLite zero-install sehingga reviewer dapat langsung menjalankan `dotnet run` tanpa setup database engine; untuk produksi, persistence utama adalah Microsoft Dataverse. |

## Support and upgrade policy

- **Observed:** `.NET 8.0` adalah rilis Long-Term Support (LTS) Microsoft.
- **Observed:** Dataverse Sandbox Plugins saat ini memerlukan target `.NET Framework 4.6.2` (`net462`); seluruh aturan bisnis ditempatkan di `TunasRidean.ServiceQueue.Domain` (`net8.0;net462`) untuk mempermudah migrasi bila Microsoft membuka runtime plugin berbasis `.NET 8+` di masa depan.
- **Proposed:** Upgrade paket NuGet minor/patch dilakukan melalui `dotnet list package --outdated` dan wajib lulus seluruh unit & integration tests sebelum rilis Solution versi baru.
