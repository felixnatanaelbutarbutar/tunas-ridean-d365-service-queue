using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TunasRidean.ServiceQueue.Domain.Entities;
using TunasRidean.ServiceQueue.Domain.Enums;
using TunasRidean.ServiceQueue.Host.Data;
using TunasRidean.ServiceQueue.Host.Services;

namespace TunasRidean.ServiceQueue.Host.Controllers;

[ApiController]
public class ServiceQueueController : ControllerBase
{
    private readonly ServiceQueueManager _manager;
    private readonly ServiceQueueDbContext _db;
    private readonly IIdmsGateway _idms;

    public ServiceQueueController(ServiceQueueManager manager, ServiceQueueDbContext db, IIdmsGateway idms)
    {
        _manager = manager;
        _db = db;
        _idms = idms;
    }

    // ==================== System Health & Observability ====================

    [HttpGet("health")]
    public async Task<IActionResult> GetHealth(CancellationToken ct)
    {
        var dbOk = await _db.Database.CanConnectAsync(ct);
        var localNow = _manager.LocalNow();
        var today = localNow.Date;
        var pendingSync = dbOk ? await _db.ServiceQueues.CountAsync(q => q.IdmsSyncStatus != IdmsSyncStatus.Synced, ct) : 0;
        var todayTotal = dbOk ? await _db.ServiceQueues.CountAsync(q => q.QueueDate == today, ct) : 0;
        var idmsDown = _idms.IsSimulatedDown;

        var status = !dbOk ? "Unhealthy" : (idmsDown ? "Degraded" : "Healthy");
        var payload = new
        {
            status,
            service = "TunasRidean.ServiceQueue.Host",
            version = "1.0.0",
            correlationId = HttpContext.TraceIdentifier,
            serverLocalTimeWib = localNow,
            checks = new
            {
                database = dbOk ? "Healthy" : "Unhealthy",
                idms = idmsDown ? "Degraded (Simulated Outage E7 - Local Fallback Active)" : "Healthy",
                pendingIdmsSyncCount = pendingSync,
                todayQueueCount = todayTotal
            }
        };

        return dbOk ? Ok(payload) : StatusCode(503, payload);
    }

    // ==================== D365 Custom API Equivalents ====================

