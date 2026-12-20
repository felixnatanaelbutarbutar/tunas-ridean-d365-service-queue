using System;

namespace TunasRidean.ServiceQueue.Domain.Enums
{
    /// <summary>
    /// Dataverse OptionSet: tr_queuetype
    /// </summary>
    public enum QueueType
    {
        Booking = 100000000,
        NonBooking = 100000001
    }

    /// <summary>
    /// Dataverse OptionSet: tr_queuestatus
    /// Lifecycle: CheckIn -> OnProgress -> Finish -> GateOut (or NoShow / Cancelled)
    /// </summary>
    public enum QueueStatus
    {
        CheckIn = 100000000,
        OnProgress = 100000001,
        Finish = 100000002,
        GateOut = 100000003,
        NoShow = 100000004,
        Cancelled = 100000005
    }

    /// <summary>
    /// Dataverse OptionSet: tr_callstatus
    /// Detailed sub-status for SA calling, absent recall, payment counter call, and gate readiness.
    /// </summary>
    public enum CallStatus
    {
        Waiting = 100000000,
        Calling = 100000001,
        Absent = 100000002,
        Serving = 100000003,
        PaymentCall = 100000004,
        ReadyForGateOut = 100000005,
        Completed = 100000006
    }

    /// <summary>
    /// Dataverse OptionSet: tr_customertype
    /// Determines Gate Out policy: Fleet may exit without settlement; Retail must be paid with QR gate pass.
    /// </summary>
    public enum CustomerType
    {
        Retail = 100000000,
        Fleet = 100000001
    }

    /// <summary>
    /// Dataverse OptionSet: tr_idmssyncstatus
    /// Tracks synchronization to IDMS Service Queue (supports E7 resilience & automatic retry).
    /// </summary>
    public enum IdmsSyncStatus
    {
        Synced = 100000000,
        PendingSync = 100000001,
        Failed = 100000002
    }

    /// <summary>
    /// Dataverse OptionSet: tr_announcementtype
    /// </summary>
    public enum AnnouncementType
    {
        ServiceAdvisorCall = 100000000,
        PaymentCounterCall = 100000001
    }
}
