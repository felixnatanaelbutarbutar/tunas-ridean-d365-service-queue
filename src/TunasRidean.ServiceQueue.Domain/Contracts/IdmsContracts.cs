using System;
using TunasRidean.ServiceQueue.Domain.Enums;

namespace TunasRidean.ServiceQueue.Domain.Contracts
{
    public class IdmsReservationDto
    {
        public string ReservationNo { get; set; } = string.Empty;
        public string PlateNumber { get; set; } = string.Empty;
        public DateTime ScheduledArrivalDateAndTime { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public CustomerType CustomerType { get; set; } = CustomerType.Retail;
        public string VehicleModel { get; set; } = string.Empty;
        public string VehicleColor { get; set; } = string.Empty;
        public string Vin { get; set; } = string.Empty;
        public string ServiceType { get; set; } = string.Empty;
        public string Status { get; set; } = "Confirmed";
    }

    public class IdmsVehicleWorkOrderDto
    {
        public string PlateNumber { get; set; } = string.Empty;
        public string Vin { get; set; } = string.Empty;
        public string VehicleModel { get; set; } = string.Empty;
        public string VehicleColor { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public CustomerType CustomerType { get; set; } = CustomerType.Retail;
        public string LastWorkOrderNo { get; set; } = string.Empty;
        public DateTime? LastPkbDate { get; set; }
        public bool IsPaid { get; set; }
    }

    public class IdmsGateStatusDto
    {
        public string PlateNumber { get; set; } = string.Empty;
        public string WorkOrderNo { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public CustomerType CustomerType { get; set; } = CustomerType.Retail;
        public bool IsPaid { get; set; }
        public bool Found { get; set; }
    }

    public class IdmsServiceQueueSyncRequest
    {
        public string ExternalQueueId { get; set; } = string.Empty;
        public string QueueNumber { get; set; } = string.Empty;
        public string QueueType { get; set; } = string.Empty;
        public string PlateNumber { get; set; } = string.Empty;
        public DateTime CheckInTime { get; set; }
        public string ServiceAdvisorCode { get; set; }
        public string ServiceAdvisorName { get; set; }
        public int? CounterNumber { get; set; }
        public string QueueStatus { get; set; } = string.Empty;
        public string CallStatus { get; set; } = string.Empty;
        public bool IsNewCustomer { get; set; }
        public string ReservationNo { get; set; }
        public string WorkOrderNo { get; set; }
    }

    public class IdmsServiceQueueSyncResponse
    {
        public string IdmsServiceQueueId { get; set; } = string.Empty;
        public string WorkOrderNo { get; set; }
        public string Status { get; set; } = "Accepted";
        public DateTime SyncedAt { get; set; } = DateTime.UtcNow;
    }

    public class KpiSummaryDto
    {
        public DateTime Date { get; set; }
        public int TotalQueues { get; set; }
        public int BookingCount { get; set; }
        public int NonBookingCount { get; set; }
        public int WaitingCount { get; set; }
        public int OnProgressCount { get; set; }
        public int FinishCount { get; set; }
        public int GateOutCount { get; set; }
        public int NoShowCount { get; set; }
        public int CancelledCount { get; set; }
        public int NewCustomerCount { get; set; }
        public int PendingIdmsSyncCount { get; set; }
        public double AverageWaitTimeMinutes { get; set; }
        public double AverageServiceDurationMinutes { get; set; }
        public SaKpiItemDto[] PerServiceAdvisor { get; set; } = Array.Empty<SaKpiItemDto>();
    }

    public class SaKpiItemDto
    {
        public Guid ServiceAdvisorId { get; set; }
        public string SaCode { get; set; } = string.Empty;
        public string ServiceAdvisorName { get; set; } = string.Empty;
        public int CounterNumber { get; set; }
        public bool IsBookingOnly { get; set; }
        public int TotalHandled { get; set; }
        public int BookingHandled { get; set; }
        public int NonBookingHandled { get; set; }
        public int CompletedCount { get; set; }
        public int NoShowCount { get; set; }
        public double AverageWaitTimeMinutes { get; set; }
        public double AverageServiceDurationMinutes { get; set; }
    }
}
