# Data Model — Tunas Ridean Workshop Service Queue (Dataverse Prefix: `tr_`)

## Data inventory

Semua entitas dimodelkan untuk Microsoft Dataverse (prefix publisher `tr_`) dan direplikasi identik pada SQLite Local Host (`ServiceQueueDbContext` — **Observed** di `src/TunasRidean.ServiceQueue.Domain/Entities/QueueEntities.cs` dan `src/TunasRidean.ServiceQueue.Host/Data/ServiceQueueDbContext.cs`).

| Model ID | Dataverse Logical Name | .NET Entity Class | Peran Bisnis | Sensitivitas Data |
| --- | --- | --- | --- | --- |
| **MODEL-001** | `tr_branch` | `BranchConfig` | Master cabang, jam tutup (`17:00`), toleransi booking (`0..7`), jumlah monitor (`2`), setting TTS | Internal Config |
| **MODEL-002** | `tr_serviceadvisor` | `ServiceAdvisor` | Master SA, kode SA, nomor meja/counter, flag `Khusus Booking`, status aktif | Internal Operational |
| **MODEL-003** | `tr_queuecounter` | `QueueCounter` | Counter harian terpisah Booking (`B`) & Non-Booking (`N`) per cabang & tanggal | Internal Operational |
| **MODEL-004** | `tr_servicequeue` | `ServiceQueueRecord` | Transaksi utama antrian, status, data kendaraan/customer IDMS (backend-only), QR gate pass, KPI timestamps | **Contains PII (Backend-Only)** |
| **MODEL-005** | `tr_queueauditlog` | `QueueAuditLog` | Jejak audit immutable untuk check-in, edit nopol (E4), call, transfer SA (E8), gate out, cancel, sync | Internal Audit |
| **MODEL-006** | `tr_voiceannouncement` | `VoiceAnnouncement` | Antrian pengumuman suara FIFO untuk sinkronisasi Monitor TV (E10) | Public Display (Non-PII customer) |

## Entities and relationships

```mermaid
erDiagram
    tr_branch ||--o{ tr_serviceadvisor : "1..N SAs"
    tr_branch ||--o{ tr_queuecounter : "1..N daily counters"
    tr_branch ||--o{ tr_servicequeue : "1..N queues"
    tr_serviceadvisor ||--o{ tr_servicequeue : "0..N assigned"
    tr_servicequeue ||--o{ tr_queueauditlog : "1..N audit entries"
    tr_servicequeue ||--o{ tr_voiceannouncement : "0..N announcements"
```

