using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using TunasRidean.ServiceQueue.Domain.Contracts;
using TunasRidean.ServiceQueue.Domain.Entities;
using TunasRidean.ServiceQueue.Domain.Enums;
using TunasRidean.ServiceQueue.Domain.Services;
using TunasRidean.ServiceQueue.Host.Data;
using TunasRidean.ServiceQueue.Host.Hubs;

namespace TunasRidean.ServiceQueue.Host.Services;

public class ServiceQueueException : Exception
{
    public int StatusCode { get; }
    public string ErrorCode { get; }
    public string ExistingQueueNumber { get; }

    public ServiceQueueException(string message, int statusCode = 400, string errorCode = "VALIDATION_ERROR", string existingQueueNumber = null)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        ExistingQueueNumber = existingQueueNumber;
    }
}

public class TvMonitorQueueItemDto
{
    public Guid Id { get; set; }
    public string QueueNumber { get; set; } = string.Empty;
    public string QueueType { get; set; } = string.Empty;
    public string QueueStatus { get; set; } = string.Empty;
    public string CallStatus { get; set; } = string.Empty;
    public int? CounterNumber { get; set; }
    public string ServiceAdvisorName { get; set; }
    public DateTime CheckInTime { get; set; }
    public DateTime? CalledTime { get; set; }
    public DateTime? PaymentCallTime { get; set; }
}

public class TvMonitorAnnouncementDto
{
    public long SequenceNo { get; set; }
    public string QueueNumber { get; set; } = string.Empty;
    public int CounterNumber { get; set; }
    public string AnnouncementType { get; set; } = string.Empty;
    public string SpokenText { get; set; } = string.Empty;
    public DateTime CreatedOn { get; set; }
}

/// <summary>
/// Strictly PII-free public TV Monitor projection (NFR-004 / Note #8: NO IDMS customer/vehicle data).
/// </summary>
public class TvMonitorStateDto
{
    public string BranchCode { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string ClosingTime { get; set; } = "17:00";
    public string VoiceLanguage { get; set; } = "id-ID";
    public double VoiceRate { get; set; } = 0.95;
    public double VoicePitch { get; set; } = 1.0;
    public DateTime ServerLocalTime { get; set; }
    public TvMonitorQueueItemDto CurrentCalling { get; set; }
    public TvMonitorQueueItemDto CurrentPaymentCall { get; set; }
    public List<TvMonitorQueueItemDto> ActiveCalls { get; set; } = new();
    public List<TvMonitorQueueItemDto> WaitingBooking { get; set; } = new();
    public List<TvMonitorQueueItemDto> WaitingNonBooking { get; set; } = new();
    public List<TvMonitorQueueItemDto> AbsentRecallable { get; set; } = new();
    public List<TvMonitorAnnouncementDto> RecentAnnouncements { get; set; } = new();
}

public class ServiceQueueManager
{
    private static readonly SemaphoreSlim ConcurrencyLock = new(1, 1);

    private readonly ServiceQueueDbContext _db;
    private readonly IIdmsGateway _idms;
    private readonly IHubContext<QueueHub> _hub;
    private readonly ILogger<ServiceQueueManager> _logger;
    private readonly int _tzOffsetHours;

    public ServiceQueueManager(
        ServiceQueueDbContext db,
        IIdmsGateway idms,
        IHubContext<QueueHub> hub,
        IConfiguration config,
        ILogger<ServiceQueueManager> logger)
    {
        _db = db;
        _idms = idms;
        _hub = hub;
        _logger = logger;
        _tzOffsetHours = config.GetValue<int?>("TimeZoneOffsetHours") ?? 7;
    }

    public DateTime LocalNow() => DateTime.UtcNow.AddHours(_tzOffsetHours);

    public async Task<BranchConfig> GetBranchAsync(string branchCode = "TR-JKT01", CancellationToken ct = default)
    {
        var code = string.IsNullOrWhiteSpace(branchCode) ? "TR-JKT01" : branchCode.Trim().ToUpperInvariant();
        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.BranchCode == code, ct);
        if (branch == null)
            throw new ServiceQueueException($"Cabang '{code}' tidak ditemukan.", 404, "BRANCH_NOT_FOUND");
        return branch;
    }

