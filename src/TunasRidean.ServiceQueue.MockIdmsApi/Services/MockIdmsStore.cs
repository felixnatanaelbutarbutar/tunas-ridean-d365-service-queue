using System.Collections.Concurrent;
using TunasRidean.ServiceQueue.Domain.Contracts;
using TunasRidean.ServiceQueue.Domain.Enums;
using TunasRidean.ServiceQueue.Domain.Services;

namespace TunasRidean.ServiceQueue.MockIdmsApi.Services;

public class MockIdmsStore
{
    private readonly List<IdmsReservationDto> _reservations = new();
    private readonly Dictionary<string, IdmsVehicleWorkOrderDto> _vehicles = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, IdmsSyncedQueueRecord> _syncedQueues = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();
    private int _sqCounter = 1000;

    /// <summary>
    /// Simulates IDMS downtime/timeout for Edge Case E7 testing.
    /// </summary>
    public bool SimulateOutage { get; set; }

    public MockIdmsStore()
    {
        SeedRealisticTunasRideanData();
    }

    private void SeedRealisticTunasRideanData()
    {
        var nowWib = DateTime.UtcNow.AddHours(7);
        var today = nowWib.Date;

        _reservations.AddRange(new[]
        {
            // Standard Booking Today (Retail)
            new IdmsReservationDto
            {
                ReservationNo = "RSV-2026-00101",
                PlateNumber = "B 1234 XYZ",
                ScheduledArrivalDateAndTime = today.AddHours(nowWib.Hour).AddMinutes(15),
                CustomerName = "Budi Santoso",
                CustomerPhone = "0812-8801-1234",
                CustomerType = CustomerType.Retail,
                VehicleModel = "Toyota Avanza 1.5 G CVT",
                VehicleColor = "Silver Metallic",
                Vin = "MHKM5FA3JPK012345",
                ServiceType = "Servis Berkala 20.000 KM",
                Status = "Confirmed"
            },
            // E11: Duplicate bookings same day -> system picks closest to current time
            new IdmsReservationDto
            {
                ReservationNo = "RSV-2026-00102A",
                PlateNumber = "B 8888 TRN",
                ScheduledArrivalDateAndTime = today.AddHours(8),
                CustomerName = "Siti Rahmawati",
                CustomerPhone = "0811-9920-8888",
                CustomerType = CustomerType.Retail,
                VehicleModel = "Toyota Kijang Innova Zenix Hybrid",
                VehicleColor = "Attitude Black",
                Vin = "MHFAA8EM0P0088888",
                ServiceType = "Servis Berkala 10.000 KM (Slot Pagi)",
                Status = "Confirmed"
            },
            new IdmsReservationDto
            {
                ReservationNo = "RSV-2026-00102B",
                PlateNumber = "B 8888 TRN",
                ScheduledArrivalDateAndTime = nowWib.AddMinutes(10),
                CustomerName = "Siti Rahmawati",
                CustomerPhone = "0811-9920-8888",
                CustomerType = CustomerType.Retail,
                VehicleModel = "Toyota Kijang Innova Zenix Hybrid",
                VehicleColor = "Attitude Black",
                Vin = "MHFAA8EM0P0088888",
                ServiceType = "Servis Berkala 10.000 KM (Slot Terdekat)",
                Status = "Confirmed"
            },
            // E2: Booking +2 days from today (matches tolerance >= 2 or 0)
            new IdmsReservationDto
            {
                ReservationNo = "RSV-2026-00103",
                PlateNumber = "B 5678 E2T",
                ScheduledArrivalDateAndTime = today.AddDays(2).AddHours(10),
                CustomerName = "Andi Wijaya",
                CustomerPhone = "0813-7745-5678",
                CustomerType = CustomerType.Retail,
                VehicleModel = "Toyota Fortuner 2.8 GR Sport",
                VehicleColor = "Platinum White Pearl",
                Vin = "MHFGB8GS4P0056789",
                ServiceType = "Servis Berkala 40.000 KM",
                Status = "Confirmed"
            },
            // E2: Booking +14 days (matches ONLY when tolerance = 0 unlimited)
            new IdmsReservationDto
            {
                ReservationNo = "RSV-2026-00104",
                PlateNumber = "B 9012 FAR",
                ScheduledArrivalDateAndTime = today.AddDays(14).AddHours(11),
                CustomerName = "Dewi Lestari",
                CustomerPhone = "0815-1100-9012",
                CustomerType = CustomerType.Retail,
                VehicleModel = "Toyota Yaris Cross S HV",
                VehicleColor = "Dark Red Mica",
                Vin = "MHFY2AB31P0090123",
                ServiceType = "General Check Up",
                Status = "Confirmed"
            },
            // Fleet Customer Booking Today (Gate Out allowed without payment per Note #6)
            new IdmsReservationDto
            {
                ReservationNo = "RSV-2026-00105",
                PlateNumber = "B 7777 FLT",
                ScheduledArrivalDateAndTime = nowWib.AddMinutes(20),
                CustomerName = "PT Tunas Rent Fleet Corp",
                CustomerPhone = "021-7290-7777",
                CustomerType = CustomerType.Fleet,
                VehicleModel = "Toyota Calya 1.2 G (Fleet)",
                VehicleColor = "White",
                Vin = "MHKA6GJ6JPK077777",
                ServiceType = "Perawatan Fleet Kontrak",
                Status = "Confirmed"
            },
            // Another Booking Today
            new IdmsReservationDto
            {
                ReservationNo = "RSV-2026-00106",
                PlateNumber = "B 4321 TUN",
                ScheduledArrivalDateAndTime = nowWib.AddMinutes(30),
                CustomerName = "Rina Kusuma",
                CustomerPhone = "0818-2233-4321",
                CustomerType = CustomerType.Retail,
                VehicleModel = "Toyota Raize 1.0T GR Sport",
                VehicleColor = "Two Tone Red Black",
                Vin = "MHKA4DA5JPK043210",
                ServiceType = "Ganti Oli & Spooring",
                Status = "Confirmed"
            }
        });

        // Vehicle Information & Last PKB Work Orders (for Non-Booking customers & Gate Out checks)
        var seededVehicles = new[]
        {
            new IdmsVehicleWorkOrderDto
            {
                PlateNumber = "B 2468 NBK",
                Vin = "MHKV5EA2JPK024680",
                VehicleModel = "Toyota Rush 1.5 S GR Sport",
                VehicleColor = "Bronze Mica",
                CustomerName = "Hendra Gunawan",
                CustomerPhone = "0812-3344-2468",
                CustomerType = CustomerType.Retail,
                LastWorkOrderNo = "PKB-2026-08812",
                LastPkbDate = today.AddDays(-62),
                IsPaid = false
            },
            new IdmsVehicleWorkOrderDto
            {
                PlateNumber = "B 3344 FLX",
                Vin = "MHFHA8CD2P0033445",
                VehicleModel = "Toyota Hilux Double Cabin 4x4 (Fleet)",
                VehicleColor = "Super White",
                CustomerName = "PT Nusantara Logistics Fleet",
                CustomerPhone = "021-5512-3344",
                CustomerType = CustomerType.Fleet,
                LastWorkOrderNo = "PKB-2026-09102",
                LastPkbDate = today.AddDays(-25),
                IsPaid = false
            },
            new IdmsVehicleWorkOrderDto
            {
                PlateNumber = "B 6543 WOK",
                Vin = "MHKB3BA1JPK065432",
                VehicleModel = "Daihatsu Terios R Custom",
                VehicleColor = "Icy White",
                CustomerName = "Agus Pratama",
                CustomerPhone = "0817-6543-2100",
                CustomerType = CustomerType.Retail,
                LastWorkOrderNo = "PKB-2026-07944",
                LastPkbDate = today.AddDays(-95),
                IsPaid = false
            },
            new IdmsVehicleWorkOrderDto
            {
                PlateNumber = "B 7777 FLT",
                Vin = "MHKA6GJ6JPK077777",
                VehicleModel = "Toyota Calya 1.2 G (Fleet)",
                VehicleColor = "White",
                CustomerName = "PT Tunas Rent Fleet Corp",
                CustomerPhone = "021-7290-7777",
                CustomerType = CustomerType.Fleet,
                LastWorkOrderNo = "PKB-2026-09401",
                LastPkbDate = today.AddDays(-18),
                IsPaid = false
            },
            new IdmsVehicleWorkOrderDto
            {
                PlateNumber = "B 1234 XYZ",
                Vin = "MHKM5FA3JPK012345",
                VehicleModel = "Toyota Avanza 1.5 G CVT",
                VehicleColor = "Silver Metallic",
                CustomerName = "Budi Santoso",
                CustomerPhone = "0812-8801-1234",
                CustomerType = CustomerType.Retail,
                LastWorkOrderNo = "PKB-2026-08200",
                LastPkbDate = today.AddDays(-110),
                IsPaid = false
            }
        };

        foreach (var v in seededVehicles)
        {
            _vehicles[QueueBusinessRules.NormalizePlateKey(v.PlateNumber)] = v;
        }
    }