### Detail Atribut Kunci (Observed pada `QueueEntities.cs` & `DataverseSchema.cs`)
- **`MODEL-001` (`tr_branch`)**: `tr_branchid` (PK), `tr_branchcode` (Unique), `tr_name`, `tr_closingtime` (`HH:mm`, default `17:00`), `tr_bookingtolerancedays` (`0..7`, default `3`), `tr_monitorcount` (default `2`), `tr_voicelang` (`id-ID`), `tr_voicerate`, `tr_calltemplate`, `tr_paymentcalltemplate`, `tr_isactive`.
- **`MODEL-002` (`tr_serviceadvisor`)**: `tr_serviceadvisorid` (PK), `tr_branchid` (FK), `tr_systemuserid` (D365 User Lookup), `tr_sacode` (Unique per branch), `tr_name`, `tr_counternumber`, `tr_isbookingonly` (`Khusus Booking`), `tr_isactive`.
- **`MODEL-003` (`tr_queuecounter`)**: `tr_queuecounterid` (PK), Unique `(tr_branchid, tr_queuedate, tr_queuetype)`, `tr_lastsequence`, `RowVersion` (concurrency token).
- **`MODEL-004` (`tr_servicequeue`)**:
  - Identitas & Status: `tr_servicequeueid` (PK), `tr_branchid` (FK), `tr_serviceadvisorid` (FK nullable), `tr_queuedate`, `tr_sequencenumber`, `tr_queuenumber` (`B-001`/`N-001`, Unique per branch & date), `tr_queuetype` (`Booking`/`NonBooking`), `tr_queuestatus` (`CheckIn`/`OnProgress`/`Finish`/`GateOut`/`NoShow`/`Cancelled`), `tr_callstatus` (`Waiting`/`Calling`/`Absent`/`Serving`/`PaymentCall`/`ReadyForGateOut`/`Completed`).
  - Kendaraan & Edge Cases: `tr_platenumber`, `tr_normalizedplate`, `tr_isnewcustomer` (E1), `tr_isunverified` (E7).
  - Backend-Only IDMS Data (tidak pernah dikirim ke Monitor TV — `NFR-004`): `tr_customertype` (`Retail`/`Fleet`), `tr_customername`, `tr_customerphone`, `tr_vehiclemodel`, `tr_vehiclecolor`, `tr_vin`, `tr_idmsreservationno`, `tr_scheduledarrival`, `tr_idmsworkorderno`, `tr_lastpkbdate`.
  - Sync & Gate Out: `tr_idmsservicequeueid`, `tr_idmssyncstatus` (`Synced`/`PendingSync`/`Failed`), `tr_idmssyncerror`, `tr_ispaid`, `tr_gatepassqrcode`.
  - KPI & Concurrency: `tr_checkintime`, `tr_calledtime`, `tr_servicestarttime`, `tr_serviceendtime`, `tr_paymentcalltime`, `tr_gateouttime`, `tr_recallcount`, `tr_waittimeminutes`, `tr_servicedurationminutes`, `RowVersion` (E6).
- **`MODEL-005` (`tr_queueauditlog`)**: `tr_queueauditlogid` (PK), `tr_servicequeueid` (FK), `tr_queuenumber`, `tr_action`, `tr_oldvalue`, `tr_newvalue`, `tr_actorname`, `tr_notes`, `tr_timestamp`.
- **`MODEL-006` (`tr_voiceannouncement`)**: `tr_voiceannouncementid` (PK), `SequenceNo` (monotonic), `tr_branchid` (FK), `tr_servicequeueid` (FK), `tr_queuenumber`, `tr_platenumber`, `tr_counternumber`, `tr_announcementtype` (`ServiceAdvisorCall`/`PaymentCounterCall`), `tr_spokentext`, `CreatedOn`.

## Lifecycle and retention

- **Siklus Antrian (`MODEL-004`):** `CheckIn` -> `OnProgress` -> `Finish` -> `GateOut`. Cabang transisi: `CheckIn (Absent)` -> `NoShow` otomatis pada `tr_closingtime` (`17:00` WIB — E5); `CheckIn (Waiting)` -> `Cancelled` manual atau otomatis saat reset `00:00` WIB (E9).
- **Reset Harian (`MODEL-003`):** Baris counter dibuat per `(BranchId, QueueDate, QueueType)`, sehingga otomatis mulai dari `1` (`B-001`, `N-001`) setiap pergantian hari 00:00 WIB tanpa menghapus riwayat tanggal sebelumnya.
- **Retensi Data (Proposed):** Transaksi `tr_servicequeue` & `tr_queueauditlog` disimpan untuk kebutuhan laporan KPI & audit bengkel; `tr_voiceannouncement` dapat dibersihkan periodik (> 7 hari). Kebijakan retensi hukum/korporat final berstatus **Unresolved** (menunggu kebijakan compliance Tunas Ridean).

## Not applicable or unresolved

- **Not applicable:** Penyimpanan data kartu kredit/pembayaran mentah — sistem hanya menyimpan flag `tr_ispaid` dan token `tr_gatepassqrcode`, karena settlement keuangan dilakukan di kasir/IDMS.
- **Unresolved:** Pemetaan lookup langsung ke tabel asli Technosoft DMS (`xts_reservationtransaction`, `xts_vehicleinformation`, `xts_workorder`) jika solusi di-deploy di environment Dataverse yang sama dengan IDMS produksi.