    /// <summary>
    /// EP-001 (tr_CheckInVehicle): Security Check-In with E1, E2, E3, E7, E11 & IDMS Service Queue Sync.
    /// </summary>
    public async Task<ServiceQueueRecord> CheckInAsync(string plateNumber, string branchCode = "TR-JKT01", string actorName = "Security", DateTime? overrideLocalNow = null, CancellationToken ct = default)
    {
        var normalizedPlate = QueueBusinessRules.NormalizePlateKey(plateNumber);
        if (string.IsNullOrEmpty(normalizedPlate) || normalizedPlate.Length < 3 || normalizedPlate.Length > 12)
            throw new ServiceQueueException("Nomor polisi tidak valid (minimal 3 karakter alfanumerik).", 400, "INVALID_PLATE");

        var plateDisplay = QueueBusinessRules.FormatPlateDisplay(plateNumber);
        var localNow = overrideLocalNow ?? LocalNow();
        var today = localNow.Date;
        var branch = await GetBranchAsync(branchCode, ct);

        await ConcurrencyLock.WaitAsync(ct);
        try
        {
            // E3: Reject duplicate check-in for the same plate on the same day
            var existing = await _db.ServiceQueues.FirstOrDefaultAsync(q =>
                q.BranchId == branch.Id &&
                q.QueueDate == today &&
                q.NormalizedPlateNumber == normalizedPlate &&
                q.QueueStatus != QueueStatus.Cancelled &&
                q.QueueStatus != QueueStatus.GateOut &&
                q.QueueStatus != QueueStatus.NoShow, ct);

            if (existing != null)
            {
                throw new ServiceQueueException(
                    $"Nomor polisi {plateDisplay} sudah check-in hari ini dengan nomor antrian {existing.QueueNumber}.",
                    409,
                    "DUPLICATE_CHECKIN",
                    existing.QueueNumber);
            }

            // IDMS Inquiry with E7 outage fallback
            var queueType = QueueType.NonBooking;
            var isNewCustomer = false;
            var isUnverified = false;
            var customerType = CustomerType.Retail;
            string customerName = null, customerPhone = null, vehicleModel = null, vehicleColor = null, vin = null;
            string reservationNo = null, workOrderNo = null;
            DateTime? scheduledArrival = null, lastPkbDate = null;
            string idmsError = null;

            try
            {
                var reservations = await _idms.GetReservationsAsync(normalizedPlate, ct);
                // E2 (tolerance 0..7) & E11 (closest time)
                var matchedBooking = QueueBusinessRules.SelectEligibleBooking(reservations, localNow, branch.BookingToleranceDays);

                if (matchedBooking != null)
                {
                    queueType = QueueType.Booking;
                    reservationNo = matchedBooking.ReservationNo;
                    scheduledArrival = matchedBooking.ScheduledArrivalDateAndTime;
                    customerName = matchedBooking.CustomerName;
                    customerPhone = matchedBooking.CustomerPhone;
                    customerType = matchedBooking.CustomerType;
                    vehicleModel = matchedBooking.VehicleModel;
                    vehicleColor = matchedBooking.VehicleColor;
                    vin = matchedBooking.Vin;
                }
                else
                {
                    var vehicleWo = await _idms.GetVehicleWorkOrderAsync(normalizedPlate, ct);
                    if (vehicleWo != null)
                    {
                        customerName = vehicleWo.CustomerName;
                        customerPhone = vehicleWo.CustomerPhone;
                        customerType = vehicleWo.CustomerType;
                        vehicleModel = vehicleWo.VehicleModel;
                        vehicleColor = vehicleWo.VehicleColor;
                        vin = vehicleWo.Vin;
                        workOrderNo = vehicleWo.LastWorkOrderNo;
                        lastPkbDate = vehicleWo.LastPkbDate;
                    }
                    else
                    {
                        // E1: Customer Baru
                        isNewCustomer = true;
                        customerName = "Customer Baru";
                    }
                }
            }
            catch (Exception ex)
            {
                // E7: IDMS down/timeout -> create local Non-Booking ("Belum Terverifikasi")
                _logger.LogWarning(ex, "[E7 Fallback] IDMS unavailable during check-in for {Plate}", plateDisplay);
                queueType = QueueType.NonBooking;
                isUnverified = true;
                idmsError = ex.Message;
            }

            // Atomic separate daily counter (B-001 / N-001)
            var counter = await _db.QueueCounters.FirstOrDefaultAsync(c =>
                c.BranchId == branch.Id && c.QueueDate == today && c.QueueType == queueType, ct);

            int nextSeq;
            if (counter == null)
            {
                nextSeq = 1;
                counter = new QueueCounter
                {
                    BranchId = branch.Id,
                    QueueDate = today,
                    QueueType = queueType,
                    LastSequence = nextSeq
                };
                _db.QueueCounters.Add(counter);
            }
            else
            {
                nextSeq = counter.LastSequence + 1;
                counter.LastSequence = nextSeq;
                counter.RowVersion = Guid.NewGuid().ToString("N");
            }

            var queueNumber = QueueBusinessRules.FormatQueueNumber(queueType, nextSeq);

            var record = new ServiceQueueRecord
            {
                BranchId = branch.Id,
                QueueDate = today,
                SequenceNumber = nextSeq,
                QueueNumber = queueNumber,
                QueueType = queueType,
                QueueStatus = QueueStatus.CheckIn,
                CallStatus = CallStatus.Waiting,
                PlateNumber = plateDisplay,
                NormalizedPlateNumber = normalizedPlate,
                IsNewCustomer = isNewCustomer,
                IsUnverified = isUnverified,
                CustomerType = customerType,
                CustomerName = customerName,
                CustomerPhone = customerPhone,
                VehicleModel = vehicleModel,
                VehicleColor = vehicleColor,
                Vin = vin,
                IdmsReservationNo = reservationNo,
                ScheduledArrival = scheduledArrival,
                IdmsWorkOrderNo = workOrderNo,
                LastPkbDate = lastPkbDate,
                CheckInTime = localNow,
                IdmsSyncStatus = IdmsSyncStatus.PendingSync,
                IdmsSyncError = idmsError
            };

            _db.ServiceQueues.Add(record);
            _db.QueueAuditLogs.Add(new QueueAuditLog
            {
                ServiceQueueId = record.Id,
                QueueNumber = record.QueueNumber,
                Action = "CheckIn",
                NewValue = $"{record.QueueNumber} ({record.QueueType}) - {record.PlateNumber}",
                ActorName = string.IsNullOrWhiteSpace(actorName) ? "Security" : actorName,
                Notes = isUnverified
                    ? "IDMS tidak terjangkau (E7) — dibuat lokal sebagai Belum Terverifikasi & PendingSync"
                    : (isNewCustomer ? "Customer Baru (E1) — lengkapi data di backend SA" : $"Terverifikasi IDMS ({reservationNo ?? workOrderNo})"),
                Timestamp = localNow
            });

            await _db.SaveChangesAsync(ct);

            // Sync to IDMS Service Queue
            if (!isUnverified)
            {
                await TrySyncToIdmsAsync(record, null, ct);
            }

            await BroadcastBoardUpdateAsync(branch.BranchCode, ct);
            return record;
        }
        finally
        {
            ConcurrencyLock.Release();
        }
    }

    /// <summary>
    /// EP-004 (E4): Edit license plate before queue is called, with mandatory Audit Log.
    /// </summary>
    public async Task<ServiceQueueRecord> EditPlateAsync(Guid queueId, string newPlateNumber, string actorName = "Security", CancellationToken ct = default)
    {
        var normalized = QueueBusinessRules.NormalizePlateKey(newPlateNumber);
        if (string.IsNullOrEmpty(normalized) || normalized.Length < 3 || normalized.Length > 12)
            throw new ServiceQueueException("Nomor polisi baru tidak valid.", 400, "INVALID_PLATE");

        var newDisplay = QueueBusinessRules.FormatPlateDisplay(newPlateNumber);

        await ConcurrencyLock.WaitAsync(ct);
        try
        {
            var record = await _db.ServiceQueues.FirstOrDefaultAsync(q => q.Id == queueId, ct)
                ?? throw new ServiceQueueException("Antrian tidak ditemukan.", 404, "QUEUE_NOT_FOUND");

            if (!QueueBusinessRules.CanEditPlateNumber(record))
                throw new ServiceQueueException("Nomor polisi hanya dapat diubah sebelum antrian dipanggil oleh Service Advisor (aturan E4).", 400, "EDIT_PLATE_LOCKED");

            // Ensure new plate does not collide with another active ticket today (E3)
            var dup = await _db.ServiceQueues.FirstOrDefaultAsync(q =>
                q.Id != record.Id &&
                q.BranchId == record.BranchId &&
                q.QueueDate == record.QueueDate &&
                q.NormalizedPlateNumber == normalized &&
                q.QueueStatus != QueueStatus.Cancelled &&
                q.QueueStatus != QueueStatus.GateOut &&
                q.QueueStatus != QueueStatus.NoShow, ct);
            if (dup != null)
                throw new ServiceQueueException($"Nomor polisi {newDisplay} sudah digunakan oleh antrian aktif {dup.QueueNumber}.", 409, "DUPLICATE_CHECKIN", dup.QueueNumber);

            var oldPlate = record.PlateNumber;
            record.PlateNumber = newDisplay;
            record.NormalizedPlateNumber = normalized;
            record.RowVersion = Guid.NewGuid().ToString("N");

            _db.QueueAuditLogs.Add(new QueueAuditLog
            {
                ServiceQueueId = record.Id,
                QueueNumber = record.QueueNumber,
                Action = "EditPlate",
                OldValue = oldPlate,
                NewValue = newDisplay,
                ActorName = string.IsNullOrWhiteSpace(actorName) ? "Security/SA" : actorName,
                Notes = "Koreksi nomor polisi sebelum dipanggil SA (E4)",
                Timestamp = LocalNow()
            });

            await _db.SaveChangesAsync(ct);
            var branch = await _db.Branches.FirstAsync(b => b.Id == record.BranchId, ct);
            await BroadcastBoardUpdateAsync(branch.BranchCode, ct);
            return record;
        }
        finally
        {
            ConcurrencyLock.Release();
        }
    }