    public List<IdmsReservationDto> GetAllReservations()
    {
        lock (_lock) return _reservations.ToList();
    }

    public List<IdmsReservationDto> FindReservations(string plateNumber)
    {
        var key = QueueBusinessRules.NormalizePlateKey(plateNumber);
        lock (_lock)
        {
            return _reservations
                .Where(r => QueueBusinessRules.NormalizePlateKey(r.PlateNumber) == key)
                .ToList();
        }
    }

    public IdmsVehicleWorkOrderDto FindVehicleWorkOrder(string plateNumber)
    {
        var key = QueueBusinessRules.NormalizePlateKey(plateNumber);
        lock (_lock)
        {
            return _vehicles.TryGetValue(key, out var dto) ? dto : null;
        }
    }

    public IdmsGateStatusDto GetGateStatus(string plateNumber)
    {
        var key = QueueBusinessRules.NormalizePlateKey(plateNumber);
        lock (_lock)
        {
            if (_vehicles.TryGetValue(key, out var veh))
            {
                return new IdmsGateStatusDto
                {
                    Found = true,
                    PlateNumber = veh.PlateNumber,
                    WorkOrderNo = veh.LastWorkOrderNo,
                    CustomerName = veh.CustomerName,
                    CustomerType = veh.CustomerType,
                    IsPaid = veh.IsPaid
                };
            }

            var res = _reservations.FirstOrDefault(r => QueueBusinessRules.NormalizePlateKey(r.PlateNumber) == key);
            if (res != null)
            {
                return new IdmsGateStatusDto
                {
                    Found = true,
                    PlateNumber = res.PlateNumber,
                    WorkOrderNo = $"PKB-NEW-{res.ReservationNo}",
                    CustomerName = res.CustomerName,
                    CustomerType = res.CustomerType,
                    IsPaid = false
                };
            }

            return new IdmsGateStatusDto { Found = false, PlateNumber = plateNumber };
        }
    }

