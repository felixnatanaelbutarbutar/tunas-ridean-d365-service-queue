# Validation Rules - Tunas Ridean Workshop Service Queue

## Input inventory

| Permukaan Input | Field Utama | Konsumen Endpoint / Plugin |
| --- | --- | --- |
| Security Check-In (`UI-002`) | `PlateNumber`, `BranchCode`, `ActorName` | `EP-001` (`tr_CheckInVehicle`) |
| Security/SA Edit Nopol (`UI-002`, `UI-003`) | `ServiceQueueId`, `NewPlateNumber`, `ActorName` | `EP-004`, `ServiceQueuePreUpdatePlugin` |
| SA Call Next / Targeted Call (`UI-003`) | `ServiceAdvisorId`, `ServiceQueueId` (opsional) | `EP-002` (`tr_CallNextQueue`) |
| SA Complete New Customer (`UI-003`) | `CustomerName`, `CustomerPhone`, `VehicleModel`, `VehicleColor`, `CustomerType` | `EP-005` (`complete-customer`) |
| SA Transfer (`UI-003`) | `TargetServiceAdvisorId`, `ActorName`, `Reason` | `EP-005` (`transfer`), `ServiceQueuePreUpdatePlugin` |
| Security Gate Out (`UI-002`) | `QrCode` (Retail) atau `PlateNumber` (Fleet) | `EP-003` (`tr_GateOutVehicle`) |
| Admin Branch & SA Config (`UI-005`) | `ClosingTime`, `BookingToleranceDays`, `VoiceRate`, `SaCode`, `CounterNumber`, `IsBookingOnly` | `EP-007` |

## Validation rules

1. **Normalisasi & Format Nomor Polisi (Observed di `QueueBusinessRules.cs`):**
   - Wajib tidak kosong; dibersihkan menjadi uppercase alfanumerik (`NormalizedPlateKey`: `"b 1234 xyz"` -> `"B1234XYZ"`) dan diformat tampilan standar Indonesia (`"B 1234 XYZ"`). Panjang valid 3–12 karakter alfanumerik.
2. **Duplikasi Check-In Harian - E3 (Observed di `ServiceQueueCheckInPlugin.cs`):**
   - Tidak boleh ada antrian aktif (`QueueStatus` bukan `Cancelled`, `NoShow`, `GateOut`) dengan `(BranchId, QueueDate, NormalizedPlateNumber)` yang sama pada hari yang sama.
   - Jika duplikat -> tolak (HTTP `409 Conflict` / `InvalidPluginExecutionException`) dan sertakan nomor antrian eksisting.
3. **Toleransi Booking - E2 & Booking Ganda - E11 (Observed di `QueueBusinessRules.SelectEligibleBooking`):**
   - `BookingToleranceDays` harus berada di rentang `0..7` (inklusif).
   - Nilai `0` = semua reservasi non-cancelled valid sebagai Booking; nilai `1..7` = valid jika `|ScheduledArrivalDate.Date - Today| <= N`.
   - Jika lebih dari satu reservasi valid -> pilih selisih waktu terkecil `|ScheduledArrivalDateAndTime - Now|`.
4. **Edit Nomor Polisi Pra-Panggil - E4 (Observed di `ServiceQueuePreUpdatePlugin.cs`):**
   - Hanya diizinkan bila `QueueStatus == CheckIn` DAN `CallStatus == Waiting`.
   - Ditolak (HTTP `400` / `InvalidPluginExecutionException`) jika antrian sudah dipanggil SA.
   - Perubahan wajib dicatat ke `tr_queueauditlog` (`OldPlate -> NewPlate`).
5. **Aturan SA `Khusus Booking` & Prioritas - Catatan #1 & E6 (Observed di `QueueBusinessRules.CanServiceAdvisorCall`):**
   - SA tidak aktif tidak boleh memanggil.
   - SA dengan `IsBookingOnly == true` **ditolak** jika mencoba memanggil tiket `NonBooking`.
   - `CallNext` selalu mengurutkan `Booking` sebelum `NonBooking`, lalu FIFO `CheckInTime`.
   - Optimistic concurrency (`RowVersion`) mencegah double-claim (HTTP `409 Conflict` bila bentrok).
6. **Validasi Gate Out - Catatan #6 (Observed di `QueueBusinessRules.ValidateGateOut`):**
   - Status `GateOut`, `Cancelled`, atau `NoShow` tidak dapat melakukan Gate Out lagi.
   - `CustomerType == Fleet`: diizinkan keluar via nomor polisi walau `IsPaid == false`.
   - `CustomerType == Retail`: **wajib** `IsPaid == true` DAN `usedQrGatePass == true`; jika belum lunas atau tanpa QR -> ditolak dengan pesan spesifik.
7. **Konfigurasi Cabang & SA (`UI-005`):**
   - `ClosingTime` harus format valid 24-jam `HH:mm` (default `17:00`).
   - `BookingToleranceDays` integer `0..7`.
   - `VoiceRate` dalam rentang `0.5..1.5`.
   - `CounterNumber` integer positif (`>= 1`).

## Errors and accessibility

- **Struktur Error API (Proposed & Observed):** Semua error validasi mengembalikan JSON terstruktur `{ "error": "<pesan Bahasa Indonesia jelas>", "code": "<ERROR_CODE>", "existingQueueNumber": "..." }` dengan status HTTP semantik (`400 Bad Request`, `403 Forbidden`, `404 Not Found`, `409 Conflict`, `503 Service Unavailable`).
- **Aksesibilitas UI (Proposed):** Pesan error ditampilkan inline dekat field atau banner `role="alert"` (`aria-live="assertive"`), tanpa mengandalkan warna merah semata (dilengkapi ikon & teks penjelasan tindakan korektif).

## Not applicable or unresolved

- **Not applicable:** Validasi format nomor rangka (VIN) 17-karakter ketat saat check-in Security - Security hanya menginput nomor polisi; VIN berasal dari IDMS atau opsional dilengkapi SA.
- **Unresolved:** Apakah nomor polisi sementara/pelat putih dealer memiliki aturan regex khusus di cabang Tunas Ridean; saat ini normalisasi mendukung string alfanumerik bebas jika tidak cocok pola standar 1–2 huruf + angka + huruf.
