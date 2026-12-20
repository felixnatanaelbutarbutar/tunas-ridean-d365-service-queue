using Microsoft.AspNetCore.Mvc;
using TunasRidean.ServiceQueue.Domain.Contracts;
using TunasRidean.ServiceQueue.MockIdmsApi.Services;

namespace TunasRidean.ServiceQueue.MockIdmsApi.Controllers;

[ApiController]
[Route("api/idms")]
public class IdmsController : ControllerBase
{
    private readonly MockIdmsStore _store;

    public IdmsController(MockIdmsStore store)
    {
        _store = store;
    }

    [HttpGet("status")]
    public IActionResult GetStatus() => Ok(new
    {
        service = "Tunas Ridean Mock IDMS API",
        isDown = _store.SimulateOutage,
        reservationCount = _store.GetAllReservations().Count,
        syncedQueueCount = _store.GetSyncedQueues().Count
    });

    [HttpPost("simulate-outage")]
    public IActionResult SetSimulateOutage([FromQuery] bool isDown)
    {
        _store.SimulateOutage = isDown;
        return Ok(new
        {
            isDown = _store.SimulateOutage,
            message = isDown
                ? "Simulasi IDMS DOWN aktif (Edge Case E7: check-in akan tetap dibuat lokal sebagai Belum Terverifikasi & PendingSync)."
                : "Simulasi IDMS ONLINE kembali. Antrian PendingSync akan tersinkronisasi ulang."
        });
    }

    [HttpGet("reservations")]
    public IActionResult GetReservations([FromQuery] string plateNumber)
    {
        if (_store.SimulateOutage)
            return StatusCode(503, new { error = "IDMS Reservation Service Unavailable (Simulated Outage E7)" });

        if (string.IsNullOrWhiteSpace(plateNumber))
            return Ok(_store.GetAllReservations());

        return Ok(_store.FindReservations(plateNumber));
    }

    [HttpGet("vehicles-wo")]
    public IActionResult GetVehicleWorkOrder([FromQuery] string plateNumber)
    {
        if (_store.SimulateOutage)
            return StatusCode(503, new { error = "IDMS Vehicle/WO Service Unavailable (Simulated Outage E7)" });

        if (string.IsNullOrWhiteSpace(plateNumber))
            return BadRequest(new { error = "plateNumber wajib diisi." });

        var result = _store.FindVehicleWorkOrder(plateNumber);
        if (result == null)
            return NotFound(new { message = "Vehicle Information / Work Order tidak ditemukan di IDMS." });

        return Ok(result);
    }

    [HttpGet("workorders/gate-status")]
    public IActionResult GetGateStatus([FromQuery] string plateNumber)
    {
        if (_store.SimulateOutage)
            return StatusCode(503, new { error = "IDMS PKB Gate Status Service Unavailable (Simulated Outage E7)" });

        if (string.IsNullOrWhiteSpace(plateNumber))
            return BadRequest(new { error = "plateNumber wajib diisi." });

        return Ok(_store.GetGateStatus(plateNumber));
    }

    [HttpPost("service-queues")]
    public IActionResult SyncServiceQueue([FromBody] IdmsServiceQueueSyncRequest request)
    {
        if (_store.SimulateOutage)
            return StatusCode(503, new { error = "IDMS Service Queue API Unavailable (Simulated Outage E7)" });

        var response = _store.UpsertServiceQueue(request);
        return Ok(response);
    }

    [HttpGet("service-queues")]
    public IActionResult GetSyncedServiceQueues() => Ok(_store.GetSyncedQueues());
}
