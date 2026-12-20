# Testing Strategy & Verification Cases - Tunas Ridean Workshop Service Queue

## Evidence and commands

- **Command build & test (Observed - 2026-12-20):**
  ```powershell
  $env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet"
  $env:Path = "$env:USERPROFILE\.dotnet;$env:USERPROFILE\.dotnet\tools;$env:Path"
  dotnet test TunasRidean.ServiceQueue.sln -c Release --verbosity normal
  ```
- **Hasil Teramati (Observed):**
  - `Build succeeded. 0 Warning(s), 0 Error(s)` untuk seluruh 5 proyek (`Domain net8.0;net462`, `Plugins net462`, `MockIdmsApi`, `Host`, `Tests`).
  - `Test Run Successful. Total tests: 13, Passed: 13, Failed: 0`.
  - GitHub Actions CI & Dynamics 365 ALM (`.github/workflows/ci-alm.yml`): **Passing** (build `.NET 8` + `net462`, 13/13 xUnit tests, `pac solution pack`, docs hygiene, & artifact upload).
  - `pac solution pack --packagetype Both` lulus bersih menghasilkan `TunasRideanServiceQueue.zip` (36,026 B) dan `TunasRideanServiceQueue_managed.zip` (36,027 B).
  - Live E2E HTTP/API smoke test pada `http://localhost:5000` lulus penuh (`HTTP 200` semua layar + Swagger, `TV PII Leak Check: HasPII=False`, Gate Out Retail QR `Allowed=True`, KPI `Total=1, GateOut=1`).

## Test cases

| Test ID | Target / Scope | Skenario & Ekspektasi | Requirement & Threat | Status |
| --- | --- | --- | --- | --- |
| **TC-001** | `TC001_CheckIn_BookingToday_CreatesBookingTicket_AndSyncsIdms` | Booking hari ini (`B 1234 XYZ`) menghasilkan tiket `B-001` & data reservasi IDMS terisi serta `Synced` | `REQ-001`, `REQ-003` | **Pass (Observed)** |
| **TC-002** | `TC002_BookingTolerance_E2_And_DuplicateBookingClosestTime_E11` | Toleransi `3` menerima `+2 hari` & menolak `+14 hari`; toleransi `0` menerima `+14 hari`; booking ganda (`B 8888 TRN`) memilih jam terdekat (`RSV-2026-00102B`) | `REQ-001` | **Pass (Observed)** |
| **TC-003** | `TC003_NonBooking_VehicleWorkOrder_And_NewCustomer_E1` | Nopol tanpa booking tapi ada WO (`B 2468 NBK`) mendapat `N-001` + `PKB-2026-08812`; nopol baru (`D 9999 NEW`) mendapat `N-002` + `IsNewCustomer = true` & dilengkapi SA | `REQ-002` | **Pass (Observed)** |
| **TC-004** | `TC004_DuplicateCheckInSameDay_E3_IsRejectedWithExistingNumber` | Check-in kedua hari sama untuk nopol aktif ditolak (`409 Conflict`, `DUPLICATE_CHECKIN`) dengan nomor antrian eksisting | `REQ-004` | **Pass (Observed)** |
| **TC-005** | `TC005_THREAT004_EditPlate_E4_AllowedBeforeCall_BlockedAfterCall` | Edit nopol saat `Waiting` berhasil & menulis `tr_queueauditlog`; edit pasca-panggil ditolak (`400`, `EDIT_PLATE_LOCKED`) | `REQ-004`, `NFR-005`, `THREAT-004` | **Pass (Observed)** |
| **TC-006** | `TC006_THREAT001_BookingPriority_And_KhususBookingSaRestriction` | `CallNext` mengambil `B-001` sebelum `N-001`; SA `IsBookingOnly = true` ditolak (`403`) saat mencoba memanggil `N-001` | `REQ-005`, `THREAT-001` | **Pass (Observed)** |
| **TC-007** | `TC007_THREAT005_ConcurrentCallNext_E6_AssignsExactlyOneAdvisor` | 10 pemanggilan paralel simultan (`Task.WhenAll`) pada 1 tiket menunggu menghasilkan tepat 1 sukses & 9 gagal tanpa double-assign | `REQ-005`, `NFR-002`, `THREAT-005` | **Pass (Observed)** |
| **TC-008** | `TC008_Lifecycle_AbsentNoShow_E5_And_TransferSA_E8` | Alur `CheckIn -> OnProgress -> Finish`, `Absent` aman pada `16:59` lalu auto `NoShow` pada `17:00`, dan Transfer SA menulis audit log | `REQ-006`, `NFR-005` | **Pass (Observed)** |
| **TC-009** | `TC009_THREAT003_GateOut_RetailQrPaid_Vs_FleetPlateAllowed` | Retail belum lunas ditolak; QR palsu ditolak; Retail lunas tanpa QR ditolak; Retail lunas + QR sukses `GateOut` (reuse ditolak); Fleet via nopol tanpa lunas sukses `GateOut` | `REQ-008`, `THREAT-003` | **Pass (Observed)** |
| **TC-010** | `TC010_IdmsOutage_E7_CreatesLocalQueue_AndAutoRetriesOnRecovery` | Saat IDMS outage, check-in sukses lokal (`NonBooking`, `IsUnverified=true`, `PendingSync`); pasca recovery retry job mengubah menjadi `Synced` | `REQ-009`, `NFR-003` | **Pass (Observed)** |
| **TC-011** | `TC011_DailyReset_E9_And_KpiReportPerSa` | Reset 00:00 menutup tiket menunggu hari sebelumnya menjadi `Cancelled`, hari baru mulai `B-001`, dan KPI per SA terhitung akurat | `REQ-003`, `REQ-010` | **Pass (Observed)** |
| **TC-012** | `TC012_THREAT002_THREAT006_TvMonitorNoPii_And_FifoVoiceQueue_E10` | Payload `GetTvMonitorStateAsync` bebas PII IDMS; XSS payload ditolak/dibersihkan; `SequenceNo` TTS monotonik FIFO | `REQ-007`, `NFR-004`, `THREAT-002`, `THREAT-006` | **Pass (Observed)** |
| **TC-013** | `TC013_HealthEndpoint_ReportsHealthyAndDegradedAccurately` | Endpoint `/health` & `X-Correlation-Id` melaporkan `Healthy` normal dan `Degraded` saat simulasi IDMS Outage (E7) | `NFR-003`, `REQ-009` | **Pass (Observed)** |

## Coverage and nonfunctional checks

- **Concurrency (`NFR-002`):** **Pass (Observed)** via `TC-007` (10 concurrent callers -> 1 claim).
- **Privacy (`NFR-004`):** **Pass (Observed)** via `TC-012` & live `/api/tv/state` check (`HasPII=False`).
- **D365 Packaging (`NFR-001`):** **Pass (Observed)** via `net462` strong-name signed build + `pac solution pack` (Unmanaged & Managed ZIP).

## Not run

- **Not run:** Load test ribuan request/detik skala enterprise multi-cabang (di luar skala brief 1 cabang & 2 monitor).
- **Not run:** Import langsung ke tenant Dataverse produksi Tunas Ridean (menunggu akses tenant klien).
- **Not run:** Automated headless visual screenshot test lintas viewport (inspeksi visual direkomendasikan manual pada Chrome lokal).