    /// <summary>
    /// EP-002 (tr_CallNextQueue): Booking-prioritized calling, Khusus Booking enforcement, Atomic Lock (E6),
    /// Voice Announcement FIFO (E10), and IDMS Service Queue Sync.
    /// </summary>
    public async Task<(ServiceQueueRecord Queue, VoiceAnnouncement Announcement)> CallNextAsync(
        Guid serviceAdvisorId,
        Guid? specificQueueId = null,
        CancellationToken ct = default)
    {
        await ConcurrencyLock.WaitAsync(ct);
        try
        {
            var sa = await _db.ServiceAdvisors.FirstOrDefaultAsync(x => x.Id == serviceAdvisorId, ct)
                ?? throw new ServiceQueueException("Service Advisor tidak ditemukan.", 404, "SA_NOT_FOUND");

            if (!sa.IsActive)
                throw new ServiceQueueException($"Service Advisor {sa.Name} tidak aktif.", 403, "SA_INACTIVE");

            var branch = await _db.Branches.FirstAsync(b => b.Id == sa.BranchId, ct);
            var localNow = LocalNow();
            var today = localNow.Date;

            ServiceQueueRecord target;
            if (specificQueueId.HasValue)
            {
                target = await _db.ServiceQueues.FirstOrDefaultAsync(q => q.Id == specificQueueId.Value, ct)
                    ?? throw new ServiceQueueException("Antrian tidak ditemukan.", 404, "QUEUE_NOT_FOUND");

                if (!QueueBusinessRules.CanServiceAdvisorCall(sa, target.QueueType))
                    throw new ServiceQueueException($"SA {sa.Name} bertanda 'Khusus Booking' dan hanya boleh memanggil antrian Booking.", 403, "BOOKING_ONLY_SA");

                if (target.QueueStatus != QueueStatus.CheckIn || (target.CallStatus != CallStatus.Waiting && target.CallStatus != CallStatus.Absent))
                    throw new ServiceQueueException($"Antrian {target.QueueNumber} sedang berstatus {target.QueueStatus}/{target.CallStatus} dan tidak dapat dipanggil.", 409, "QUEUE_ALREADY_CLAIMED");
            }
            else
            {
                var waiting = await _db.ServiceQueues
                    .Where(q => q.BranchId == branch.Id && q.QueueDate == today && q.QueueStatus == QueueStatus.CheckIn && q.CallStatus == CallStatus.Waiting)
                    .ToListAsync(ct);

                target = QueueBusinessRules.SelectNextQueueForAdvisor(waiting, sa);
                if (target == null)
                    throw new ServiceQueueException(
                        sa.IsBookingOnly
                            ? "Tidak ada antrian Booking yang menunggu (SA ini Khusus Booking)."
                            : "Tidak ada antrian menunggu saat ini.",
                        404,
                        "NO_WAITING_QUEUE");
            }

            var prevCallStatus = target.CallStatus;
            target.ServiceAdvisorId = sa.Id;
            target.ServiceAdvisorName = sa.Name;
            target.CounterNumber = sa.CounterNumber;
            target.CallStatus = CallStatus.Calling;
            target.CalledTime = localNow;
            target.RecallCount += 1;
            target.RowVersion = Guid.NewGuid().ToString("N");

            var announcement = await EnqueueVoiceAnnouncementAsync(branch, target, sa, AnnouncementType.ServiceAdvisorCall, localNow, ct);

            _db.QueueAuditLogs.Add(new QueueAuditLog
            {
                ServiceQueueId = target.Id,
                QueueNumber = target.QueueNumber,
                Action = prevCallStatus == CallStatus.Absent ? "Recall" : "Call",
                OldValue = prevCallStatus.ToString(),
                NewValue = $"Calling by {sa.Name} (Meja {sa.CounterNumber})",
                ActorName = sa.Name,
                Notes = announcement.SpokenText,
                Timestamp = localNow
            });

            await _db.SaveChangesAsync(ct);
            await TrySyncToIdmsAsync(target, sa, ct);
            await BroadcastAnnouncementAndBoardAsync(branch.BranchCode, announcement, ct);

            return (target, announcement);
        }
        finally
        {
            ConcurrencyLock.Release();
        }
    }

    public async Task<(ServiceQueueRecord Queue, VoiceAnnouncement Announcement)> RecallAsync(Guid queueId, Guid serviceAdvisorId, CancellationToken ct = default)
    {
        await ConcurrencyLock.WaitAsync(ct);
        try
        {
            var record = await _db.ServiceQueues.FirstOrDefaultAsync(q => q.Id == queueId, ct)
                ?? throw new ServiceQueueException("Antrian tidak ditemukan.", 404, "QUEUE_NOT_FOUND");
            var sa = await _db.ServiceAdvisors.FirstOrDefaultAsync(x => x.Id == serviceAdvisorId, ct)
                ?? throw new ServiceQueueException("Service Advisor tidak ditemukan.", 404, "SA_NOT_FOUND");

            if (!QueueBusinessRules.CanServiceAdvisorCall(sa, record.QueueType))
                throw new ServiceQueueException($"SA {sa.Name} bertanda 'Khusus Booking'.", 403, "BOOKING_ONLY_SA");

            if (record.QueueStatus != QueueStatus.CheckIn)
                throw new ServiceQueueException("Hanya antrian berstatus Check In (Dipanggil/Tidak Hadir) yang dapat dipanggil ulang.", 400, "INVALID_STATUS");

            var branch = await _db.Branches.FirstAsync(b => b.Id == record.BranchId, ct);
            var localNow = LocalNow();

            record.ServiceAdvisorId = sa.Id;
            record.ServiceAdvisorName = sa.Name;
            record.CounterNumber = sa.CounterNumber;
            record.CallStatus = CallStatus.Calling;
            record.CalledTime = localNow;
            record.RecallCount += 1;
            record.RowVersion = Guid.NewGuid().ToString("N");

            var announcement = await EnqueueVoiceAnnouncementAsync(branch, record, sa, AnnouncementType.ServiceAdvisorCall, localNow, ct);

            _db.QueueAuditLogs.Add(new QueueAuditLog
            {
                ServiceQueueId = record.Id,
                QueueNumber = record.QueueNumber,
                Action = "Recall",
                NewValue = $"Panggil Ulang ke-{record.RecallCount} (Meja {sa.CounterNumber})",
                ActorName = sa.Name,
                Notes = announcement.SpokenText,
                Timestamp = localNow
            });

            await _db.SaveChangesAsync(ct);
            await BroadcastAnnouncementAndBoardAsync(branch.BranchCode, announcement, ct);
            return (record, announcement);
        }
        finally
        {
            ConcurrencyLock.Release();
        }
    }

