# Agent & Engineering Working Guide - Tunas Ridean Workshop Service Queue

## Repository map

- `TunasRidean.ServiceQueue.sln` - Root .NET Solution.
- `src/TunasRidean.ServiceQueue.Domain/` - Shared multi-target (`net8.0;net462`) Entities, Enums, IDMS Contracts, dan `QueueBusinessRules` (E1–E11, TTS, KPI).
- `src/TunasRidean.ServiceQueue.Plugins/` - Strong-name signed (`net462`) Microsoft Dynamics 365 Dataverse Plugins & Custom APIs (`Microsoft.Xrm.Sdk`).
- `src/TunasRidean.ServiceQueue.MockIdmsApi/` - ASP.NET Core `.NET 8` Mock IDMS Server (`Reservation`, `Vehicle/WO`, `Gate Status`, `Service Queue`, Outage Simulator E7).
- `src/TunasRidean.ServiceQueue.Host/` - ASP.NET Core `.NET 8` Local Dynamics 365 Runtime Host (EF Core SQLite, SignalR Hub, Scheduled Background Jobs E5/E7/E9, REST & Swagger).
- `src/TunasRidean.ServiceQueue.WebResources/` - Dual-mode HTML/CSS/JS Dynamics 365 Web Resources (`tr_dataverse_client.js`, `tr_servicequeue_form.js`, `index.html`, `security-mobile.html`, `sa-console.html`, `tv-monitor.html`, `admin-dashboard.html`).
- `d365-solution/` - Unpacked Dataverse Solution XML (`src/`) dan hasil build paket `pac solution pack` (`dist/`).
- `tests/TunasRidean.ServiceQueue.Tests/` - xUnit test suite covering domain rules, concurrency locking (E6), dan seluruh edge cases E1–E11.
- `docs/` - 21 dokumen arsitektur kanonis (`architect-docs-engine-premium`).
- `planning/architect-docs-engine/` - 4 companion handoff artifacts (`DECISION_REGISTER.md`, `IMPLEMENTATION_BACKLOG.md`, `SECURITY_VERIFICATION_MATRIX.md`, `UI_REVIEW_SCORECARD.md`).

## Working rules

1. **Single Source of Business Rules:** Seluruh aturan inti (toleransi booking E2, booking ganda E11, normalisasi nopol, format `B-001`/`N-001`, aturan `Khusus Booking`, validasi Gate Out, builder TTS) harus tinggal di `TunasRidean.ServiceQueue.Domain` agar Dataverse Plugins (`net462`) dan Local Host (`.NET 8`) tidak pernah menyimpang.
2. **Privasi Monitor TV (`NFR-004`):** Jangan pernah menambahkan field `CustomerName`, `CustomerPhone`, `VehicleModel`, `Vin`, atau `IdmsWorkOrderNo` ke endpoint `GET /api/tv/state` atau `tv-monitor.html`.
3. **Kepatuhan `net462`:** `Domain` dan `Plugins` harus selalu bebas dari API .NET Core-only (`ValueTuple` bawaan, `System.Text.Json`, dsb.) pada branch `net462` agar selalu siap di-register ke Dataverse Sandbox.
4. **Evidence Discipline:** Jangan menandai task/test `Done` atau `Pass` sebelum dijalankan dan output-nya terverifikasi.

## Commands and verification

```powershell
# Pastikan .NET 8 & PAC CLI ada di PATH
$env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet"
$env:Path = "$env:USERPROFILE\.dotnet;$env:USERPROFILE\.dotnet\tools;$env:Path"

# Build seluruh solution (.NET 8 + net462 D365 Plugins)
dotnet build TunasRidean.ServiceQueue.sln -c Release

# Jalankan seluruh automated tests (xUnit)
dotnet test TunasRidean.ServiceQueue.sln -c Release --verbosity normal

# Pack Dynamics 365 Solution (Unmanaged & Managed ZIP)
pac solution pack --zipfile d365-solution/dist/TunasRideanServiceQueue_unmanaged.zip --folder d365-solution/src --packagetype Unmanaged
pac solution pack --zipfile d365-solution/dist/TunasRideanServiceQueue_managed.zip --folder d365-solution/src --packagetype Managed

# Jalankan aplikasi lokal (Host + Embedded Mock IDMS + 4 UI Web Resources + Swagger)
dotnet run --project src/TunasRidean.ServiceQueue.Host
```

## Definition of done

- `dotnet build TunasRidean.ServiceQueue.sln -c Release` lulus dengan 0 error & 0 warning.
- `dotnet test` lulus 100% mencakup seluruh skenario utama dan E1–E11 termasuk uji konkurensi E6.
- `pac solution pack` menghasilkan paket Unmanaged & Managed `.zip` yang valid.
- End-to-end API & UI smoke test terverifikasi pada Local Host (Check-In -> Call Next -> Start -> Finish -> Counter Call -> Paid QR -> Gate Out + Fleet Gate Out + IDMS Outage E7 + Jobs E5/E9).
- Seluruh 21 dokumen di `docs/` dan 4 companion di `planning/architect-docs-engine/` selaras dengan kode aktual dan status evidence terbaru.
