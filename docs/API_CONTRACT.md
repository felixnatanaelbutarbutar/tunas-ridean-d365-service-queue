# API Contract — Tunas Ridean Workshop Service Queue

## Interface inventory

| Endpoint ID | Method & Path (Local Host) | Dataverse Equivalent | Tujuan | Auth / Trust Zone |
| --- | --- | --- | --- | --- |
| **EP-001** | `POST /api/d365/tr_CheckInVehicle` | Custom API `tr_CheckInVehicle` | Check-In kendaraan Security + IDMS inquiry + nomor `B-xxx`/`N-xxx` | Security / Internal |
| **EP-002** | `POST /api/d365/tr_CallNextQueue` | Custom API `tr_CallNextQueue` | Panggil Berikutnya / Panggil nomor tertentu + concurrency lock (E6) + TTS | Service Advisor |
| **EP-003** | `POST /api/d365/tr_GateOutVehicle` | Custom API `tr_GateOutVehicle` | Gate Out via QR Gate Pass (Retail) atau Nopol PKB (Fleet) | Security / Internal |
| **EP-004** | `PATCH /api/queues/{id}/plate` | `Update tr_servicequeue` (PreUpdate Plugin) | Edit nomor polisi sebelum dipanggil + Audit Log (E4) | Security / SA |
| **EP-005** | `POST /api/queues/{id}/actions/{action}` | `Update tr_servicequeue` + Voice/Sync | Aksi SA: `recall`, `absent`, `start`, `finish`, `counter-call`, `mark-paid`, `transfer`, `cancel`, `complete-customer` | Service Advisor / Admin |
| **EP-006** | `GET /api/tv/state` + SignalR `/hubs/queue` | Query `tr_servicequeue` (filtered) + `tr_voiceannouncement` | Tampilan Monitor TV real-time (**tanpa PII IDMS** — NFR-004) | Public Display (Read-Only) |
| **EP-007** | `GET|PUT /api/admin/config`, `/api/admin/advisors`, `GET /api/admin/kpi`, `/api/admin/audit-logs`, `GET /api/queues` | Standard Dataverse Web API (`tr_branch`, `tr_serviceadvisor`, `tr_servicequeue`, `tr_queueauditlog`) | Manajemen Master, Dashboard SA, Audit Log, & Laporan KPI per SA | SA / Admin |
| **EP-008** | `POST /api/admin/jobs/{jobName}` | Power Automate / Azure Functions Trigger | Trigger manual job `noshow` (E5), `daily-reset` (E9), `idms-retry` (E7) | Admin |
| **EP-009** | `GET /api/idms/reservations?plateNumber=` | External IDMS API | Inquiry reservasi berdasarkan nopol | Server-to-Server (IDMS) |
| **EP-010** | `GET /api/idms/vehicles-wo?plateNumber=` | External IDMS API | Inquiry Vehicle Info & Work Order PKB terakhir | Server-to-Server (IDMS) |
| **EP-011** | `GET /api/idms/workorders/gate-status?plateNumber=` | External IDMS API | Cek tipe customer (Fleet/Retail) & status lunas PKB | Server-to-Server (IDMS) |
| **EP-012** | `POST|GET /api/idms/service-queues`, `POST /api/idms/simulate-outage` | External IDMS API | Terima sinkronisasi Service Queue & toggle simulasi outage (E7) | Server-to-Server / Admin Demo |

## Contracts

### EP-001 — Check-In Vehicle (`POST /api/d365/tr_CheckInVehicle`)
- **Request:** `{ "plateNumber": "B 1234 XYZ", "branchCode": "TR-JKT01", "actorName": "Security Pos 1" }`
- **Response `200 OK`:**
  ```json
  {
    "id": "guid",
    "queueNumber": "B-001",
    "queueType": "Booking",
    "queueStatus": "CheckIn",
    "callStatus": "Waiting",
    "plateNumber": "B 1234 XYZ",
    "isNewCustomer": false,
    "isUnverified": false,
    "idmsSyncStatus": "Synced",
    "idmsReservationNo": "RSV-2026-00101",
    "scheduledArrival": "2026-12-20T13:15:00"
  }
  ```
- **Error `409 Conflict` (E3):** `{ "error": "Nomor polisi B 1234 XYZ sudah check-in hari ini dengan nomor antrian B-001.", "code": "DUPLICATE_CHECKIN", "existingQueueNumber": "B-001" }`

### EP-002 — Call Next / Targeted Call (`POST /api/d365/tr_CallNextQueue`)
- **Request:** `{ "serviceAdvisorId": "guid", "serviceQueueId": null }` (jika `serviceQueueId` null -> otomatis pilih Booking dulu lalu Non-Booking; jika diisi -> panggil nomor tersebut selama sesuai aturan `Khusus Booking`).
- **Response `200 OK`:** `{ "queue": { ... }, "announcement": { "sequenceNo": 12, "spokenText": "Nomor antrian B 1, kendaraan B 1234 X Y Z, silakan menuju meja 2", "counterNumber": 2 } }`
- **Error `403 Forbidden`:** SA `Khusus Booking` mencoba memanggil tiket `NonBooking`.
- **Error `409 Conflict` (E6):** Tiket baru saja diambil oleh SA lain.

### EP-003 — Gate Out (`POST /api/d365/tr_GateOutVehicle`)
- **Request (Retail QR):** `{ "qrCode": "TRGP|TR-JKT01|20261220|B-001|B1234XYZ|A1B2C3D4", "actorName": "Security Gate Out" }`
- **Request (Fleet Plate):** `{ "plateNumber": "B 7777 FLT", "actorName": "Security Gate Out" }`
- **Response `200 OK`:** `{ "allowed": true, "queueNumber": "B-001", "customerType": "Fleet", "message": "Customer Fleet diizinkan Gate Out tanpa pelunasan..." }`
- **Error `400 Bad Request`:** Customer Retail belum lunas atau tidak scan QR Gate Pass.

### EP-006 — Monitor TV State (`GET /api/tv/state?branchCode=TR-JKT01`)
- **Privacy Guarantee (`NFR-004` / Catatan #8):** Hanya mengembalikan field publik (`queueNumber`, `queueType`, `queueStatus`, `callStatus`, `counterNumber`, `serviceAdvisorName`, `latestAnnouncements` dengan `sequenceNo` & `spokenText`). **Tidak pernah** mengembalikan `customerName`, `customerPhone`, `vehicleModel`, `vin`, atau `idmsWorkOrderNo`.

## Errors and compatibility

- Semua respons menggunakan JSON UTF-8 `camelCase` dan enum string yang ramah pembacaan (`Booking`, `NonBooking`, `CheckIn`, `OnProgress`, `Finish`, `GateOut`, `NoShow`, `Cancelled`).
- **Kompatibilitas Dataverse:** Nama Custom API (`tr_CheckInVehicle`, `tr_CallNextQueue`, `tr_GateOutVehicle`) dan parameter input/output selaras dengan definisi Custom API di `d365-solution/src/Other/Customizations.xml` dan `src/TunasRidean.ServiceQueue.Plugins/CustomApis/`.

## Not applicable or unresolved

- **Unresolved:** Spesifikasi skema JSON resmi API IDMS produksi Tunas Ridean (saat ini menggunakan kontrak mock yang terdokumentasi di `IdmsContracts.cs` per Catatan #9).
- **Not applicable:** Webhook inbound dari IDMS ke sistem antrian — seluruh integrasi sesuai Bagian 6 berarah `Antrian -> IDMS`.