    public void MarkWorkOrderPaid(string plateNumber, bool isPaid)
    {
        var key = QueueBusinessRules.NormalizePlateKey(plateNumber);
        lock (_lock)
        {
            if (_vehicles.TryGetValue(key, out var veh))
            {
                veh.IsPaid = isPaid;
            }
        }
    }

    public IdmsServiceQueueSyncResponse UpsertServiceQueue(IdmsServiceQueueSyncRequest request)
    {
        var existing = _syncedQueues.TryGetValue(request.ExternalQueueId, out var prev) ? prev : null;
        var idmsId = existing?.IdmsServiceQueueId ?? $"IDMS-SQ-{Interlocked.Increment(ref _sqCounter)}";
        var woNo = request.WorkOrderNo;
        if (string.IsNullOrEmpty(woNo) && request.QueueStatus == "OnProgress")
        {
            woNo = $"PKB-{DateTime.UtcNow.AddHours(7):yyyyMMdd}-{_sqCounter}";
        }

        var record = new IdmsSyncedQueueRecord
        {
            IdmsServiceQueueId = idmsId,
            ExternalQueueId = request.ExternalQueueId,
            QueueNumber = request.QueueNumber,
            QueueType = request.QueueType,
            PlateNumber = request.PlateNumber,
            ServiceAdvisorCode = request.ServiceAdvisorCode,
            ServiceAdvisorName = request.ServiceAdvisorName,
            CounterNumber = request.CounterNumber,
            QueueStatus = request.QueueStatus,
            CallStatus = request.CallStatus,
            IsNewCustomer = request.IsNewCustomer,
            ReservationNo = request.ReservationNo,
            WorkOrderNo = woNo,
            CheckInTime = request.CheckInTime,
            LastSyncedAt = DateTime.UtcNow.AddHours(7)
        };

        _syncedQueues[request.ExternalQueueId] = record;

        return new IdmsServiceQueueSyncResponse
        {
            IdmsServiceQueueId = idmsId,
            WorkOrderNo = woNo,
            Status = "Synced",
            SyncedAt = record.LastSyncedAt
        };
    }

    public List<IdmsSyncedQueueRecord> GetSyncedQueues() =>
        _syncedQueues.Values.OrderByDescending(x => x.LastSyncedAt).ToList();
}

public class IdmsSyncedQueueRecord
{
    public string IdmsServiceQueueId { get; set; } = string.Empty;
    public string ExternalQueueId { get; set; } = string.Empty;
    public string QueueNumber { get; set; } = string.Empty;
    public string QueueType { get; set; } = string.Empty;
    public string PlateNumber { get; set; } = string.Empty;
    public string ServiceAdvisorCode { get; set; }
    public string ServiceAdvisorName { get; set; }
    public int? CounterNumber { get; set; }
    public string QueueStatus { get; set; } = string.Empty;
    public string CallStatus { get; set; } = string.Empty;
    public bool IsNewCustomer { get; set; }
    public string ReservationNo { get; set; }
    public string WorkOrderNo { get; set; }
    public DateTime CheckInTime { get; set; }
    public DateTime LastSyncedAt { get; set; }
}
