# Security Architecture & Threat Model - Tunas Ridean Workshop Service Queue

Rincian verifikasi keamanan, skenario uji negatif, dan residual risk dikelola pada companion artifact: [SECURITY_VERIFICATION_MATRIX.md](../planning/architect-docs-engine/SECURITY_VERIFICATION_MATRIX.md).

## Scope and evidence

- **Observed:** Kode `TunasRidean.ServiceQueue.Domain` dan `TunasRidean.ServiceQueue.Plugins` telah diinspeksi; kontrol runtime pada `TunasRidean.ServiceQueue.Host` dan Web Resources akan diverifikasi melalui automated test suite (`xUnit`) dan negative API checks pada environment lokal terisolasi.
- **Batasan klaim:** Dokumen ini dan matriks verifikasi **bukan** penetration test dan tidak menyatakan kepatuhan sertifikasi produksi.

## Assets, actors and trust boundaries

- **Aset Kritis:**
  1. Integritas nomor antrian, urutan prioritas Booking, dan penugasan SA (`tr_servicequeue`, `tr_queuecounter`).
  2. Data PII pelanggan & kendaraan dari IDMS (`CustomerName`, `CustomerPhone`, `Vin`, `IdmsWorkOrderNo`) yang hanya boleh tampil di backend SA/Admin (`NFR-004`).
  3. Integritas kontrol Gate Out (mencegah kendaraan Retail keluar tanpa pelunasan & QR Gate Pass valid).
  4. Integritas jejak audit (`tr_queueauditlog`) untuk koreksi nopol (E4) dan transfer SA (E8).
- **Trust Boundaries:**
  - *TB-1 (Public Waiting Area -> System):* Monitor TV (`UI-004`) berada di area publik ruang tunggu -> wajib read-only dan bebas PII IDMS.
  - *TB-2 (Security Mobile -> Backend/Dataverse):* Perangkat HP Security melakukan Check-In, koreksi nopol pra-panggil, dan Gate Out -> wajib validasi server-side untuk setiap aturan bisnis (E3, E4, Retail/Fleet Gate Out).
  - *TB-3 (SA Console -> Backend/Dataverse):* SA hanya boleh mengambil antrian sesuai hak (`Khusus Booking`) dengan atomic lock (E6).
  - *TB-4 (D365 Backend <-> IDMS API):* Server-to-server integration melalui HTTPS & timeout terukur (E7).

## Threat model

| Threat ID | Aset & Permukaan | Skenario Ancaman | Referensi OWASP ASVS |
| --- | --- | --- | --- |
| **THREAT-001** | `EP-002` (`tr_CallNextQueue`) | SA bertanda `Khusus Booking` (atau akun SA non-aktif) memanipulasi request API untuk memanggil tiket `Non-Booking` secara langsung via `ServiceQueueId`. | ASVS 4.0.3 V4.1 (Access Control) |
| **THREAT-002** | `EP-006` (`GET /api/tv/state`) & `UI-004` | Kebocoran PII pelanggan/kendaraan IDMS (nama, telepon, VIN, PKB) pada payload JSON Monitor TV atau DOM publik ruang tunggu. | ASVS 4.0.3 V8.2 / V8.3 (Data Protection) |
| **THREAT-003** | `EP-003` (`tr_GateOutVehicle`) | Bypass Gate Out: kendaraan Customer Retail yang belum lunas mencoba keluar via input nopol (seperti Fleet) atau memakai QR palsu / QR yang sudah dipakai ulang. | ASVS 4.0.3 V11.1 (Business Logic) |
| **THREAT-004** | `EP-004` / `ServiceQueuePreUpdatePlugin` | Pengubahan nomor polisi secara ilegal setelah antrian dipanggil/dilayani, atau tanpa meninggalkan jejak audit (E4). | ASVS 4.0.3 V7.1 (Audit Logging) |
| **THREAT-005** | `EP-002` & `EP-001` | Race condition: 2 SA menekan `Panggil Berikutnya` bersamaan menyebabkan 1 tiket ter-assign ganda (E6), atau 2 check-in paralel menghasilkan nomor tiket duplikat. | ASVS 4.0.3 V11.1.4 (Concurrency) |
| **THREAT-006** | `EP-001`, `EP-004`, `UI-002`..`UI-005` | XSS / input malformed melalui input nomor polisi, nama customer baru, atau catatan yang dirender ke HTML atau TTS. | ASVS 4.0.3 V5.1 / V5.3 (Input & Output Encoding) |

## Identity and authorization

- **Dynamics 365 Production (Proposed):** Menggunakan Microsoft Entra ID (Azure AD) + Dataverse Security Roles terpisah (`TR Security Officer`, `TR Service Advisor`, `TR Workshop Admin`, `TR TV Display Reader`) dengan prinsip least privilege.
- **Local Runtime Demo (Proposed):** Menggunakan profil peran terkontrol di backend & validasi server-side penuh (`CanServiceAdvisorCall`, `CanEditPlateNumber`, `ValidateGateOut`) agar tidak pernah bergantung pada penyembunyian tombol di UI.

## Bots, abuse and resource limits

- **Proposed:** Validasi panjang maksimum string pada semua DTO, pembatasan timeout HTTP client IDMS (8 detik di `DataverseIdmsClient.cs` - Observed) agar IDMS yang lambat tidak menahan thread Dataverse Sandbox (> 2 menit limit), serta pembatasan jumlah record yang dikembalikan `GET /api/tv/state` hanya untuk hari berjalan.

## Agentic AI and tool safeguards

- **Not applicable:** Tidak ada runtime AI agent pada sistem ini (lihat [PROMPTS.md](PROMPTS.md)).

## Data, secrets and operations

- **Observed:** Tidak ada password, API key, atau secret produksi yang disimpan di repositori. Key `TunasRidean.ServiceQueue.snk` adalah kunci strong-name assembly signing standar .NET Framework (bukan kredensial layanan).
- **Proposed:** Kredensial API IDMS produksi pada Dynamics 365 disimpan di **Dataverse Secure Configuration** plugin step atau **Azure Key Vault / Environment Variable Secret**, bukan di hardcoded string atau Web Resource JS.

## Verification and incident response

- Seluruh threat `THREAT-001`..`THREAT-006` dipetakan ke uji negatif terotomatisasi pada [SECURITY_VERIFICATION_MATRIX.md](../planning/architect-docs-engine/SECURITY_VERIFICATION_MATRIX.md) dan `TunasRidean.ServiceQueue.Tests`.

## Open risks and response

- **Unresolved:** Autentikasi & TLS mutual/OAuth2 ke server IDMS produksi Tunas Ridean belum tersedia hingga spesifikasi IDMS diterima.
- **Proposed:** Sebelum go-live produksi, aktifkan HTTPS-only, audit log retention Dataverse, dan uji Security Roles menggunakan akun non-admin.
