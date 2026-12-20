# Product Requirements Document — Tunas Ridean Workshop Service Queue (Microsoft Dynamics 365 & .NET)

## Problem and evidence

- **User-specified:** Berdasarkan dokumen [Proses Bisnis Sistem Antrian Service Bengkel.txt](../Proses%20Bisnis%20Sistem%20Antrian%20Service%20Bengkel.txt), bengkel Tunas Ridean membutuhkan sistem antrian berbasis web (Monitor TV + Backend SA & Admin) dan mobile responsif (Check-In & Gate Out Security) yang membedakan antrian **Booking** dan **Non-Booking**, memanggil pelanggan dengan suara Bahasa Indonesia ter-generate otomatis, menetapkan antrian ke Service Advisor (SA) yang login, serta terintegrasi ke IDMS (`Reservation`, `Vehicle Information / Work Order`, dan `Service Queue`).
- **User-specified:** Konfirmasi HR MSBU (email 18 Des 2026 & WhatsApp Theodora 19 Des 2026) menegaskan bahwa khusus kandidat **System Engineer .NET 365 (penempatan klien Tunas Ridean)** pengerjaan **menggunakan platform Microsoft Dynamics 365** dan mengabaikan instruksi penggunaan Odoo.
- **User-specified (Tujuan bisnis / asumsi):** Mempercepat penerimaan kendaraan, membuat urutan layanan transparan bagi customer, memprioritaskan customer booking, dan menyediakan data waktu tunggu serta waktu layanan per SA sebagai dasar KPI.
- **Unresolved:** Spesifikasi autentikasi & URL produksi API IDMS belum tersedia (`Catatan Tambahan #9`: *"API IDMS belum ada (dependency, mockup pakai data contoh)"*).

## Users and constraints

| Aktor | Peran | Kanal | Evidence |
| --- | --- | --- | --- |
| Customer | Datang membawa kendaraan, menunggu panggilan SA & pembayaran, keluar via Gate Out | Melihat Monitor TV (2 layar identik), mendengar TTS Bahasa Indonesia | User-specified |
| Security | Login, Check-In kendaraan via input nomor polisi, melihat daftar check-in hari ini, koreksi nopol pra-panggil (E4), dan Gate Out (scan QR Retail / input nopol Fleet) | Web responsif di HP (kamera QR + input manual) | User-specified |
| Service Advisor (SA) | Login, panggil berikutnya / pilih nomor, panggil ulang, mulai layani, lengkapi customer baru (E1), selesai, Counter Call pembayaran, tidak hadir (E5), batal, transfer SA (E8) | Backend Web (D365 Model-Driven App & SA Console) | User-specified |
| Admin / Kepala Bengkel | Kelola master Cabang, SA & Counter (`Khusus Booking`), aturan toleransi booking, jam tutup, setting suara TTS, audit log, dan laporan KPI per SA | Backend Web (D365 / Admin Portal) | User-specified |
| Monitor TV | Menampilkan antrian Booking & Non-Booking (hanya nomor antrian, tanpa PII IDMS) dan memutar antrian suara panggilan berurutan | Halaman Web Display (2 monitor: depan meja SA & ruang tunggu) | User-specified |
| IDMS | Sumber data `Reservation`, `Vehicle Information`, `Work Order (PKB)` & penerima `Service Queue` | Mock REST API (dependency eksternal belum tersedia) | User-specified |

**Batasan utama:**
- **User-specified:** Skala awal 1 cabang dengan beberapa SA dan 2 monitor TV dengan tampilan identik.
- **User-specified:** Data IDMS (Vehicle Information/WO/Customer) **hanya** disimpan dan ditampilkan di backend SA/Admin; Monitor TV hanya menampilkan nomor antrian.
- **User-specified:** Platform Microsoft Dynamics 365 + .NET (mengabaikan Odoo).

## Scope

