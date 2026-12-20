# Seed Data & Synthetic Fixtures - Tunas Ridean Workshop Service Queue

## Fixture inventory

Seluruh data seed bersifat **100% sintetis** (bukan data pelanggan nyata Tunas Ridean) dan dirancang khusus untuk menguji alur utama serta seluruh edge cases E1–E11:

1. **Master Cabang (`MODEL-001` - `tr_branch`):**
   - `TR-JKT01` - *Tunas Toyota Kebayoran Lama*, `ClosingTime = 17:00`, `BookingToleranceDays = 3`, `MonitorCount = 2`, `VoiceLanguage = id-ID`, `VoiceRate = 0.95`.
2. **Master Service Advisor (`MODEL-002` - `tr_serviceadvisor`):**
   - `SA-01` - *Rizky Pratama* - Meja 1 (**Khusus Booking = true**)
   - `SA-02` - *Dina Maharani* - Meja 2 (Booking & Non-Booking)
   - `SA-03` - *Fajar Nugroho* - Meja 3 (Booking & Non-Booking)
   - `SA-04` - *Surya Wijaya* - Meja 4 (Booking & Non-Booking)
3. **Mock IDMS Reservations (`MockIdmsStore.cs` - Observed):**
   - `B 1234 XYZ` - Budi Santoso (Toyota Avanza 1.5 G CVT, Retail) - Booking Hari Ini (alur utama).
   - `B 8888 TRN` - Siti Rahmawati (Toyota Innova Zenix Hybrid, Retail) - **2 Booking Hari Ini** (`08:00` dan `Now + 10m`) untuk menguji **E11** (pilih jam terdekat).
   - `B 5678 E2T` - Andi Wijaya (Toyota Fortuner 2.8 GR Sport, Retail) - Booking `+2 hari` untuk menguji **E2** (valid jika toleransi >= 2 atau 0; Non-Booking jika toleransi = 1).
   - `B 9012 FAR` - Dewi Lestari (Toyota Yaris Cross S HV, Retail) - Booking `+14 hari` untuk menguji **E2** (`BookingToleranceDays = 0` tanpa batas).
   - `B 7777 FLT` - PT Tunas Rent Fleet Corp (Toyota Calya Fleet, **Fleet**) - Booking Hari Ini untuk menguji **Gate Out Fleet tanpa lunas**.
   - `B 4321 TUN` - Rina Kusuma (Toyota Raize GR Sport, Retail) - Booking Hari Ini tambahan.
4. **Mock IDMS Vehicle Information & Last PKB WO (`MockIdmsStore.cs` - Observed):**
   - `B 2468 NBK` - Hendra Gunawan (Toyota Rush, Retail, `PKB-2026-08812`) - Non-Booking dikenal IDMS.
   - `B 3344 FLX` - PT Nusantara Logistics Fleet (Toyota Hilux Fleet, **Fleet**, `PKB-2026-09102`) - Non-Booking Fleet untuk Gate Out tanpa QR/lunas.
   - `B 6543 WOK` - Agus Pratama (Daihatsu Terios, Retail, `PKB-2026-07944`) - Non-Booking dikenal IDMS.
5. **Skenario Customer Baru (E1):**
   - Nopol apa pun yang tidak terdaftar di atas (mis. `D 9999 NEW`) otomatis memicu Non-Booking + `IsNewCustomer = true`.

## Safety and repeatability

- **Idempotency (Proposed):** Seed database pada `TunasRidean.ServiceQueue.Host` bersifat idempoten (hanya membuat cabang & SA default jika tabel kosong), sehingga restart aplikasi tidak menduplikasi master data.
- **No Real PII (Observed):** Semua nama, nomor telepon (`0812-8801-...`), nomor polisi, dan VIN adalah data fiktif sintetis.

## Not applicable or unresolved

- **Not applicable:** Migrasi data historis dari sistem antrian lama - tidak disebut dalam brief.
- **Unresolved:** Daftar lengkap cabang dan SA produksi Tunas Ridean (saat ini dimodelkan 1 cabang + 4 SA sesuai Catatan #12).
