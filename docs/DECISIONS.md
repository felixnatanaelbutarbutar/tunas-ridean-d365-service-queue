# Architecture Decision Records - Tunas Ridean Workshop Service Queue

Catatan detail opsi, trade-off, dampak lintas ID, dan kondisi peninjauan ulang tersedia di companion artifact: [DECISION_REGISTER.md](../planning/architect-docs-engine/DECISION_REGISTER.md).

## Decision records

### ADR-001 - Pemilihan Platform Microsoft Dynamics 365 & .NET (Mengabaikan Odoo)
- **Status:** Approved (User-specified)
- **Ringkasan:** Sistem dibangun di atas ekosistem Microsoft Dynamics 365 (Dataverse, Custom APIs, C# `.NET` Plugins, Model-Driven App Solution, dan Web Resources) sesuai arahan email seleksi & konfirmasi WhatsApp HR MSBU untuk posisi System Engineer .NET 365 (Tunas Ridean).
- **Keterkaitan:** `REQ-001`..`REQ-010`, `NFR-001`.

### ADR-002 - Shared Multi-Target Domain Library (`net8.0;net462`) & Strong-Name Signed Dataverse Plugins
- **Status:** Proposed (Implemented in codebase - Observed)
- **Ringkasan:** Memisahkan aturan bisnis inti (E1–E11, normalisasi nopol, format `B-001`/`N-001`, builder TTS, validasi Gate Out, perhitungan KPI) ke library `TunasRidean.ServiceQueue.Domain` (`net8.0;net462`) yang ditandatangani `.snk` sehingga dipakai identik oleh `TunasRidean.ServiceQueue.Plugins` (`net462` Dataverse Sandbox) maupun `TunasRidean.ServiceQueue.Host` & `Tests` (`net8.0`).
- **Keterkaitan:** `NFR-001`, `NFR-002`, `REQ-001`..`REQ-010`.

### ADR-003 - Dual-Mode Dynamics 365 Web Resources (`Xrm.WebApi` + Local `.NET 8` Host Fallback)
- **Status:** Proposed
- **Ringkasan:** Seluruh 4 antarmuka web (`security-mobile.html`, `sa-console.html`, `tv-monitor.html`, `admin-dashboard.html`) memakai adapter `tr_dataverse_client.js` yang otomatis mendeteksi `window.parent.Xrm.WebApi` saat dijalankan di dalam Dynamics 365, dan otomatis menggunakan Local Host REST + SignalR saat dijalankan lokal (`dotnet run`) untuk demonstrasi & pengujian cepat tanpa ketergantungan tenant.
- **Keterkaitan:** `NFR-001`, `UI-001`..`UI-005`, `EP-001`..`EP-008`.

### ADR-004 - Atomic Optimistic Concurrency Locking untuk Counter Harian & Panggil Berikutnya (E6)
- **Status:** Proposed
- **Ringkasan:** Menggunakan `ConcurrencyBehavior.IfRowVersionMatches` (retry loop) di Dataverse Plugin dan `SemaphoreSlim` + EF Core `RowVersion` concurrency token di Local Host untuk mencegah 2 SA mengambil nomor antrian yang sama saat klik bersamaan maupun tabrakan nomor urutan saat check-in paralel.
- **Keterkaitan:** `REQ-003`, `REQ-005`, `NFR-002`, `THREAT-005`.

### ADR-005 - Mock IDMS API & Hybrid Gateway dengan Outage Simulator (E7)
- **Status:** Proposed
- **Ringkasan:** Karena API IDMS produksi belum tersedia (`Catatan #9`), dibuat `TunasRidean.ServiceQueue.MockIdmsApi` dengan data sintetis Tunas Ridean serta `HybridIdmsGateway` (mode embedded default atau HTTP eksternal via konfigurasi `Idms:BaseUrl`) lengkap dengan toggle simulasi gangguan untuk membuktikan alur fallback & retry otomatis E7.
- **Keterkaitan:** `REQ-001`, `REQ-002`, `REQ-008`, `REQ-009`, `NFR-003`, `EP-009`..`EP-012`.

### ADR-006 - Indonesian TTS Berbasis Web Speech API (`id-ID`) dengan Monotonic FIFO Announcement Queue (E10)
- **Status:** Proposed
- **Ringkasan:** Setiap pemanggilan SA atau Counter Call Pembayaran menghasilkan record `tr_voiceannouncement` dengan nomor urut monotonik; Monitor TV memutar antrian suara lewat FIFO queue lokal secara sekuensial agar panggilan bersamaan tidak saling memotong, dan hanya menampilkan nomor antrian di layar (tanpa PII IDMS per Catatan #8).
- **Keterkaitan:** `REQ-007`, `REQ-008`, `NFR-004`, `UI-004`, `THREAT-002`.

## Proposed decisions

Semua keputusan selain `ADR-001` berstatus **Proposed** menunggu peninjauan stakeholder teknis Tunas Ridean / MSBU saat review submission. Detail evaluasi opsi dan trade-off terdokumentasi di [DECISION_REGISTER.md](../planning/architect-docs-engine/DECISION_REGISTER.md).

## Revisit conditions

- **ADR-001:** Tidak berubah kecuali lingkup posisi berubah dari System Engineer .NET 365.
- **ADR-002:** Tinjau ulang jika Microsoft Dataverse mendukung runtime plugin `.NET 8+` secara GA.
- **ADR-003:** Tinjau ulang jika Tunas Ridean memilih Power Apps Canvas App terpisah untuk Security Mobile dibandingkan Responsive HTML Web Resource.
- **ADR-004:** Tinjau ulang menjadi distributed Redis/SQL lock jika Local Host di-deploy multi-instance di luar Dataverse.
- **ADR-005:** Wajib diganti dengan endpoint, autentikasi OAuth2/Entra ID, dan kontrak resmi IDMS begitu tim IDMS Tunas Ridean merilis spesifikasi API.
- **ADR-006:** Upgrade ke Azure AI Speech Neural TTS (`id-ID-GadisNeural` / `id-ID-ArdiNeural`) jika dibutuhkan kualitas suara seragam pada perangkat TV signage tanpa dukungan voice pack `id-ID` bawaan OS.