    public async Task<ServiceQueueRecord> MarkAbsentAsync(Guid queueId, string actorName = "SA", CancellationToken ct = default)
    {
        var record = await _db.ServiceQueues.FirstOrDefaultAsync(q => q.Id == queueId, ct)
            ?? throw new ServiceQueueException("Antrian tidak ditemukan.", 404, "QUEUE_NOT_FOUND");

        if (record.QueueStatus != QueueStatus.CheckIn)
            throw new ServiceQueueException("Hanya antrian Check In yang dapat ditandai Tidak Hadir.", 400, "INVALID_STATUS");

        var localNow = LocalNow();
        record.CallStatus = CallStatus.Absent;
        record.RowVersion = Guid.NewGuid().ToString("N");

        _db.QueueAuditLogs.Add(new QueueAuditLog
        {
            ServiceQueueId = record.Id,
            QueueNumber = record.QueueNumber,
            Action = "Absent",
            OldValue = "Calling",
            NewValue = "Absent (Menunggu Panggil Ulang s/d Jam Tutup)",
            ActorName = actorName,
            Notes = "Customer tidak hadir saat dipanggil (E5) — tetap bisa dipanggil ulang s/d jam tutup cabang",
            Timestamp = localNow
        });

        await _db.SaveChangesAsync(ct);
        var branch = await _db.Branches.FirstAsync(b => b.Id == record.BranchId, ct);
        await BroadcastBoardUpdateAsync(branch.BranchCode, ct);
        return record;
    }

    public async Task<ServiceQueueRecord> StartServiceAsync(Guid queueId, Guid? serviceAdvisorId = null, CancellationToken ct = default)
    {
        var record = await _db.ServiceQueues.FirstOrDefaultAsync(q => q.Id == queueId, ct)
            ?? throw new ServiceQueueException("Antrian tidak ditemukan.", 404, "QUEUE_NOT_FOUND");

        if (record.QueueStatus != QueueStatus.CheckIn)
            throw new ServiceQueueException("Hanya antrian berstatus Check In yang dapat mulai dilayani.", 400, "INVALID_STATUS");

        ServiceAdvisor sa = null;
        if (serviceAdvisorId.HasValue)
        {
            sa = await _db.ServiceAdvisors.FirstOrDefaultAsync(x => x.Id == serviceAdvisorId.Value, ct);
            if (sa != null)
            {
                record.ServiceAdvisorId = sa.Id;
                record.ServiceAdvisorName = sa.Name;
                record.CounterNumber = sa.CounterNumber;
            }
        }
        else if (record.ServiceAdvisorId.HasValue)
        {
            sa = await _db.ServiceAdvisors.FirstOrDefaultAsync(x => x.Id == record.ServiceAdvisorId.Value, ct);
        }

        var localNow = LocalNow();
        record.QueueStatus = QueueStatus.OnProgress;
        record.CallStatus = CallStatus.Serving;
        record.ServiceStartTime = localNow;
        record.WaitTimeMinutes = QueueBusinessRules.CalculateMinutes(record.CheckInTime, localNow);
        if (string.IsNullOrWhiteSpace(record.IdmsWorkOrderNo))
        {
            record.IdmsWorkOrderNo = $"PKB-{localNow:yyyyMMdd}-{record.SequenceNumber:000}";
        }
        record.RowVersion = Guid.NewGuid().ToString("N");

        _db.QueueAuditLogs.Add(new QueueAuditLog
        {
            ServiceQueueId = record.Id,
            QueueNumber = record.QueueNumber,
            Action = "StartService",
            OldValue = "CheckIn",
            NewValue = $"OnProgress (PKB: {record.IdmsWorkOrderNo}, Wait: {record.WaitTimeMinutes}m)",
            ActorName = sa?.Name ?? record.ServiceAdvisorName ?? "SA",
            Timestamp = localNow
        });

        await _db.SaveChangesAsync(ct);
        await TrySyncToIdmsAsync(record, sa, ct);
        var branch = await _db.Branches.FirstAsync(b => b.Id == record.BranchId, ct);
        await BroadcastBoardUpdateAsync(branch.BranchCode, ct);
        return record;
    }

    public async Task<ServiceQueueRecord> CompleteNewCustomerAsync(
        Guid queueId,
        string customerName,
        string customerPhone,
        string vehicleModel,
        string vehicleColor,
        CustomerType customerType,
        string actorName = "SA",
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(customerName))
            throw new ServiceQueueException("Nama customer wajib diisi.", 400, "VALIDATION_ERROR");

        var record = await _db.ServiceQueues.FirstOrDefaultAsync(q => q.Id == queueId, ct)
            ?? throw new ServiceQueueException("Antrian tidak ditemukan.", 404, "QUEUE_NOT_FOUND");

        record.CustomerName = customerName.Trim();
        record.CustomerPhone = customerPhone?.Trim();
        record.VehicleModel = vehicleModel?.Trim();
        record.VehicleColor = vehicleColor?.Trim();
        record.CustomerType = customerType;
        record.RowVersion = Guid.NewGuid().ToString("N");

        _db.QueueAuditLogs.Add(new QueueAuditLog
        {
            ServiceQueueId = record.Id,
            QueueNumber = record.QueueNumber,
            Action = "CompleteNewCustomer",
            NewValue = $"{record.CustomerName} ({record.CustomerType}) - {record.VehicleModel}",
            ActorName = actorName,
            Notes = "Pelengkapan data Customer Baru (E1) oleh SA di backend",
            Timestamp = LocalNow()
        });

