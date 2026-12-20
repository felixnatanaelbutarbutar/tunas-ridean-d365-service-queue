# UI Specification — Tunas Ridean Workshop Service Queue

Evaluasi visual dan temuan task-based berada pada companion artifact: [UI_REVIEW_SCORECARD.md](../planning/architect-docs-engine/UI_REVIEW_SCORECARD.md).

## Current interface evidence

- **Observed:** Saat ini belum ada layar UI yang di-render sebelum implementasi `src/TunasRidean.ServiceQueue.WebResources/`. Seluruh item review visual/responsif pada [UI_REVIEW_SCORECARD.md](../planning/architect-docs-engine/UI_REVIEW_SCORECARD.md) akan bertanda `Not checked` sampai UI dibangun dan diverifikasi langsung.
- **User-specified:** Lingkup layar mencakup Mobile Security (Check-In + daftar hari ini + Gate Out QR/Nopol), Monitor TV (2 layar identik: panel Booking & Non-Booking + panggilan besar + TTS suara), Backend SA (login, dashboard antrian, tombol aksi lengkap, detail kendaraan IDMS), dan Admin (master cabang/SA/suara, laporan KPI per SA).

## Design intent and constraints

- **Konteks Brand & Operasional (Proposed):** Bengkel resmi otomotif **Tunas Ridean** membutuhkan antarmuka berkecepatan baca tinggi di lingkungan bengkel yang terang (ruang tunggu & meja SA) maupun penggunaan satu tangan di HP Security.
- **Constraint Privasi Monitor TV (`NFR-004` / Catatan #8):** Monitor TV (`UI-004`) **dilarang** menampilkan nama customer, nomor telepon, model kendaraan, VIN, atau nomor PKB dari IDMS; hanya nomor antrian (`B-001` / `N-001`), tipe, status panggilan, dan nomor meja SA.
- **Constraint Form Placement:** Form utama (Check-In nopol, Gate Out QR/nopol, lengkapi data customer baru, konfigurasi cabang/SA) ditempatkan **page-level atau inline** agar operator tidak kehilangan konteks antrian aktif.

## Design tokens

| Token | Nilai | Peran Produk |
| --- | --- | --- |
| `--tr-primary` | `#0F3D75` (Tunas Deep Navy) | Header, navigasi utama, aksi primer SA & Admin |
| `--tr-accent` | `#D92B2B` (Tunas Automotive Red) | Highlight nomor sedang dipanggil, badge Booking prioritas, peringatan Gate Out ditolak |
| `--tr-booking` | `#0E7490` (Teal) | Identitas visual antrian **Booking (`B-xxx`)** agar instan dibedakan dari Non-Booking |
| `--tr-nonbooking` | `#475569` (Slate) | Identitas visual antrian **Non-Booking (`N-xxx`)** |
| `--tr-success` | `#15803D` (Green) | Status lunas, Gate Out diizinkan, IDMS Synced |
| `--tr-warning` | `#B45309` (Amber) | Status Customer Baru (E1), Belum Terverifikasi (E7), Tidak Hadir (E5) |
| `--tr-bg` / `--tr-surface` | `#F4F6F9` / `#FFFFFF` | Kontras tinggi untuk ruang tunggu/meja SA; Monitor TV memakai tema dark slate `#0B1324` agar nyaman dibaca jarak jauh (3–8 meter) |
| Typography | `Segoe UI, system-ui, sans-serif` + monospace untuk nomor antrian & nopol | Selaras dengan Fluent UI Microsoft Dynamics 365 |
| Spacing Scale | `4px, 8px, 12px, 16px, 24px, 32px` | Kerapatan operasional tanpa kartu dekoratif berlebihan |

## Layout, components and iconography

| UI ID | File Web Resource | Pengguna | Layout Utama |
| --- | --- | --- | --- |
| **UI-001** | `index.html` | Reviewer / Demo Launcher | Portal pemilihan peran (Security, SA, Monitor TV #1/#2, Admin, Swagger API) dengan status sistem live |
| **UI-002** | `security-mobile.html` | Security (HP / Mobile) | Single-column mobile-first (`max-width: 540px`): Tab `Check In`, `Daftar Hari Ini` (termasuk inline edit nopol E4), dan `Gate Out` (Kamera QR Scanner + input nopol Fleet) |
| **UI-003** | `sa-console.html` | Service Advisor (Desktop D365) | 2-kolom split: Kiri = Kontrol SA Login, tombol `Panggil Berikutnya` (besar), daftar antrian Booking (atas) & Non-Booking (bawah); Kanan = Panel Detail Kendaraan IDMS, aksi siklus status, inline edit customer baru (E1), Transfer SA (E8), & QR Gate Pass preview |
| **UI-004** | `tv-monitor.html` | Customer (2 Monitor TV) | Full-viewport 16:9 high-contrast display: Banner atas (Cabang + Jam WIB + Audio TTS toggle), Hero Call Card besar (Nomor Antrian + Meja SA + Banner Counter Call Pembayaran), 2 kolom bawah: Panel Booking & Panel Non-Booking + indikator antrian suara FIFO (E10) |
| **UI-005** | `admin-dashboard.html` | Admin / Kepala Bengkel | Tab terstruktur: `Laporan KPI per SA` (ringkasan + grafik batang wait/service time + export CSV), `Master SA & Counter`, `Konfigurasi Cabang & Suara TTS`, `Audit Log`, dan `IDMS Sync & Scheduled Jobs` (termasuk toggle outage E7 & trigger E5/E9) |

**Iconography:** Memakai SVG inline fungsional (status check, warning, speaker, QR, car, user) dengan `aria-hidden="true"` berpasangan dengan label teks eksplisit.

## Component and state rules

- **Empty State:** Menampilkan pesan kontekstual (mis. *"Belum ada antrian menunggu hari ini"*) tanpa metrik palsu.
- **Loading & Disabled State:** Tombol `Check-In`, `Panggil Berikutnya`, dan `Gate Out` langsung dinonaktifkan saat request berlangsung untuk mencegah double-submit.
- **Error & Success State:** Banner inline ber-atribut `role="alert"` / `aria-live="polite"`, menampilkan nomor antrian eksisting saat duplikat E3 dan alasan kebijakan saat Gate Out Retail ditolak.
- **Audio Browser Policy (`UI-004`):** Menyediakan tombol jelas `"Aktifkan Suara Monitor TV"` sekali klik di header Monitor TV untuk memenuhi kebijakan autoplay Web Speech API browser modern, disertai status indikator audio aktif/antrian suara.

## Visual review checklist

- Kontras teks >= 4.5:1 pada semua kontrol & kartu Monitor TV — **Not checked** (akan dicek setelah render).
- Keterbacaan Monitor TV pada 1280x720 & 1920x1080 tanpa scroll — **Not checked**.
- Operasional Mobile Security satu tangan pada 375x812 — **Not checked**.
- Isolasi privasi (nol PII IDMS di DOM `tv-monitor.html`) — **Not checked**.

## Not applicable or unresolved

- **Not applicable:** Animasi dekoratif berat atau tema kustom per customer — layar bengkel mengutamakan keterbacaan instan dan dukungan `prefers-reduced-motion`.
- **Unresolved:** Logo resmi vector SVG Tunas Ridean berlisensi — menggunakan wordmark tipografis teks resmi *"TUNAS RIDEAN — Workshop Service Queue"* agar bebas masalah hak cipta aset.
