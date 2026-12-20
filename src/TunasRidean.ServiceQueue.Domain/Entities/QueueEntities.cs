using System;

namespace TunasRidean.ServiceQueue.Domain.Entities
{
    /// <summary>
    /// Dataverse Entity: tr_branch (Master Cabang & Konfigurasi Antrian/Suara)
    /// </summary>
    public class BranchConfig
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string BranchCode { get; set; } = "TR-JKT01";
        public string Name { get; set; } = "Tunas Toyota Kebayoran Lama";
        /// <summary>
        /// Closing time in 24h HH:mm format (default 17:00). Absent tickets auto-close as NoShow after this time (E5).
        /// </summary>
        public string ClosingTime { get; set; } = "17:00";
        /// <summary>
        /// Booking date tolerance in days: 0 = unlimited (any reservation date counts as Booking); 1..7 = +/- N days (E2).
        /// </summary>
        public int BookingToleranceDays { get; set; } = 3;
        public int MonitorCount { get; set; } = 2;
        public string VoiceLanguage { get; set; } = "id-ID";
        public double VoiceRate { get; set; } = 0.95;
        public double VoicePitch { get; set; } = 1.0;
        public string CallVoiceTemplate { get; set; } = "Nomor antrian {QueueSpoken}, kendaraan {PlateSpoken}, silakan menuju meja {CounterNumber}";
        public string PaymentVoiceTemplate { get; set; } = "Nomor antrian {QueueSpoken}, kendaraan {PlateSpoken}, pekerjaan selesai, silakan menuju kasir meja {CounterNumber} untuk proses pembayaran";
        public bool IsActive { get; set; } = true;
    }

    /// <summary>
    /// Dataverse Entity: tr_serviceadvisor (Master Service Advisor & Meja Counter)
    /// </summary>
    public class ServiceAdvisor
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid BranchId { get; set; }
        public string SaCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int CounterNumber { get; set; }
        /// <summary>
        /// If true ("Khusus Booking"), this SA is restricted to calling Booking queues only.
        /// </summary>
        public bool IsBookingOnly { get; set; }
        public bool IsActive { get; set; } = true;
    }

    /// <summary>
    /// Dataverse Entity: tr_queuecounter (Daily Separate Sequence Counter for Booking & Non-Booking)
    /// </summary>
    public class QueueCounter
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid BranchId { get; set; }
        public DateTime QueueDate { get; set; }
        public Enums.QueueType QueueType { get; set; }
        public int LastSequence { get; set; }
        public string RowVersion { get; set; } = Guid.NewGuid().ToString("N");
    }

    /// <summary>
    /// Dataverse Entity: tr_servicequeue (Main Service Queue Transaction)
    /// </summary>
    public class ServiceQueueRecord
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid BranchId { get; set; }
        public Guid? ServiceAdvisorId { get; set; }
        public string ServiceAdvisorName { get; set; }
        public int? CounterNumber { get; set; }

        public DateTime QueueDate { get; set; }
        public int SequenceNumber { get; set; }
        /// <summary>
        /// Formatted queue number: B-001 (Booking) or N-001 (Non-Booking).
        /// </summary>
        public string QueueNumber { get; set; } = string.Empty;
        public Enums.QueueType QueueType { get; set; }
        public Enums.QueueStatus QueueStatus { get; set; } = Enums.QueueStatus.CheckIn;
        public Enums.CallStatus CallStatus { get; set; } = Enums.CallStatus.Waiting;

        public string PlateNumber { get; set; } = string.Empty;
        public string NormalizedPlateNumber { get; set; } = string.Empty;

        // Edge case flags
        public bool IsNewCustomer { get; set; }
        public bool IsUnverified { get; set; }

        // IDMS Backend-Only Vehicle / WO / Customer Information (NEVER displayed on TV Monitor per Note #8)
        public Enums.CustomerType CustomerType { get; set; } = Enums.CustomerType.Retail;
        public string CustomerName { get; set; }
        public string CustomerPhone { get; set; }
        public string VehicleModel { get; set; }
        public string VehicleColor { get; set; }
        public string Vin { get; set; }
        public string IdmsReservationNo { get; set; }
        public DateTime? ScheduledArrival { get; set; }
        public string IdmsWorkOrderNo { get; set; }
        public DateTime? LastPkbDate { get; set; }

        // IDMS Service Queue Sync Tracking (E7)
        public string IdmsServiceQueueId { get; set; }
        public Enums.IdmsSyncStatus IdmsSyncStatus { get; set; } = Enums.IdmsSyncStatus.PendingSync;
        public string IdmsSyncError { get; set; }
        public int IdmsSyncRetryCount { get; set; }

        // Payment & Gate Out (Retail QR Gate Pass vs Fleet)
        public bool IsPaid { get; set; }
        public string GatePassQrCode { get; set; }

        // Timestamps & KPI metrics
        public DateTime CheckInTime { get; set; }
        public DateTime? CalledTime { get; set; }
        public DateTime? ServiceStartTime { get; set; }
        public DateTime? ServiceEndTime { get; set; }
        public DateTime? PaymentCallTime { get; set; }
        public DateTime? GateOutTime { get; set; }
        public int RecallCount { get; set; }

        public double? WaitTimeMinutes { get; set; }
        public double? ServiceDurationMinutes { get; set; }

        public string Notes { get; set; }
        /// <summary>
        /// Optimistic concurrency token (E6).
        /// </summary>
        public string RowVersion { get; set; } = Guid.NewGuid().ToString("N");
    }

    /// <summary>
    /// Dataverse Entity: tr_queueauditlog (Audit Trail for Plate Edit E4, Transfers E8, Status Changes, Syncs)
    /// </summary>
    public class QueueAuditLog
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid ServiceQueueId { get; set; }
        public string QueueNumber { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string OldValue { get; set; }
        public string NewValue { get; set; }
        public string ActorName { get; set; } = "System";
        public string Notes { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// Dataverse Entity: tr_voiceannouncement (FIFO Voice Call Queue for TV Monitors - E10)
    /// </summary>
    public class VoiceAnnouncement
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public long SequenceNo { get; set; }
        public Guid BranchId { get; set; }
        public Guid ServiceQueueId { get; set; }
        public string QueueNumber { get; set; } = string.Empty;
        public string PlateNumber { get; set; } = string.Empty;
        public int CounterNumber { get; set; }
        public string ServiceAdvisorName { get; set; } = string.Empty;
        public Enums.AnnouncementType AnnouncementType { get; set; }
        public string SpokenText { get; set; } = string.Empty;
        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
    }
}