**In scope (User-specified & Proposed):**
- Dataverse schema (`tr_branch`, `tr_serviceadvisor`, `tr_queuecounter`, `tr_servicequeue`, `tr_queueauditlog`, `tr_voiceannouncement`) dan Dynamics 365 Solution package (`pac solution pack`).
- C# .NET Dataverse Plugins & Custom APIs (`net462`, strong-name signed) untuk orkestrasi bisnis inti.
- Mock IDMS Web API (`.NET 8`) dengan data sintetis realistis & simulator outage (E7).
- Local Dynamics 365 Runtime Host (`.NET 8` + SQLite + SignalR + 3 Background Jobs) agar seluruh aplikasi & UI dapat diuji end-to-end secara langsung maupun di-import ke Dataverse.
- 4 antarmuka web dual-mode: Mobile Security, Backend SA Console, Monitor TV (TTS Indonesia), dan Admin & KPI Dashboard.
- Penanganan seluruh 11 edge cases (**E1–E11**) dan automated test suite (`xUnit`).

**Out of scope:**
- Integrasi langsung ke server IDMS produksi Tunas Ridean (**Not applicable** — endpoint produksi tidak disediakan; digantikan Mock IDMS API per Catatan #9).
- Perangkat keras printer termal fisik & mesin EDC pembayaran (**Not applicable** — tiket & QR Gate Pass disediakan secara digital/print-browser).

## Functional requirements

| ID | Kebutuhan Fungsional | Sumber / Edge Case | Status |
| --- | --- | --- | --- |
| **REQ-001** | Check-In Security dengan input nomor polisi -> inquiry IDMS `Reservation` (`Scheduled Arrival Date And Time`), evaluasi toleransi booking `0` (tanpa batas) atau `1..7` hari (**E2**), serta pilih jam terdekat jika booking ganda (**E11**). | Alur Utama 1–4a, E2, E11, Catatan #2 | User-specified |
| **REQ-002** | Jika tidak ada booking yang memenuhi syarat, inquiry IDMS `Vehicle Information` & `Work Order` (tanggal PKB terakhir) untuk membuat tiket Non-Booking; jika tidak ditemukan di keduanya, tandai `Customer Baru` (**E1**) agar dilengkapi SA di backend. | Alur Utama 4b, E1, Catatan #3 | User-specified |
| **REQ-003** | Penomoran antrian terpisah `B-001` (Booking) dan `N-001` (Non-Booking), mulai dari 1 dan reset otomatis setiap hari pukul 00:00; antrian yang masih `Check In` saat reset ditutup otomatis sebagai `Cancelled` ("Batal / Tidak Terlayani") (**E9**). | Ringkasan, Alur 12, E9, Catatan #7 | User-specified |
| **REQ-004** | Tolak check-in duplikat untuk nomor polisi yang sama di hari yang sama sambil menampilkan nomor antrian eksisting (**E3**); izinkan edit nomor polisi oleh Security/SA hanya sebelum antrian dipanggil dan catat ke audit log (**E4**). | E3, E4 | User-specified |
| **REQ-005** | Pemanggilan SA: antrian Booking tampil di atas & tombol `Panggil Berikutnya` memprioritaskan Booking dulu, SA tetap bisa memilih nomor manual, SA bertanda `Khusus Booking` hanya bisa memanggil Booking, dengan concurrency locking atomik agar 2 SA bersamaan tidak mendapat nomor yang sama (**E6**). | Alur 7, E6, Catatan #1 | User-specified |
| **REQ-006** | Siklus status lengkap `Check In -> On Progress -> Finish -> Gate Out`, mendukung `Panggil Ulang`, `Tidak Hadir` (tetap bisa dipanggil ulang s/d jam tutup cabang default 17:00 lalu otomatis `No Show` — **E5**), `Batal`, dan `Transfer ke SA lain` (**E8**). | Bagian 4, E5, E8, Catatan #4, #10 | User-specified |
| **REQ-007** | Monitor TV (2 layar identik tersinkron) menampilkan panel Booking & Non-Booking, nomor sedang dipanggil (besar), daftar menunggu **tanpa** mengekspos data PII/kendaraan IDMS, serta memutar suara TTS Bahasa Indonesia (*"Nomor antrian B 3, kendaraan B 1234 XYZ, silakan menuju meja 2"*) secara berurutan via FIFO queue (**E10**). | Bagian 1, 7, E10, Catatan #8, #11, #12 | User-specified |
| **REQ-008** | Setelah pekerjaan selesai (`Finish`), SA memicu `Counter Call` (suara + monitor TV) untuk proses pembayaran; setelah lunas, Retail mendapat QR Gate Pass dan Security scan QR untuk Gate Out otomatis; Fleet boleh Gate Out via input nopol & cek PKB IDMS tanpa wajib lunas; Retail belum lunas ditolak. | Bagian 4, Catatan #5, #6 | User-specified |
| **REQ-009** | Kirim data antrian ke IDMS `Service Queue` saat Check-In dan saat dipanggil/assign SA (serta perubahan status); jika IDMS down/timeout (**E7**), antrian tetap dibuat lokal sebagai Non-Booking (`Belum Terverifikasi` / `PendingSync`) dan disinkron ulang otomatis saat IDMS pulih. | Bagian 6, E7, Catatan #9 | User-specified |
| **REQ-010** | Portal Admin/Kepala Bengkel untuk mengelola Master Cabang (jam tutup, toleransi booking, setting TTS), Master SA & Counter (`Khusus Booking`), Audit Log, dan Laporan KPI (jumlah antrian, waktu tunggu rata-rata, dan waktu layanan per SA). | Bagian 2, 7, Catatan #14 | User-specified |

## Non-functional requirements

| ID | Kebutuhan Non-Fungsional | Target / Kriteria | Status |
| --- | --- | --- | --- |
| **NFR-001** | Kepatuhan platform **Microsoft Dynamics 365 & .NET**: tersedia Dataverse Solution package (`.zip`), strong-name signed `.NET Framework 4.6.2` Dataverse Plugins (`Microsoft.Xrm.Sdk`), dan `Xrm.WebApi` Web Resources. | Build bersih 0 error + `pac solution pack` sukses | User-specified |
| **NFR-002** | Keamanan konkurensi atomik pada alokasi counter harian dan `Panggil Berikutnya` (**E6**). | Zero double-assignment pada uji konkurensi paralel | User-specified |
| **NFR-003** | Ketahanan terhadap gangguan API IDMS (**E7**). | Check-In lokal tetap berhasil < 3 detik saat IDMS error/timeout & retry otomatis berhasil saat IDMS pulih | User-specified |
| **NFR-004** | Isolasi privasi Monitor TV (**Catatan #8**). | Payload API Monitor TV & DOM HTML tidak memuat nama customer, nomor telepon, VIN, atau nomor PKB | User-specified |
| **NFR-005** | Keterlacakan audit untuk edit nopol (**E4**), transfer SA (**E8**), pembatalan, Gate Out, dan sinkronisasi IDMS. | Setiap aksi mutasi sensitif menulis baris immutable di `tr_queueauditlog` | User-specified |
| **NFR-006** | Responsivitas layar HP untuk Security (termasuk scan QR via kamera) serta aksesibilitas keyboard, kontras warna, dan feedback status yang jelas di semua layar. | Dapat dioperasikan pada viewport mobile (375px+) dan desktop/TV (1280px–1920px) | Proposed |

## Open decisions

- **Unresolved (ADR-005):** Skema autentikasi produksi IDMS (OAuth2 Client Credentials vs API Key vs Dataverse internal lookup jika IDMS berada pada tenant Dataverse yang sama) — perlu konfirmasi tim IT Tunas Ridean sebelum go-live.
- **Unresolved:** Role & hak akses tenant Power Platform produksi (apakah pengguna Security memakai akun Dataverse Team Member atau portal terpisah) — saat ini dimodelkan dengan role berbasis profil pada runtime lokal dan Security Roles di panduan D365.
- **Unresolved:** Apakah cetak fisik tiket antrian di Security menggunakan thermal printer Bluetooth atau hanya tampil layar/browser print — saat ini disediakan opsi tampilan tiket + browser print (opsional sesuai Alur 6).
