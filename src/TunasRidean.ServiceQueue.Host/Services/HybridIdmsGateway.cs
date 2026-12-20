using System.Net.Http.Json;
using TunasRidean.ServiceQueue.Domain.Contracts;
using TunasRidean.ServiceQueue.MockIdmsApi.Services;

namespace TunasRidean.ServiceQueue.Host.Services;

public interface IIdmsGateway
{
    Task<List<IdmsReservationDto>> GetReservationsAsync(string plateNumber, CancellationToken ct = default);
    Task<IdmsVehicleWorkOrderDto> GetVehicleWorkOrderAsync(string plateNumber, CancellationToken ct = default);
    Task<IdmsGateStatusDto> GetGateStatusAsync(string plateNumber, CancellationToken ct = default);
    Task<IdmsServiceQueueSyncResponse> SyncServiceQueueAsync(IdmsServiceQueueSyncRequest request, CancellationToken ct = default);
    void MarkWorkOrderPaid(string plateNumber, bool isPaid);
    bool IsSimulatedDown { get; set; }
    List<IdmsSyncedQueueRecord> GetSyncedQueues();
    List<IdmsReservationDto> GetAllSeededReservations();
}

/// <summary>
/// Supports both Embedded Mock IDMS (zero-config local demo) and External HTTP IDMS API (when Idms:BaseUrl is configured).
/// </summary>
public class HybridIdmsGateway : IIdmsGateway
{
    private readonly MockIdmsStore _embeddedStore;
    private readonly IHttpClientFactory _httpFactory;
    private readonly string _externalBaseUrl;

    public HybridIdmsGateway(MockIdmsStore embeddedStore, IHttpClientFactory httpFactory, IConfiguration config)
    {
        _embeddedStore = embeddedStore;
        _httpFactory = httpFactory;
        _externalBaseUrl = config["Idms:BaseUrl"];
    }

    public bool IsSimulatedDown
    {
        get => _embeddedStore.SimulateOutage;
        set => _embeddedStore.SimulateOutage = value;
    }

    public List<IdmsSyncedQueueRecord> GetSyncedQueues() => _embeddedStore.GetSyncedQueues();

    public List<IdmsReservationDto> GetAllSeededReservations() => _embeddedStore.GetAllReservations();

    public void MarkWorkOrderPaid(string plateNumber, bool isPaid) => _embeddedStore.MarkWorkOrderPaid(plateNumber, isPaid);

    public async Task<List<IdmsReservationDto>> GetReservationsAsync(string plateNumber, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(_externalBaseUrl))
        {
            var client = _httpFactory.CreateClient("IdmsClient");
            var res = await client.GetAsync($"{_externalBaseUrl.TrimEnd('/')}/api/idms/reservations?plateNumber={Uri.EscapeDataString(plateNumber)}", ct);
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadFromJsonAsync<List<IdmsReservationDto>>(cancellationToken: ct) ?? new();
        }

        if (_embeddedStore.SimulateOutage)
            throw new HttpRequestException("IDMS Reservation API timeout / 503 Service Unavailable (Simulated Outage E7).");

        return _embeddedStore.FindReservations(plateNumber);
    }

    public async Task<IdmsVehicleWorkOrderDto> GetVehicleWorkOrderAsync(string plateNumber, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(_externalBaseUrl))
        {
            var client = _httpFactory.CreateClient("IdmsClient");
            var res = await client.GetAsync($"{_externalBaseUrl.TrimEnd('/')}/api/idms/vehicles-wo?plateNumber={Uri.EscapeDataString(plateNumber)}", ct);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadFromJsonAsync<IdmsVehicleWorkOrderDto>(cancellationToken: ct);
        }

        if (_embeddedStore.SimulateOutage)
            throw new HttpRequestException("IDMS Vehicle/WO API timeout / 503 Service Unavailable (Simulated Outage E7).");

        return _embeddedStore.FindVehicleWorkOrder(plateNumber);
    }

    public async Task<IdmsGateStatusDto> GetGateStatusAsync(string plateNumber, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(_externalBaseUrl))
        {
            var client = _httpFactory.CreateClient("IdmsClient");
            var res = await client.GetAsync($"{_externalBaseUrl.TrimEnd('/')}/api/idms/workorders/gate-status?plateNumber={Uri.EscapeDataString(plateNumber)}", ct);
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadFromJsonAsync<IdmsGateStatusDto>(cancellationToken: ct);
        }

        if (_embeddedStore.SimulateOutage)
            throw new HttpRequestException("IDMS Gate Status API timeout / 503 Service Unavailable.");

        return _embeddedStore.GetGateStatus(plateNumber);
    }

    public async Task<IdmsServiceQueueSyncResponse> SyncServiceQueueAsync(IdmsServiceQueueSyncRequest request, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(_externalBaseUrl))
        {
            var client = _httpFactory.CreateClient("IdmsClient");
            var res = await client.PostAsJsonAsync($"{_externalBaseUrl.TrimEnd('/')}/api/idms/service-queues", request, ct);
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadFromJsonAsync<IdmsServiceQueueSyncResponse>(cancellationToken: ct);
        }

        if (_embeddedStore.SimulateOutage)
            throw new HttpRequestException("IDMS Service Queue API timeout / 503 Service Unavailable (Simulated Outage E7).");

        return _embeddedStore.UpsertServiceQueue(request);
    }
}
