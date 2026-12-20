namespace TunasRidean.ServiceQueue.Plugins.Schema
{
    /// <summary>
    /// Dataverse logical entity, attribute, and Custom API names (Publisher Prefix: tr_).
    /// </summary>
    public static class DataverseSchema
    {
        public static class CustomApis
        {
            public const string CheckInVehicle = "tr_CheckInVehicle";
            public const string CallNextQueue = "tr_CallNextQueue";
            public const string GateOutVehicle = "tr_GateOutVehicle";
        }

        public static class Branch
        {
            public const string LogicalName = "tr_branch";
            public const string Id = "tr_branchid";
            public const string Code = "tr_branchcode";
            public const string Name = "tr_name";
            public const string ClosingTime = "tr_closingtime";
            public const string BookingToleranceDays = "tr_bookingtolerancedays";
            public const string VoiceLang = "tr_voicelang";
            public const string VoiceRate = "tr_voicerate";
            public const string CallTemplate = "tr_calltemplate";
            public const string PaymentCallTemplate = "tr_paymentcalltemplate";
            public const string IsActive = "tr_isactive";
        }

        public static class ServiceAdvisor
        {
            public const string LogicalName = "tr_serviceadvisor";
            public const string Id = "tr_serviceadvisorid";
            public const string BranchId = "tr_branchid";
            public const string SystemUserId = "tr_systemuserid";
            public const string SaCode = "tr_sacode";
            public const string Name = "tr_name";
            public const string CounterNumber = "tr_counternumber";
            public const string IsBookingOnly = "tr_isbookingonly";
            public const string IsActive = "tr_isactive";
        }

        public static class QueueCounter
        {
            public const string LogicalName = "tr_queuecounter";
            public const string Id = "tr_queuecounterid";
            public const string BranchId = "tr_branchid";
            public const string QueueDate = "tr_queuedate";
            public const string QueueType = "tr_queuetype";
            public const string LastSequence = "tr_lastsequence";
        }

        public static class ServiceQueue
        {
            public const string LogicalName = "tr_servicequeue";
            public const string Id = "tr_servicequeueid";
            public const string BranchId = "tr_branchid";
            public const string ServiceAdvisorId = "tr_serviceadvisorid";
            public const string QueueDate = "tr_queuedate";
            public const string SequenceNumber = "tr_sequencenumber";
            public const string QueueNumber = "tr_queuenumber";
            public const string QueueType = "tr_queuetype";
            public const string QueueStatus = "tr_queuestatus";
            public const string CallStatus = "tr_callstatus";
            public const string PlateNumber = "tr_platenumber";
            public const string NormalizedPlate = "tr_normalizedplate";
            public const string IsNewCustomer = "tr_isnewcustomer";
            public const string IsUnverified = "tr_isunverified";
            public const string CustomerType = "tr_customertype";
            public const string CustomerName = "tr_customername";
            public const string CustomerPhone = "tr_customerphone";
            public const string VehicleModel = "tr_vehiclemodel";
            public const string VehicleColor = "tr_vehiclecolor";
            public const string Vin = "tr_vin";
            public const string IdmsReservationNo = "tr_idmsreservationno";
            public const string ScheduledArrival = "tr_scheduledarrival";
            public const string IdmsWorkOrderNo = "tr_idmsworkorderno";
            public const string LastPkbDate = "tr_lastpkbdate";
            public const string IdmsServiceQueueId = "tr_idmsservicequeueid";
            public const string IdmsSyncStatus = "tr_idmssyncstatus";
            public const string IdmsSyncError = "tr_idmssyncerror";
            public const string IsPaid = "tr_ispaid";
            public const string GatePassQrCode = "tr_gatepassqrcode";
            public const string CheckInTime = "tr_checkintime";
            public const string CalledTime = "tr_calledtime";
            public const string ServiceStartTime = "tr_servicestarttime";
            public const string ServiceEndTime = "tr_serviceendtime";
            public const string PaymentCallTime = "tr_paymentcalltime";
            public const string GateOutTime = "tr_gateouttime";
            public const string RecallCount = "tr_recallcount";
            public const string WaitTimeMinutes = "tr_waittimeminutes";
            public const string ServiceDurationMinutes = "tr_servicedurationminutes";
            public const string Notes = "tr_notes";
        }

        public static class QueueAuditLog
        {
            public const string LogicalName = "tr_queueauditlog";
            public const string Id = "tr_queueauditlogid";
            public const string ServiceQueueId = "tr_servicequeueid";
            public const string QueueNumber = "tr_queuenumber";
            public const string Action = "tr_action";
            public const string OldValue = "tr_oldvalue";
            public const string NewValue = "tr_newvalue";
            public const string ActorName = "tr_actorname";
            public const string Notes = "tr_notes";
            public const string Timestamp = "tr_timestamp";
        }

        public static class VoiceAnnouncement
        {
            public const string LogicalName = "tr_voiceannouncement";
            public const string Id = "tr_voiceannouncementid";
            public const string BranchId = "tr_branchid";
            public const string ServiceQueueId = "tr_servicequeueid";
            public const string QueueNumber = "tr_queuenumber";
            public const string PlateNumber = "tr_platenumber";
            public const string CounterNumber = "tr_counternumber";
            public const string AnnouncementType = "tr_announcementtype";
            public const string SpokenText = "tr_spokentext";
        }
    }
}
