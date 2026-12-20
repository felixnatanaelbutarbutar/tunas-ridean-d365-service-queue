# Acceptance Criteria - Tunas Ridean Workshop Service Queue

## User or operator jobs

1. **Security Check-In & Gate Out:** Security dapat mendaftarkan kendaraan datang dalam hitungan detik di layar HP, memperbaiki salah ketik nopol sebelum dipanggil, dan memvalidasi kendaraan keluar sesuai aturan Retail (QR lunas) vs Fleet (nopol IDMS tanpa wajib lunas).
2. **Service Advisor Pelayanan Prioritas:** SA dapat login, menekan `Panggil Berikutnya` dengan prioritas Booking otomatis (serta pembatasan `Khusus Booking`), melayani penerimaan, melengkapi data Customer Baru, menyelesaikan layanan, memicu Counter Call pembayaran, dan mentransfer antrian bila berhalangan.
3. **Customer di Ruang Tunggu:** Customer melihat nomor antrian secara jelas di 2 layar Monitor TV tanpa kebocoran data pribadi dan mendengar panggilan Bahasa Indonesia yang jelas dan tidak saling bertabrakan.
4. **Admin / Kepala Bengkel:** Admin dapat mengatur aturan cabang (toleransi booking 0–7 hari, jam tutup 17:00, setting TTS, master SA), melihat jejak audit, dan mengevaluasi laporan KPI waktu tunggu & waktu layanan per SA.

## Acceptance cases

| Acceptance ID | Skenario Bisnis | Kriteria Lulus | Linked IDs | Status |
| --- | --- | --- | --- | --- |
| **US-001** | Check-In Booking, Non-Booking, Customer Baru, & Duplikat | Nopol booking dapat `B-001` (termasuk E2/E11), nopol WO dapat `N-001`, nopol baru dapat `N-002` + label `Customer Baru` (E1), check-in ulang hari sama ditolak dengan nomor eksisting (E3). | `REQ-001`, `REQ-002`, `REQ-003`, `REQ-004`, `TC-001`..`TC-004` | **Pass (Observed via xUnit & Live API)** |
| **US-002** | Edit Nopol Pra-Panggil & Audit Trail | Edit nopol sebelum dipanggil sukses & tercatat di Audit Log; setelah dipanggil ditolak server. | `REQ-004`, `NFR-005`, `TC-005` | **Pass (Observed via xUnit)** |
| **US-003** | Pemanggilan SA, `Khusus Booking`, & Concurrency Lock | `Panggil Berikutnya` mendahulukan Booking; SA `Khusus Booking` diblokir memanggil Non-Booking; 2+ SA klik bersamaan tidak pernah mendapat tiket sama. | `REQ-005`, `NFR-002`, `TC-006`, `TC-007` | **Pass (Observed via xUnit)** |
| **US-004** | Siklus Lengkap, Tidak Hadir (E5), Transfer SA (E8), & Reset (E9) | Transisi `CheckIn -> OnProgress -> Finish`, Recall saat `Absent`, auto `NoShow` saat 17:00, transfer SA terekam audit, dan reset 00:00 menutup sisa antrian sebagai `Cancelled`. | `REQ-006`, `REQ-003`, `TC-008`, `TC-011` | **Pass (Observed via xUnit & Live API)** |
| **US-005** | Monitor TV Dual-Sync & Suara TTS Indonesia (E10) | Monitor TV menampilkan urutan tanpa PII IDMS dan menghasilkan sequence suara Bahasa Indonesia FIFO (inspeksi visual browser & audio fisik masih direkomendasikan manual). | `REQ-007`, `NFR-004`, `TC-012` | **Pass Backend/Contract (Visual Not checked)** |
| **US-006** | Counter Call Pembayaran & Gate Out Retail vs Fleet | Counter Call memanggil customer pembayaran; Retail lunas dapat QR Gate Pass dan otomatis Gate Out saat scan; Retail belum lunas ditolak; Fleet boleh Gate Out via nopol tanpa lunas. | `REQ-008`, `TC-009` | **Pass (Observed via xUnit & Live API)** |
| **US-007** | Ketahanan IDMS Down (E7), KPI Per SA, & Paket D365 | Saat IDMS outage, check-in tetap berjalan lokal & otomatis sync saat pulih; KPI menampilkan waktu tunggu & layanan per SA; paket D365 Solution `.zip` & `net462` Plugins ter-build valid. | `REQ-009`, `REQ-010`, `NFR-001`, `NFR-003`, `TC-010`, `TC-011` | **Pass (Observed via xUnit, Live API & PAC CLI)** |

## Sign-off and readiness

- **Readiness State saat ini:** **PASS_WITH_WARNINGS** - seluruh komponen teknis, build, 12/12 automated tests, live API E2E, dan D365 Solution ZIP selesai & terverifikasi.
- **Stakeholder Sign-off:** `Unresolved` (menunggu penilaian tim rekrutmen teknis MSBU & Tunas Ridean setelah pengumpulan link GitHub).