        await _db.SaveChangesAsync(ct);
        return record;
    }

    public async Task<ServiceQueueRecord> FinishServiceAsync(Guid queueId, string actorName = "SA", CancellationToken ct = default)
    {
        var record = await _db.ServiceQueues.FirstOrDefaultAsync(q => q.Id == queueId, ct)
            ?? throw new ServiceQueueException("Antrian tidak ditemukan.", 404, "QUEUE_NOT_FOUND");

        if (record.QueueStatus != QueueStatus.OnProgress)
            throw new ServiceQueueException("Hanya antrian On Progress yang dapat diselesaikan (Finish).", 400, "INVALID_STATUS");

        var localNow = LocalNow();
        record.QueueStatus = QueueStatus.Finish;
        record.ServiceEndTime = localNow;
        record.ServiceDurationMinutes = QueueBusinessRules.CalculateMinutes(record.ServiceStartTime, localNow);
        record.CallStatus = record.CustomerType == CustomerType.Fleet ? CallStatus.ReadyForGateOut : CallStatus.Serving;
        record.RowVersion = Guid.NewGuid().ToString("N");

        _db.QueueAuditLogs.Add(new QueueAuditLog
        {
            ServiceQueueId = record.Id,
            QueueNumber = record.QueueNumber,
            Action = "Finish",
            OldValue = "OnProgress",
            NewValue = $"Finish (Durasi: {record.ServiceDurationMinutes}m)",
            ActorName = actorName,
            Timestamp = localNow
        });

        await _db.SaveChangesAsync(ct);
        var sa = record.ServiceAdvisorId.HasValue ? await _db.ServiceAdvisors.FirstOrDefaultAsync(x => x.Id == record.ServiceAdvisorId.Value, ct) : null;
        await TrySyncToIdmsAsync(record, sa, ct);
        var branch = await _db.Branches.FirstAsync(b => b.Id == record.BranchId, ct);
        await BroadcastBoardUpdateAsync(branch.BranchCode, ct);
        return record;
    }

    public async Task<(ServiceQueueRecord Queue, VoiceAnnouncement Announcement)> CounterCallPaymentAsync(Guid queueId, string actorName = "SA", CancellationToken ct = default)
    {
        var record = await _db.ServiceQueues.FirstOrDefaultAsync(q => q.Id == queueId, ct)
            ?? throw new ServiceQueueException("Antrian tidak ditemukan.", 404, "QUEUE_NOT_FOUND");

        if (record.QueueStatus != QueueStatus.Finish)
            throw new ServiceQueueException("Counter Call pembayaran hanya dapat dilakukan setelah status antrian Finish.", 400, "INVALID_STATUS");

        var branch = await _db.Branches.FirstAsync(b => b.Id == record.BranchId, ct);
        var sa = record.ServiceAdvisorId.HasValue
            ? await _db.ServiceAdvisors.FirstOrDefaultAsync(x => x.Id == record.ServiceAdvisorId.Value, ct)
            : null;
        var localNow = LocalNow();

        record.CallStatus = CallStatus.PaymentCall;
        record.PaymentCallTime = localNow;
        record.RowVersion = Guid.NewGuid().ToString("N");

        var announcement = await EnqueueVoiceAnnouncementAsync(branch, record, sa, AnnouncementType.PaymentCounterCall, localNow, ct);

        _db.QueueAuditLogs.Add(new QueueAuditLog
        {
            ServiceQueueId = record.Id,
            QueueNumber = record.QueueNumber,
            Action = "CounterCall",
            NewValue = $"Counter Call Pembayaran (Meja {record.CounterNumber ?? 1})",
            ActorName = actorName,
            Notes = announcement.SpokenText,
            Timestamp = localNow
        });

        await _db.SaveChangesAsync(ct);
        await BroadcastAnnouncementAndBoardAsync(branch.BranchCode, announcement, ct);
        return (record, announcement);
    }

    public async Task<ServiceQueueRecord> MarkPaidAndGenerateQrAsync(Guid queueId, string actorName = "Kasir/SA", CancellationToken ct = default)
    {
        var record = await _db.ServiceQueues.FirstOrDefaultAsync(q => q.Id == queueId, ct)
            ?? throw new ServiceQueueException("Antrian tidak ditemukan.", 404, "QUEUE_NOT_FOUND");

        if (record.QueueStatus != QueueStatus.Finish && record.QueueStatus != QueueStatus.OnProgress)
            throw new ServiceQueueException("Status antrian tidak valid untuk pelunasan.", 400, "INVALID_STATUS");

        var branch = await _db.Branches.FirstAsync(b => b.Id == record.BranchId, ct);
        record.IsPaid = true;
        if (string.IsNullOrEmpty(record.GatePassQrCode))
        {
            record.GatePassQrCode = QueueBusinessRules.GenerateGatePassQrToken(
                branch.BranchCode, record.QueueDate, record.QueueNumber, record.NormalizedPlateNumber);
        }
        record.CallStatus = CallStatus.ReadyForGateOut;
        record.RowVersion = Guid.NewGuid().ToString("N");

        _idms.MarkWorkOrderPaid(record.PlateNumber, true);

        _db.QueueAuditLogs.Add(new QueueAuditLog
        {
            ServiceQueueId = record.Id,
            QueueNumber = record.QueueNumber,
            Action = "MarkPaid",
            NewValue = $"Lunas | QR: {record.GatePassQrCode}",
            ActorName = actorName,
            Notes = "Pembayaran lunas & QR Gate Pass diterbitkan (Catatan #6)",
            Timestamp = LocalNow()
        });

        await _db.SaveChangesAsync(ct);
        await BroadcastBoardUpdateAsync(branch.BranchCode, ct);
        return record;
    }

    /// <summary>
    /// E8: Transfer queue to another active Service Advisor.
    /// </summary>
    public async Task<ServiceQueueRecord> TransferServiceAdvisorAsync(Guid queueId, Guid targetSaId, string actorName = "SA", string reason = null, CancellationToken ct = default)
    {
        var record = await _db.ServiceQueues.FirstOrDefaultAsync(q => q.Id == queueId, ct)
            ?? throw new ServiceQueueException("Antrian tidak ditemukan.", 404, "QUEUE_NOT_FOUND");
        var targetSa = await _db.ServiceAdvisors.FirstOrDefaultAsync(x => x.Id == targetSaId, ct)
            ?? throw new ServiceQueueException("SA tujuan tidak ditemukan.", 404, "SA_NOT_FOUND");

        if (!targetSa.IsActive)
            throw new ServiceQueueException($"SA tujuan {targetSa.Name} sedang tidak aktif.", 400, "SA_INACTIVE");
        if (!QueueBusinessRules.CanServiceAdvisorCall(targetSa, record.QueueType))
            throw new ServiceQueueException($"SA tujuan {targetSa.Name} bertanda Khusus Booking dan tidak dapat menerima antrian Non-Booking.", 403, "BOOKING_ONLY_SA");

        var oldSaName = record.ServiceAdvisorName ?? "(Belum di-assign)";
        record.ServiceAdvisorId = targetSa.Id;
        record.ServiceAdvisorName = targetSa.Name;
        record.CounterNumber = targetSa.CounterNumber;
        record.RowVersion = Guid.NewGuid().ToString("N");

        _db.QueueAuditLogs.Add(new QueueAuditLog
        {
            ServiceQueueId = record.Id,
            QueueNumber = record.QueueNumber,
            Action = "TransferSA",
            OldValue = oldSaName,
            NewValue = $"{targetSa.Name} (Meja {targetSa.CounterNumber})",
            ActorName = actorName,
            Notes = string.IsNullOrWhiteSpace(reason) ? "Transfer ke SA lain (E8)" : reason,
            Timestamp = LocalNow()
        });

        await _db.SaveChangesAsync(ct);
        await TrySyncToIdmsAsync(record, targetSa, ct);
        var branch = await _db.Branches.FirstAsync(b => b.Id == record.BranchId, ct);
        await BroadcastBoardUpdateAsync(branch.BranchCode, ct);
        return record;
    }

    public async Task<ServiceQueueRecord> CancelQueueAsync(Guid queueId, string actorName = "SA", string reason = null, CancellationToken ct = default)
    {
        var record = await _db.ServiceQueues.FirstOrDefaultAsync(q => q.Id == queueId, ct)
            ?? throw new ServiceQueueException("Antrian tidak ditemukan.", 404, "QUEUE_NOT_FOUND");

        if (record.QueueStatus == QueueStatus.GateOut || record.QueueStatus == QueueStatus.Cancelled)
            throw new ServiceQueueException($"Antrian sudah berstatus {record.QueueStatus}.", 400, "INVALID_STATUS");

        var oldStatus = record.QueueStatus.ToString();
        record.QueueStatus = QueueStatus.Cancelled;
        record.CallStatus = CallStatus.Completed;
        record.RowVersion = Guid.NewGuid().ToString("N");

        _db.QueueAuditLogs.Add(new QueueAuditLog
        {
            ServiceQueueId = record.Id,
            QueueNumber = record.QueueNumber,
            Action = "Cancel",
            OldValue = oldStatus,
            NewValue = "Cancelled",
            ActorName = actorName,
            Notes = string.IsNullOrWhiteSpace(reason) ? "Antrian dibatalkan" : reason,
            Timestamp = LocalNow()
        });

        await _db.SaveChangesAsync(ct);
        var branch = await _db.Branches.FirstAsync(b => b.Id == record.BranchId, ct);
        await BroadcastBoardUpdateAsync(branch.BranchCode, ct);
        return record;
    }

    /// <summary>
    /// EP-003 (tr_GateOutVehicle): Retail via QR Gate Pass (must be paid) OR Fleet via Plate lookup against IDMS PKB.
    /// </summary>
    public async Task<(ServiceQueueRecord Queue, string Message)> GateOutAsync(string qrCode, string plateNumber, string actorName = "Security Gate Out", CancellationToken ct = default)
    {
        var usedQr = !string.IsNullOrWhiteSpace(qrCode);
        ServiceQueueRecord record;

        if (usedQr)
        {
            var trimmedQr = qrCode.Trim();
            record = await _db.ServiceQueues.FirstOrDefaultAsync(q => q.GatePassQrCode == trimmedQr, ct);
            if (record == null)
                throw new ServiceQueueException("QR Gate Pass tidak valid atau tidak ditemukan.", 400, "INVALID_QR");
        }
        else
        {
            var normalized = QueueBusinessRules.NormalizePlateKey(plateNumber);
            if (string.IsNullOrEmpty(normalized))
                throw new ServiceQueueException("Silakan scan QR Gate Pass (Retail) atau input Nomor Polisi (Fleet).", 400, "MISSING_INPUT");

            record = await _db.ServiceQueues
                .Where(q => q.NormalizedPlateNumber == normalized && q.QueueStatus != QueueStatus.Cancelled && q.QueueStatus != QueueStatus.NoShow)
                .OrderByDescending(q => q.CheckInTime)
                .FirstOrDefaultAsync(ct);

            if (record == null)
                throw new ServiceQueueException($"Tidak ditemukan antrian aktif untuk kendaraan {QueueBusinessRules.FormatPlateDisplay(plateNumber)}.", 404, "QUEUE_NOT_FOUND");
        }

        var customerType = record.CustomerType;
        var isPaid = record.IsPaid;

        // Cross-check IDMS PKB when Security checks out via plate number (Note #6)
        if (!usedQr)
        {
            try
            {
                var gateStatus = await _idms.GetGateStatusAsync(record.NormalizedPlateNumber, ct);
                if (gateStatus != null && gateStatus.Found)
                {
                    customerType = gateStatus.CustomerType;
                    isPaid = isPaid || gateStatus.IsPaid;
                    record.CustomerType = customerType;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "IDMS Gate Status lookup failed; falling back to local Dataverse state.");
            }
        }

        var validation = QueueBusinessRules.ValidateGateOut(customerType, isPaid, usedQr, record.QueueStatus);
        if (!validation.Allowed)
            throw new ServiceQueueException(validation.Reason, 400, "GATE_OUT_DENIED");

        var oldStatus = record.QueueStatus.ToString();
        var localNow = LocalNow();
        record.QueueStatus = QueueStatus.GateOut;
        record.CallStatus = CallStatus.Completed;
        record.GateOutTime = localNow;
        record.RowVersion = Guid.NewGuid().ToString("N");

        _db.QueueAuditLogs.Add(new QueueAuditLog
        {
            ServiceQueueId = record.Id,
            QueueNumber = record.QueueNumber,
            Action = "GateOut",
            OldValue = oldStatus,
            NewValue = $"GateOut ({customerType}, {(usedQr ? "QR Scan" : "Plate Check")})",
            ActorName = actorName,
            Notes = validation.Reason,
            Timestamp = localNow
        });

        await _db.SaveChangesAsync(ct);
        var sa = record.ServiceAdvisorId.HasValue ? await _db.ServiceAdvisors.FirstOrDefaultAsync(x => x.Id == record.ServiceAdvisorId.Value, ct) : null;
        await TrySyncToIdmsAsync(record, sa, ct);
        var branch = await _db.Branches.FirstAsync(b => b.Id == record.BranchId, ct);
        await BroadcastBoardUpdateAsync(branch.BranchCode, ct);

        return (record, validation.Reason);
    }

    /// <summary>
    /// EP-006: Strictly PII-free public Monitor TV payload (NFR-004 / Note #8).
    /// </summary>
    public async Task<TvMonitorStateDto> GetTvMonitorStateAsync(string branchCode = "TR-JKT01", long sinceAnnouncementSeq = 0, CancellationToken ct = default)
    {
        var branch = await GetBranchAsync(branchCode, ct);
        var localNow = LocalNow();
        var today = localNow.Date;

        var todayQueues = await _db.ServiceQueues
            .Where(q => q.BranchId == branch.Id && q.QueueDate == today)
            .OrderBy(q => q.CheckInTime)
            .ToListAsync(ct);

        static TvMonitorQueueItemDto ProjectPublic(ServiceQueueRecord q) => new()
        {
            Id = q.Id,
            QueueNumber = q.QueueNumber,
            QueueType = q.QueueType.ToString(),
            QueueStatus = q.QueueStatus.ToString(),
            CallStatus = q.CallStatus.ToString(),
            CounterNumber = q.CounterNumber,
            ServiceAdvisorName = q.ServiceAdvisorName,
            CheckInTime = q.CheckInTime,
            CalledTime = q.CalledTime,
            PaymentCallTime = q.PaymentCallTime
        };

        var activeCalls = todayQueues
            .Where(q => (q.QueueStatus == QueueStatus.CheckIn && q.CallStatus == CallStatus.Calling) ||
                        (q.QueueStatus == QueueStatus.Finish && q.CallStatus == CallStatus.PaymentCall))
            .OrderByDescending(q => q.PaymentCallTime ?? q.CalledTime ?? q.CheckInTime)
            .Select(ProjectPublic)
            .ToList();

        var announcementsQuery = _db.VoiceAnnouncements
            .Where(a => a.BranchId == branch.Id && a.CreatedOn >= today);

        if (sinceAnnouncementSeq > 0)
            announcementsQuery = announcementsQuery.Where(a => a.SequenceNo > sinceAnnouncementSeq);

        var announcements = await announcementsQuery
            .OrderByDescending(a => a.SequenceNo)
            .Take(20)
            .OrderBy(a => a.SequenceNo)
            .Select(a => new TvMonitorAnnouncementDto
            {
                SequenceNo = a.SequenceNo,
                QueueNumber = a.QueueNumber,
                CounterNumber = a.CounterNumber,
                AnnouncementType = a.AnnouncementType.ToString(),
                SpokenText = a.SpokenText,
                CreatedOn = a.CreatedOn
            })
            .ToListAsync(ct);

        return new TvMonitorStateDto
        {
            BranchCode = branch.BranchCode,
            BranchName = branch.Name,
            ClosingTime = branch.ClosingTime,
            VoiceLanguage = branch.VoiceLanguage,
            VoiceRate = branch.VoiceRate,
            VoicePitch = branch.VoicePitch,
            ServerLocalTime = localNow,
            CurrentCalling = activeCalls.FirstOrDefault(x => x.CallStatus == CallStatus.Calling.ToString()),
            CurrentPaymentCall = activeCalls.FirstOrDefault(x => x.CallStatus == CallStatus.PaymentCall.ToString()),
            ActiveCalls = activeCalls,
            WaitingBooking = todayQueues
                .Where(q => q.QueueStatus == QueueStatus.CheckIn && q.CallStatus == CallStatus.Waiting && q.QueueType == QueueType.Booking)
                .OrderBy(q => q.CheckInTime)
                .Select(ProjectPublic).ToList(),
            WaitingNonBooking = todayQueues
                .Where(q => q.QueueStatus == QueueStatus.CheckIn && q.CallStatus == CallStatus.Waiting && q.QueueType == QueueType.NonBooking)
                .OrderBy(q => q.CheckInTime)
                .Select(ProjectPublic).ToList(),
            AbsentRecallable = todayQueues
                .Where(q => q.QueueStatus == QueueStatus.CheckIn && q.CallStatus == CallStatus.Absent)
                .OrderBy(q => q.CheckInTime)
                .Select(ProjectPublic).ToList(),
            RecentAnnouncements = announcements
        };
    }

    public async Task<KpiSummaryDto> GetKpiReportAsync(string branchCode = "TR-JKT01", DateTime? date = null, CancellationToken ct = default)
    {
        var branch = await GetBranchAsync(branchCode, ct);
        var targetDate = (date ?? LocalNow()).Date;

        var queues = await _db.ServiceQueues
            .Where(q => q.BranchId == branch.Id && q.QueueDate == targetDate)
            .ToListAsync(ct);

        var advisors = await _db.ServiceAdvisors
            .Where(a => a.BranchId == branch.Id)
            .OrderBy(a => a.CounterNumber)
            .ToListAsync(ct);

        var waitValues = queues.Where(q => q.WaitTimeMinutes.HasValue).Select(q => q.WaitTimeMinutes.Value).ToList();
        var durValues = queues.Where(q => q.ServiceDurationMinutes.HasValue).Select(q => q.ServiceDurationMinutes.Value).ToList();

        var perSa = advisors.Select(sa =>
        {
            var saQueues = queues.Where(q => q.ServiceAdvisorId == sa.Id).ToList();
            var saWaits = saQueues.Where(q => q.WaitTimeMinutes.HasValue).Select(q => q.WaitTimeMinutes.Value).ToList();
            var saDurs = saQueues.Where(q => q.ServiceDurationMinutes.HasValue).Select(q => q.ServiceDurationMinutes.Value).ToList();

            return new SaKpiItemDto
            {
                ServiceAdvisorId = sa.Id,
                SaCode = sa.SaCode,
                ServiceAdvisorName = sa.Name,
                CounterNumber = sa.CounterNumber,
                IsBookingOnly = sa.IsBookingOnly,
                TotalHandled = saQueues.Count,
                BookingHandled = saQueues.Count(q => q.QueueType == QueueType.Booking),
                NonBookingHandled = saQueues.Count(q => q.QueueType == QueueType.NonBooking),
                CompletedCount = saQueues.Count(q => q.QueueStatus == QueueStatus.Finish || q.QueueStatus == QueueStatus.GateOut),
                NoShowCount = saQueues.Count(q => q.QueueStatus == QueueStatus.NoShow),
                AverageWaitTimeMinutes = saWaits.Count > 0 ? Math.Round(saWaits.Average(), 2) : 0,
                AverageServiceDurationMinutes = saDurs.Count > 0 ? Math.Round(saDurs.Average(), 2) : 0
            };
        }).ToArray();

        return new KpiSummaryDto
        {
            Date = targetDate,
            TotalQueues = queues.Count,
            BookingCount = queues.Count(q => q.QueueType == QueueType.Booking),
            NonBookingCount = queues.Count(q => q.QueueType == QueueType.NonBooking),
            WaitingCount = queues.Count(q => q.QueueStatus == QueueStatus.CheckIn),
            OnProgressCount = queues.Count(q => q.QueueStatus == QueueStatus.OnProgress),
            FinishCount = queues.Count(q => q.QueueStatus == QueueStatus.Finish),
            GateOutCount = queues.Count(q => q.QueueStatus == QueueStatus.GateOut),
            NoShowCount = queues.Count(q => q.QueueStatus == QueueStatus.NoShow),
            CancelledCount = queues.Count(q => q.QueueStatus == QueueStatus.Cancelled),
            NewCustomerCount = queues.Count(q => q.IsNewCustomer),
            PendingIdmsSyncCount = queues.Count(q => q.IdmsSyncStatus != IdmsSyncStatus.Synced),
            AverageWaitTimeMinutes = waitValues.Count > 0 ? Math.Round(waitValues.Average(), 2) : 0,
            AverageServiceDurationMinutes = durValues.Count > 0 ? Math.Round(durValues.Average(), 2) : 0,
            PerServiceAdvisor = perSa
        };
    }

    /// <summary>
    /// E5 Job: Transitions Absent/Unattended tickets in CheckIn to NoShow after Branch ClosingTime (default 17:00).
    /// </summary>
    public async Task<int> RunClosingTimeNoShowJobAsync(bool forceRun = false, DateTime? overrideLocalNow = null, CancellationToken ct = default)
    {
        var localNow = overrideLocalNow ?? LocalNow();
        var today = localNow.Date;
        var branches = await _db.Branches.Where(b => b.IsActive).ToListAsync(ct);
        int affected = 0;

        foreach (var branch in branches)
        {
            if (!forceRun && !QueueBusinessRules.IsPastClosingTime(localNow, branch.ClosingTime))
                continue;

            var candidates = await _db.ServiceQueues
                .Where(q => q.BranchId == branch.Id &&
                            q.QueueDate == today &&
                            q.QueueStatus == QueueStatus.CheckIn &&
                            (q.CallStatus == CallStatus.Absent || q.CallStatus == CallStatus.Calling))
                .ToListAsync(ct);

            foreach (var q in candidates)
            {
                q.QueueStatus = QueueStatus.NoShow;
                q.CallStatus = CallStatus.Completed;
                q.RowVersion = Guid.NewGuid().ToString("N");
                _db.QueueAuditLogs.Add(new QueueAuditLog
                {
                    ServiceQueueId = q.Id,
                    QueueNumber = q.QueueNumber,
                    Action = "AutoNoShow",
                    OldValue = "CheckIn (Absent/Calling)",
                    NewValue = "NoShow",
                    ActorName = "ClosingTimeNoShowJob",
                    Notes = $"Otomatis No Show melewati jam tutup bengkel {branch.ClosingTime} (E5)",
                    Timestamp = localNow
                });
                affected++;
            }

            if (candidates.Count > 0)
            {
                await _db.SaveChangesAsync(ct);
                await BroadcastBoardUpdateAsync(branch.BranchCode, ct);
            }
        }

        return affected;
    }

    /// <summary>
    /// E9 Job: Closes leftover waiting CheckIn tickets from previous days (or forced today for demo) as Cancelled ("Batal / Tidak Terlayani").
    /// </summary>
    public async Task<int> RunDailyResetJobAsync(bool includeTodayForDemo = false, DateTime? overrideLocalNow = null, CancellationToken ct = default)
    {
        var localNow = overrideLocalNow ?? LocalNow();
        var cutoffDate = includeTodayForDemo ? localNow.Date.AddDays(1) : localNow.Date;

        var leftovers = await _db.ServiceQueues
            .Where(q => q.QueueDate < cutoffDate && q.QueueStatus == QueueStatus.CheckIn)
            .ToListAsync(ct);

        foreach (var q in leftovers)
        {
            q.QueueStatus = QueueStatus.Cancelled;
            q.CallStatus = CallStatus.Completed;
            q.RowVersion = Guid.NewGuid().ToString("N");
            _db.QueueAuditLogs.Add(new QueueAuditLog
            {
                ServiceQueueId = q.Id,
                QueueNumber = q.QueueNumber,
                Action = "DailyResetCancel",
                OldValue = "CheckIn",
                NewValue = "Cancelled (Tidak Terlayani)",
                ActorName = "DailyQueueResetJob",
                Notes = "Ditutup otomatis saat reset harian 00:00 (E9)",
                Timestamp = localNow
            });
        }

        if (leftovers.Count > 0)
        {
            await _db.SaveChangesAsync(ct);
            var branchCodes = await _db.Branches.Select(b => b.BranchCode).ToListAsync(ct);
            foreach (var code in branchCodes)
                await BroadcastBoardUpdateAsync(code, ct);
        }

        return leftovers.Count;
    }

    /// <summary>
    /// E7 Job: Retries PendingSync / Failed queues to IDMS Service Queue once IDMS recovers.
    /// </summary>
    public async Task<int> RunIdmsRetrySyncJobAsync(CancellationToken ct = default)
    {
        var pending = await _db.ServiceQueues
            .Where(q => q.IdmsSyncStatus != IdmsSyncStatus.Synced)
            .OrderBy(q => q.CheckInTime)
            .Take(50)
            .ToListAsync(ct);

        int syncedCount = 0;
        foreach (var record in pending)
        {
            var sa = record.ServiceAdvisorId.HasValue
                ? await _db.ServiceAdvisors.FirstOrDefaultAsync(x => x.Id == record.ServiceAdvisorId.Value, ct)
                : null;

            if (await TrySyncToIdmsAsync(record, sa, ct))
            {
                if (record.IsUnverified)
                {
                    record.IsUnverified = false;
                    await _db.SaveChangesAsync(ct);
                }
                syncedCount++;
            }
        }

        return syncedCount;
    }

    private async Task<VoiceAnnouncement> EnqueueVoiceAnnouncementAsync(
        BranchConfig branch,
        ServiceQueueRecord queue,
        ServiceAdvisor sa,
        AnnouncementType type,
        DateTime localNow,
        CancellationToken ct)
    {
        var maxSeq = await _db.VoiceAnnouncements.MaxAsync(a => (long?)a.SequenceNo, ct) ?? 0;
        var counterNum = sa?.CounterNumber ?? queue.CounterNumber ?? 1;
        var spokenText = QueueBusinessRules.BuildVoiceAnnouncementText(
            branch, queue.QueueNumber, queue.PlateNumber, counterNum, type);

        var announcement = new VoiceAnnouncement
        {
            SequenceNo = maxSeq + 1,
            BranchId = branch.Id,
            ServiceQueueId = queue.Id,
            QueueNumber = queue.QueueNumber,
            PlateNumber = queue.PlateNumber,
            CounterNumber = counterNum,
            ServiceAdvisorName = sa?.Name ?? queue.ServiceAdvisorName ?? $"Meja {counterNum}",
            AnnouncementType = type,
            SpokenText = spokenText,
            CreatedOn = localNow
        };
        _db.VoiceAnnouncements.Add(announcement);
        return announcement;
    }

    private async Task<bool> TrySyncToIdmsAsync(ServiceQueueRecord record, ServiceAdvisor sa, CancellationToken ct)
    {
        try
        {
            var resp = await _idms.SyncServiceQueueAsync(new IdmsServiceQueueSyncRequest
            {
                ExternalQueueId = record.Id.ToString(),
                QueueNumber = record.QueueNumber,
                QueueType = record.QueueType.ToString(),
                PlateNumber = record.PlateNumber,
                CheckInTime = record.CheckInTime,
                ServiceAdvisorCode = sa?.SaCode,
                ServiceAdvisorName = sa?.Name ?? record.ServiceAdvisorName,
                CounterNumber = sa?.CounterNumber ?? record.CounterNumber,
                QueueStatus = record.QueueStatus.ToString(),
                CallStatus = record.CallStatus.ToString(),
                IsNewCustomer = record.IsNewCustomer,
                ReservationNo = record.IdmsReservationNo,
                WorkOrderNo = record.IdmsWorkOrderNo
            }, ct);

            record.IdmsServiceQueueId = resp.IdmsServiceQueueId;
            if (!string.IsNullOrWhiteSpace(resp.WorkOrderNo))
                record.IdmsWorkOrderNo = resp.WorkOrderNo;
            record.IdmsSyncStatus = IdmsSyncStatus.Synced;
            record.IdmsSyncError = null;
            record.RowVersion = Guid.NewGuid().ToString("N");
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (Exception ex)
        {
            record.IdmsSyncStatus = IdmsSyncStatus.PendingSync;
            record.IdmsSyncError = ex.Message;
            record.IdmsSyncRetryCount += 1;
            record.RowVersion = Guid.NewGuid().ToString("N");
            await _db.SaveChangesAsync(ct);
            return false;
        }
    }

    private async Task BroadcastBoardUpdateAsync(string branchCode, CancellationToken ct)
    {
        try
        {
            await _hub.Clients.All.SendAsync("QueueBoardUpdated", new { branchCode, timestamp = LocalNow() }, ct);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "SignalR broadcast skipped.");
        }
    }

    private async Task BroadcastAnnouncementAndBoardAsync(string branchCode, VoiceAnnouncement announcement, CancellationToken ct)
    {
        try
        {
            await _hub.Clients.All.SendAsync("VoiceAnnouncementEnqueued", new TvMonitorAnnouncementDto
            {
                SequenceNo = announcement.SequenceNo,
                QueueNumber = announcement.QueueNumber,
                CounterNumber = announcement.CounterNumber,
                AnnouncementType = announcement.AnnouncementType.ToString(),
                SpokenText = announcement.SpokenText,
                CreatedOn = announcement.CreatedOn
            }, ct);
            await _hub.Clients.All.SendAsync("QueueBoardUpdated", new { branchCode, timestamp = LocalNow() }, ct);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "SignalR announcement broadcast skipped.");
        }
    }
}
