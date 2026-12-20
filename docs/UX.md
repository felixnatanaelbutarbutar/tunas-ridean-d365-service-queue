# UX Flows & Interaction Design - Tunas Ridean Workshop Service Queue

## Users and tasks

| Aktor | Tugas Utama | Lingkungan Fisik |
| --- | --- | --- |
| Security | Memasukkan nopol secepat mungkin saat mobil masuk gerbang, mengoreksi salah ketik sebelum dipanggil, dan memvalidasi kendaraan keluar (scan QR Retail / input nopol Fleet) | Pos gerbang (luar ruangan, layar HP, koneksi bisa fluktuatif) |
| Service Advisor (SA) | Memilih profil SA / login, memanggil antrian berikutnya (prioritas Booking), melayani penerimaan, melengkapi data customer baru, menyelesaikan layanan, memanggil pembayaran, atau transfer SA | Meja penerimaan bengkel (PC/monitor Dynamics 365) |
| Customer | Melihat nomor antrian & meja tujuan di TV, mendengar panggilan suara Bahasa Indonesia | Ruang tunggu & area depan meja SA (2 monitor TV) |
| Admin / Kepala Bengkel | Mengatur toleransi booking, jam tutup, daftar SA `Khusus Booking`, memantau KPI waktu tunggu/layanan per SA, dan memverifikasi audit/sync IDMS | Ruang Kepala Bengkel (PC Dynamics 365) |

## Journey flows

### FLOW-001 - Security Vehicle Check-In (`UI-002` -> `EP-001`)
1. Security membuka tab **Check In** di `security-mobile.html`, memasukkan nomor polisi (mis. `B 1234 XYZ`), lalu menekan **Check In**.
2. Sistem mengecek duplikat hari ini (E3), lalu inquiry IDMS `Reservation` (E2/E11) -> `Vehicle/WO` (E1) atau fallback lokal jika IDMS down (E7).
3. Kartu hasil tiket tampil **inline** menampilkan nomor besar (`B-001` atau `N-001`), badge tipe (`BOOKING` / `NON-BOOKING` / `CUSTOMER BARU` / `BELUM TERVERIFIKASI`), status sync IDMS, dan tombol `Cetak / Reset`.

### FLOW-002 - Pre-Call License Plate Correction (`UI-002` / `UI-003` -> `EP-004`)
1. Security (di tab **Daftar Hari Ini**) atau SA melihat antrian berstatus `Waiting` (belum dipanggil).
2. Operator mengklik tombol **Edit Nopol** yang membuka input inline pada baris tiket tersebut.
3. Simpan -> sistem memvalidasi tiket belum dipanggil, menormalisasi nopol baru, memperbarui antrian, dan menulis `OldPlate -> NewPlate` ke `tr_queueauditlog`.

### FLOW-003 - Service Advisor Priority Call, Recall, Absent & Start Service (`UI-003` + `UI-004` -> `EP-002`, `EP-005`)
1. SA memilih profil login (mis. Meja 2 - Dina Maharani, atau Meja 1 - Rizky Pratama `Khusus Booking`).
2. SA menekan **Panggil Berikutnya** (atau memilih nomor spesifik yang diizinkan). Lock atomik (E6) mengklaim tiket, mengirim status ke IDMS, dan menambahkan suara ke FIFO Queue Monitor TV (E10).
3. Monitor TV menyalakan kartu panggilan besar & memutar TTS Bahasa Indonesia.
4. Jika customer hadir -> SA klik **Mulai Layani** (`On Progress`, mencatat waktu tunggu). Jika tidak hadir -> SA klik **Tidak Hadir** (`Absent`, tetap dapat dipanggil ulang s/d jam tutup 17:00 sebelum auto `No Show` E5).

### FLOW-004 - New Customer Completion & SA Transfer (`UI-003` -> `EP-005`)
1. Untuk tiket berbadge **Customer Baru (E1)**, panel detail SA menampilkan form inline untuk melengkapi Nama, Telepon, Model Kendaraan, Warna, dan Tipe Customer (`Retail`/`Fleet`).
2. Jika SA berhalangan (**E8**), SA memilih SA tujuan pada kontrol **Transfer SA** inline -> sistem memindahkan penugasan, mencatat audit log, dan sinkron ke IDMS.

### FLOW-005 - Service Finish, Payment Counter Call & QR Gate Pass (`UI-003` + `UI-004` -> `EP-005`)
1. Setelah bengkel selesai mengerjakan kendaraan, SA klik **Selesai (Finish)** -> mencatat `ServiceDurationMinutes`.
2. SA klik **Counter Call (Pembayaran)** -> Monitor TV menampilkan banner pembayaran & memutar suara TTS memanggil customer ke kasir/meja.
3. Setelah pembayaran diterima (untuk Retail), SA/Kasir klik **Konfirmasi Lunas & Buat QR Gate Pass** -> sistem menampilkan QR Gate Pass digital (siap dicetak atau di-scan Security).

### FLOW-006 - Security Gate Out (`UI-002` -> `EP-003`)
1. Security membuka tab **Gate Out**.
2. **Customer Retail:** Security menekan **Scan QR Kamera** (atau tempel token QR saat demo desktop) -> sistem memverifikasi lunas -> status otomatis berubah `GateOut` dengan konfirmasi hijau.
3. **Customer Fleet:** Security memasukkan nomor polisi -> sistem mengecek PKB IDMS (`CustomerType = Fleet`) -> mengizinkan `GateOut` tanpa pelunasan. Jika ternyata `Retail` belum lunas -> tampil peringatan merah tegas beserta alasan penolakan.

## Form placement and overlays

- **Default Page-Level / Inline:** Seluruh form utama (`FLOW-001` s/d `FLOW-006`) dirender **langsung di halaman atau inline** pada panel aktif (bukan modal bertumpuk) agar Security & SA selalu melihat daftar antrian aktif dan status terakhir.
- **Tidak ada main-task modal:** Hanya dialog konfirmasi ringan untuk aksi destruktif (`Batal Antrian` / `Reset Harian Manual`) atau preview cetak QR bila diminta operator.

## Interaction states

- Setiap tombol aksi menampilkan indikator loading singkat dan status disable saat request berjalan.
- Monitor TV menampilkan badge status koneksi real-time (`SignalR Connected` / `Polling Fallback`) serta antrian suara TTS yang sedang menunggu diputar.

## Accessibility and recovery

- Semua input memiliki `<label for="...">` eksplisit, dukungan submit dengan `Enter`, fokus keyboard yang terlihat (`:focus-visible`), dan pengumuman error via `role="alert"`.
- **Recovery:** Jika IDMS down (E7), Security tetap menerima nomor antrian lokal dengan badge kuning *"Antrian Lokal - Menunggu Sinkron IDMS"* tanpa kehilangan data; jika SignalR terputus, Monitor TV otomatis polling tiap 5 detik dan reconnect otomatis.