    [HttpPost("api/d365/tr_CheckInVehicle")]
    public async Task<IActionResult> CheckIn([FromBody] CheckInRequest req, CancellationToken ct)
    {
        try
        {
            var result = await _manager.CheckInAsync(req.PlateNumber, req.BranchCode ?? "TR-JKT01", req.ActorName ?? "Security", null, ct);
            return Ok(result);
        }
        catch (ServiceQueueException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode, existingQueueNumber = ex.ExistingQueueNumber });
        }
    }

    [HttpPost("api/d365/tr_CallNextQueue")]
    public async Task<IActionResult> CallNext([FromBody] CallNextRequest req, CancellationToken ct)
    {
        try
        {
            var (queue, announcement) = await _manager.CallNextAsync(req.ServiceAdvisorId, req.ServiceQueueId, ct);
            return Ok(new { queue, announcement });
        }
        catch (ServiceQueueException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode });
        }
    }

    [HttpPost("api/d365/tr_GateOutVehicle")]
    public async Task<IActionResult> GateOut([FromBody] GateOutRequest req, CancellationToken ct)
    {
        try
        {
            var (queue, message) = await _manager.GateOutAsync(req.QrCode, req.PlateNumber, req.ActorName ?? "Security Gate Out", ct);
            return Ok(new { allowed = true, queueNumber = queue.QueueNumber, customerType = queue.CustomerType.ToString(), message, queue });
        }
        catch (ServiceQueueException ex)
        {
            return StatusCode(ex.StatusCode, new { allowed = false, error = ex.Message, code = ex.ErrorCode });
        }
    }

    // ==================== Queue Queries & Operational Actions ====================

    [HttpGet("api/queues")]
    public async Task<IActionResult> GetTodayQueues([FromQuery] string branchCode = "TR-JKT01", [FromQuery] DateTime? date = null, CancellationToken ct = default)
    {
        var branch = await _manager.GetBranchAsync(branchCode, ct);
        var targetDate = (date ?? _manager.LocalNow()).Date;
        var list = await _db.ServiceQueues
            .Where(q => q.BranchId == branch.Id && q.QueueDate == targetDate)
            .OrderBy(q => q.QueueType == QueueType.Booking ? 0 : 1)
            .ThenBy(q => q.CheckInTime)
            .ToListAsync(ct);
        return Ok(list);
    }

    [HttpPatch("api/queues/{id:guid}/plate")]
    public async Task<IActionResult> EditPlate(Guid id, [FromBody] EditPlateRequest req, CancellationToken ct)
    {
        try
        {
            var updated = await _manager.EditPlateAsync(id, req.NewPlateNumber, req.ActorName ?? "Security", ct);
            return Ok(updated);
        }
        catch (ServiceQueueException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode, existingQueueNumber = ex.ExistingQueueNumber });
        }
    }

    [HttpPost("api/queues/{id:guid}/actions/recall")]
    public async Task<IActionResult> Recall(Guid id, [FromBody] SaActionRequest req, CancellationToken ct)
    {
        try
        {
            var (queue, announcement) = await _manager.RecallAsync(id, req.ServiceAdvisorId, ct);
            return Ok(new { queue, announcement });
        }
        catch (ServiceQueueException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode }); }
    }

    [HttpPost("api/queues/{id:guid}/actions/absent")]
    public async Task<IActionResult> MarkAbsent(Guid id, [FromBody] ActorActionRequest req, CancellationToken ct)
    {
        try { return Ok(await _manager.MarkAbsentAsync(id, req?.ActorName ?? "SA", ct)); }
        catch (ServiceQueueException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode }); }
    }

    [HttpPost("api/queues/{id:guid}/actions/start")]
    public async Task<IActionResult> StartService(Guid id, [FromBody] OptionalSaActionRequest req, CancellationToken ct)
    {
        try { return Ok(await _manager.StartServiceAsync(id, req?.ServiceAdvisorId, ct)); }
        catch (ServiceQueueException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode }); }
    }

    [HttpPost("api/queues/{id:guid}/actions/complete-customer")]
    public async Task<IActionResult> CompleteCustomer(Guid id, [FromBody] CompleteCustomerRequest req, CancellationToken ct)
    {
        try
        {
            var updated = await _manager.CompleteNewCustomerAsync(
                id, req.CustomerName, req.CustomerPhone, req.VehicleModel, req.VehicleColor, req.CustomerType, req.ActorName ?? "SA", ct);
            return Ok(updated);
        }
        catch (ServiceQueueException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode }); }
    }

    [HttpPost("api/queues/{id:guid}/actions/finish")]
    public async Task<IActionResult> FinishService(Guid id, [FromBody] ActorActionRequest req, CancellationToken ct)
    {
        try { return Ok(await _manager.FinishServiceAsync(id, req?.ActorName ?? "SA", ct)); }
        catch (ServiceQueueException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode }); }
    }

    [HttpPost("api/queues/{id:guid}/actions/counter-call")]
    public async Task<IActionResult> CounterCall(Guid id, [FromBody] ActorActionRequest req, CancellationToken ct)
    {
        try
        {
            var (queue, announcement) = await _manager.CounterCallPaymentAsync(id, req?.ActorName ?? "SA", ct);
            return Ok(new { queue, announcement });
        }
        catch (ServiceQueueException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode }); }
    }

    [HttpPost("api/queues/{id:guid}/actions/mark-paid")]
    public async Task<IActionResult> MarkPaid(Guid id, [FromBody] ActorActionRequest req, CancellationToken ct)
    {
        try { return Ok(await _manager.MarkPaidAndGenerateQrAsync(id, req?.ActorName ?? "Kasir/SA", ct)); }
        catch (ServiceQueueException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode }); }
    }

    [HttpPost("api/queues/{id:guid}/actions/transfer")]
    public async Task<IActionResult> TransferSa(Guid id, [FromBody] TransferSaRequest req, CancellationToken ct)
    {
        try { return Ok(await _manager.TransferServiceAdvisorAsync(id, req.TargetServiceAdvisorId, req.ActorName ?? "SA", req.Reason, ct)); }
        catch (ServiceQueueException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode }); }
    }

    [HttpPost("api/queues/{id:guid}/actions/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelQueueRequest req, CancellationToken ct)
    {
        try { return Ok(await _manager.CancelQueueAsync(id, req?.ActorName ?? "SA", req?.Reason, ct)); }
        catch (ServiceQueueException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode }); }
    }

    // ==================== Public TV Monitor (Strictly PII-Free) ====================

    [HttpGet("api/tv/state")]
    public async Task<IActionResult> GetTvState([FromQuery] string branchCode = "TR-JKT01", [FromQuery] long sinceSeq = 0, CancellationToken ct = default)
    {
        try { return Ok(await _manager.GetTvMonitorStateAsync(branchCode, sinceSeq, ct)); }
        catch (ServiceQueueException ex) { return StatusCode(ex.StatusCode, new { error = ex.Message, code = ex.ErrorCode }); }
    }

    // ==================== Admin, Master Data, Audit, KPI & Jobs ====================

    [HttpGet("api/admin/config")]
    public async Task<IActionResult> GetConfig([FromQuery] string branchCode = "TR-JKT01", CancellationToken ct = default)
        => Ok(await _manager.GetBranchAsync(branchCode, ct));

    [HttpPut("api/admin/config")]
    public async Task<IActionResult> UpdateConfig([FromBody] BranchConfig updated, CancellationToken ct)
    {
        if (updated.BookingToleranceDays < 0 || updated.BookingToleranceDays > 7)
            return BadRequest(new { error = "Toleransi booking harus antara 0 (tanpa batas) sampai 7 hari." });
        if (!TimeSpan.TryParse(updated.ClosingTime, out _))
            return BadRequest(new { error = "Format jam tutup harus HH:mm (contoh 17:00)." });
        if (updated.VoiceRate < 0.5 || updated.VoiceRate > 1.5)
            return BadRequest(new { error = "Kecepatan suara TTS harus antara 0.5 sampai 1.5." });

        var branch = await _manager.GetBranchAsync(updated.BranchCode, ct);
        branch.Name = updated.Name;
        branch.ClosingTime = updated.ClosingTime;
        branch.BookingToleranceDays = updated.BookingToleranceDays;
        branch.MonitorCount = Math.Max(1, updated.MonitorCount);
        branch.VoiceLanguage = string.IsNullOrWhiteSpace(updated.VoiceLanguage) ? "id-ID" : updated.VoiceLanguage;
        branch.VoiceRate = updated.VoiceRate;
        branch.VoicePitch = updated.VoicePitch;
        if (!string.IsNullOrWhiteSpace(updated.CallVoiceTemplate)) branch.CallVoiceTemplate = updated.CallVoiceTemplate;
        if (!string.IsNullOrWhiteSpace(updated.PaymentVoiceTemplate)) branch.PaymentVoiceTemplate = updated.PaymentVoiceTemplate;

        await _db.SaveChangesAsync(ct);
        return Ok(branch);
    }

    [HttpGet("api/admin/advisors")]
    public async Task<IActionResult> GetAdvisors([FromQuery] string branchCode = "TR-JKT01", CancellationToken ct = default)
    {
        var branch = await _manager.GetBranchAsync(branchCode, ct);
        var list = await _db.ServiceAdvisors.Where(a => a.BranchId == branch.Id).OrderBy(a => a.CounterNumber).ToListAsync(ct);
        return Ok(list);
    }

    [HttpPost("api/admin/advisors")]
    public async Task<IActionResult> UpsertAdvisor([FromBody] ServiceAdvisor dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.SaCode) || dto.CounterNumber < 1)
            return BadRequest(new { error = "Kode SA, Nama SA, dan Nomor Meja (>=1) wajib diisi." });

        var branch = await _manager.GetBranchAsync("TR-JKT01", ct);
        var existing = await _db.ServiceAdvisors.FirstOrDefaultAsync(a => a.Id == dto.Id || (a.BranchId == branch.Id && a.SaCode == dto.SaCode), ct);
        if (existing == null)
        {
            dto.Id = Guid.NewGuid();
            dto.BranchId = branch.Id;
            _db.ServiceAdvisors.Add(dto);
            await _db.SaveChangesAsync(ct);
            return Ok(dto);
        }

        existing.Name = dto.Name.Trim();
        existing.Email = dto.Email?.Trim();
        existing.CounterNumber = dto.CounterNumber;
        existing.IsBookingOnly = dto.IsBookingOnly;
        existing.IsActive = dto.IsActive;
        await _db.SaveChangesAsync(ct);
        return Ok(existing);
    }

    [HttpGet("api/admin/kpi")]
    public async Task<IActionResult> GetKpi([FromQuery] string branchCode = "TR-JKT01", [FromQuery] DateTime? date = null, CancellationToken ct = default)
        => Ok(await _manager.GetKpiReportAsync(branchCode, date, ct));

    [HttpGet("api/admin/audit-logs")]
    public async Task<IActionResult> GetAuditLogs([FromQuery] int take = 100, CancellationToken ct = default)
    {
        var logs = await _db.QueueAuditLogs.OrderByDescending(x => x.Timestamp).Take(Math.Clamp(take, 1, 500)).ToListAsync(ct);
        return Ok(logs);
    }

    [HttpPost("api/admin/jobs/run-noshow")]
    public async Task<IActionResult> TriggerNoShow([FromQuery] bool force = true, CancellationToken ct = default)
    {
        var count = await _manager.RunClosingTimeNoShowJobAsync(force, null, ct);
        return Ok(new { job = "ClosingTimeNoShowJob", affectedCount = count, message = $"{count} antrian Tidak Hadir/Dipanggil ditutup menjadi No Show (E5)." });
    }

    [HttpPost("api/admin/jobs/run-daily-reset")]
    public async Task<IActionResult> TriggerDailyReset([FromQuery] bool includeToday = true, CancellationToken ct = default)
    {
        var count = await _manager.RunDailyResetJobAsync(includeToday, null, ct);
        return Ok(new { job = "DailyQueueResetJob", affectedCount = count, message = $"{count} antrian menunggu ditutup sebagai Cancelled / Tidak Terlayani (E9)." });
    }

    [HttpPost("api/admin/jobs/run-idms-retry")]
    public async Task<IActionResult> TriggerIdmsRetry(CancellationToken ct = default)
    {
        var count = await _manager.RunIdmsRetrySyncJobAsync(ct);
        return Ok(new { job = "IdmsRetrySyncJob", syncedCount = count, message = $"{count} antrian PendingSync berhasil disinkronkan ke IDMS (E7)." });
    }

    // ==================== Embedded Mock IDMS Inspector Endpoints ====================

    [HttpGet("api/admin/idms/overview")]
    public IActionResult GetIdmsOverview() => Ok(new
    {
        isSimulatedDown = _idms.IsSimulatedDown,
        seededReservations = _idms.GetAllSeededReservations(),
        syncedServiceQueues = _idms.GetSyncedQueues()
    });

    [HttpPost("api/admin/idms/simulate-outage")]
    public IActionResult ToggleIdmsOutage([FromQuery] bool isDown)
    {
        _idms.IsSimulatedDown = isDown;
        return Ok(new
        {
            isSimulatedDown = _idms.IsSimulatedDown,
            message = isDown
                ? "Simulasi IDMS DOWN aktif (E7): Check-in akan tetap dibuat lokal sebagai Belum Terverifikasi & PendingSync."
                : "Simulasi IDMS ONLINE kembali: Jalankan retry atau tunggu 15 detik untuk sinkronisasi otomatis."
        });
    }
}

public record CheckInRequest(string PlateNumber, string BranchCode = "TR-JKT01", string ActorName = "Security");
public record CallNextRequest(Guid ServiceAdvisorId, Guid? ServiceQueueId = null);
public record GateOutRequest(string QrCode = null, string PlateNumber = null, string ActorName = "Security Gate Out");
public record EditPlateRequest(string NewPlateNumber, string ActorName = "Security");
public record SaActionRequest(Guid ServiceAdvisorId);
public record OptionalSaActionRequest(Guid? ServiceAdvisorId = null);
public record ActorActionRequest(string ActorName = "SA");
public record CompleteCustomerRequest(string CustomerName, string CustomerPhone, string VehicleModel, string VehicleColor, CustomerType CustomerType = CustomerType.Retail, string ActorName = "SA");
public record TransferSaRequest(Guid TargetServiceAdvisorId, string ActorName = "SA", string Reason = null);
public record CancelQueueRequest(string ActorName = "SA", string Reason = null);
