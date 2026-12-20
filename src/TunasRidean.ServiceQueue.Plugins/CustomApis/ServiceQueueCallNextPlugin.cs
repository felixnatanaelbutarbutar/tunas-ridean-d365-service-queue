using System;
using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using TunasRidean.ServiceQueue.Domain.Contracts;
using TunasRidean.ServiceQueue.Domain.Entities;
using TunasRidean.ServiceQueue.Domain.Enums;
using TunasRidean.ServiceQueue.Domain.Services;
using TunasRidean.ServiceQueue.Plugins.Helpers;
using TunasRidean.ServiceQueue.Plugins.Schema;

namespace TunasRidean.ServiceQueue.Plugins.CustomApis
{
    /// <summary>
    /// Dynamics 365 Custom API: tr_CallNextQueue
    /// - Enforces Booking priority first (Note #1) & Khusus Booking SA restriction
    /// - Supports both automatic "Panggil Berikutnya" and targeted QueueId selection
    /// - Uses Dataverse Optimistic Concurrency (IfRowVersionMatches) to prevent race conditions (E6)
    /// - Enqueues Voice Announcement in Indonesian (E10 / Note #11)
    /// - Syncs SA assignment to IDMS Service Queue (Note #9)
    /// </summary>
    public class ServiceQueueCallNextPlugin : PluginBase
    {
        public ServiceQueueCallNextPlugin(string unsecureConfig = null, string secureConfig = null)
            : base(unsecureConfig, secureConfig) { }

        protected override void ExecutePlugin(LocalPluginContext localContext)
        {
            var saId = localContext.Context.InputParameters.Contains("ServiceAdvisorId")
                ? (Guid)localContext.Context.InputParameters["ServiceAdvisorId"]
                : Guid.Empty;
            var specificQueueId = localContext.Context.InputParameters.Contains("ServiceQueueId")
                && localContext.Context.InputParameters["ServiceQueueId"] is Guid qId
                ? qId
                : (Guid?)null;

            if (saId == Guid.Empty)
                throw new InvalidPluginExecutionException("ServiceAdvisorId wajib diisi.");

            var saEntity = localContext.Service.Retrieve(
                DataverseSchema.ServiceAdvisor.LogicalName,
                saId,
                new ColumnSet(true));

            var sa = new ServiceAdvisor
            {
                Id = saEntity.Id,
                BranchId = saEntity.GetAttributeValue<EntityReference>(DataverseSchema.ServiceAdvisor.BranchId)?.Id ?? Guid.Empty,
                SaCode = saEntity.GetAttributeValue<string>(DataverseSchema.ServiceAdvisor.SaCode),
                Name = saEntity.GetAttributeValue<string>(DataverseSchema.ServiceAdvisor.Name),
                CounterNumber = saEntity.GetAttributeValue<int?>(DataverseSchema.ServiceAdvisor.CounterNumber) ?? 1,
                IsBookingOnly = saEntity.GetAttributeValue<bool?>(DataverseSchema.ServiceAdvisor.IsBookingOnly) ?? false,
                IsActive = saEntity.GetAttributeValue<bool?>(DataverseSchema.ServiceAdvisor.IsActive) ?? true
            };

            if (!sa.IsActive)
                throw new InvalidPluginExecutionException($"Service Advisor {sa.Name} sedang tidak aktif.");

            var branchEntity = localContext.Service.Retrieve(DataverseSchema.Branch.LogicalName, sa.BranchId, new ColumnSet(true));
            var branchConfig = new BranchConfig
            {
                Id = branchEntity.Id,
                BranchCode = branchEntity.GetAttributeValue<string>(DataverseSchema.Branch.Code),
                Name = branchEntity.GetAttributeValue<string>(DataverseSchema.Branch.Name),
                CallVoiceTemplate = branchEntity.GetAttributeValue<string>(DataverseSchema.Branch.CallTemplate),
                PaymentVoiceTemplate = branchEntity.GetAttributeValue<string>(DataverseSchema.Branch.PaymentCallTemplate)
            };

            var localNow = DateTime.UtcNow.AddHours(7);
            var today = localNow.Date;

            // Optimistic concurrency loop (E6: two SAs clicking simultaneously)
            Entity claimedQueue = null;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                Entity candidate;
                if (specificQueueId.HasValue)
                {
                    candidate = localContext.Service.Retrieve(
                        DataverseSchema.ServiceQueue.LogicalName,
                        specificQueueId.Value,
                        new ColumnSet(true));

                    var qType = (QueueType)(candidate.GetAttributeValue<OptionSetValue>(DataverseSchema.ServiceQueue.QueueType)?.Value ?? (int)QueueType.NonBooking);
                    if (!QueueBusinessRules.CanServiceAdvisorCall(sa, qType))
                        throw new InvalidPluginExecutionException($"SA {sa.Name} bertanda Khusus Booking dan tidak dapat memanggil antrian Non-Booking.");
                }
                else
                {
                    candidate = FindNextWaitingQueue(localContext.Service, sa.BranchId, today, sa.IsBookingOnly);
                    if (candidate == null)
                        throw new InvalidPluginExecutionException("Tidak ada antrian menunggu yang tersedia untuk dipanggil.");
                }

                var currentStatus = (QueueStatus)(candidate.GetAttributeValue<OptionSetValue>(DataverseSchema.ServiceQueue.QueueStatus)?.Value ?? (int)QueueStatus.CheckIn);
                var currentCallStatus = (CallStatus)(candidate.GetAttributeValue<OptionSetValue>(DataverseSchema.ServiceQueue.CallStatus)?.Value ?? (int)CallStatus.Waiting);
                if (currentStatus != QueueStatus.CheckIn || (currentCallStatus != CallStatus.Waiting && currentCallStatus != CallStatus.Absent))
                {
                    if (specificQueueId.HasValue)
                        throw new InvalidPluginExecutionException("Antrian ini sudah dipanggil oleh SA lain atau bukan berstatus Menunggu.");
                    continue;
                }

                var recallCount = (candidate.GetAttributeValue<int?>(DataverseSchema.ServiceQueue.RecallCount) ?? 0) + 1;
                var update = new Entity(DataverseSchema.ServiceQueue.LogicalName, candidate.Id)
                {
                    RowVersion = candidate.RowVersion
                };
                update[DataverseSchema.ServiceQueue.ServiceAdvisorId] = new EntityReference(DataverseSchema.ServiceAdvisor.LogicalName, sa.Id);
                update[DataverseSchema.ServiceQueue.CallStatus] = new OptionSetValue((int)CallStatus.Calling);
                update[DataverseSchema.ServiceQueue.CalledTime] = localNow;
                update[DataverseSchema.ServiceQueue.RecallCount] = recallCount;

                try
                {
                    localContext.Service.Execute(new UpdateRequest
                    {
                        Target = update,
                        ConcurrencyBehavior = ConcurrencyBehavior.IfRowVersionMatches
                    });
                    claimedQueue = candidate;
                    break;
                }
                catch (Exception ex)
                {
                    localContext.Tracing?.Trace($"[E6 Optimistic Lock Retry #{attempt + 1}] {ex.Message}");
                    if (specificQueueId.HasValue || attempt == 4)
                        throw new InvalidPluginExecutionException("Nomor antrian baru saja diambil oleh Service Advisor lain. Silakan coba lagi.");
                }
            }

            if (claimedQueue == null)
                throw new InvalidPluginExecutionException("Gagal memanggil antrian berikutnya.");

            var queueNumber = claimedQueue.GetAttributeValue<string>(DataverseSchema.ServiceQueue.QueueNumber);
            var plateNumber = claimedQueue.GetAttributeValue<string>(DataverseSchema.ServiceQueue.PlateNumber);
            var queueType = (QueueType)(claimedQueue.GetAttributeValue<OptionSetValue>(DataverseSchema.ServiceQueue.QueueType)?.Value ?? (int)QueueType.NonBooking);

            // Enqueue Voice Announcement (E10 & Note #11)
            var spokenText = QueueBusinessRules.BuildVoiceAnnouncementText(
                branchConfig, queueNumber, plateNumber, sa.CounterNumber, AnnouncementType.ServiceAdvisorCall);

            var voice = new Entity(DataverseSchema.VoiceAnnouncement.LogicalName);
            voice[DataverseSchema.VoiceAnnouncement.BranchId] = new EntityReference(DataverseSchema.Branch.LogicalName, sa.BranchId);
            voice[DataverseSchema.VoiceAnnouncement.ServiceQueueId] = new EntityReference(DataverseSchema.ServiceQueue.LogicalName, claimedQueue.Id);
            voice[DataverseSchema.VoiceAnnouncement.QueueNumber] = queueNumber;
            voice[DataverseSchema.VoiceAnnouncement.PlateNumber] = plateNumber;
            voice[DataverseSchema.VoiceAnnouncement.CounterNumber] = sa.CounterNumber;
            voice[DataverseSchema.VoiceAnnouncement.AnnouncementType] = new OptionSetValue((int)AnnouncementType.ServiceAdvisorCall);
            voice[DataverseSchema.VoiceAnnouncement.SpokenText] = spokenText;
            localContext.Service.Create(voice);

            // Sync SA assignment to IDMS Service Queue (Note #9)
            try
            {
                var idmsClient = new DataverseIdmsClient(localContext.UnsecureConfig, localContext.Tracing);
                idmsClient.PushServiceQueue(new IdmsServiceQueueSyncRequest
                {
                    ExternalQueueId = claimedQueue.Id.ToString(),
                    QueueNumber = queueNumber,
                    QueueType = queueType.ToString(),
                    PlateNumber = plateNumber,
                    CheckInTime = claimedQueue.GetAttributeValue<DateTime?>(DataverseSchema.ServiceQueue.CheckInTime) ?? localNow,
                    ServiceAdvisorCode = sa.SaCode,
                    ServiceAdvisorName = sa.Name,
                    CounterNumber = sa.CounterNumber,
                    QueueStatus = QueueStatus.CheckIn.ToString(),
                    CallStatus = CallStatus.Calling.ToString()
                });
            }
            catch (Exception ex)
            {
                localContext.Tracing?.Trace($"[IDMS Sync Warning] Failed to push SA assignment: {ex.Message}");
            }

            WriteAuditLog(localContext.Service, claimedQueue.Id, queueNumber, "Call", "Waiting", $"Calling by {sa.Name} (Meja {sa.CounterNumber})", sa.Name, spokenText);

            localContext.Context.OutputParameters["ServiceQueueId"] = claimedQueue.Id;
            localContext.Context.OutputParameters["QueueNumber"] = queueNumber;
            localContext.Context.OutputParameters["SpokenText"] = spokenText;
        }

        private static Entity FindNextWaitingQueue(IOrganizationService service, Guid branchId, DateTime today, bool isBookingOnly)
        {
            var query = new QueryExpression(DataverseSchema.ServiceQueue.LogicalName)
            {
                ColumnSet = new ColumnSet(true),
                TopCount = 1
            };
            query.Criteria.AddCondition(DataverseSchema.ServiceQueue.BranchId, ConditionOperator.Equal, branchId);
            query.Criteria.AddCondition(DataverseSchema.ServiceQueue.QueueDate, ConditionOperator.Equal, today);
            query.Criteria.AddCondition(DataverseSchema.ServiceQueue.QueueStatus, ConditionOperator.Equal, (int)QueueStatus.CheckIn);
            query.Criteria.AddCondition(DataverseSchema.ServiceQueue.CallStatus, ConditionOperator.Equal, (int)CallStatus.Waiting);
            if (isBookingOnly)
            {
                query.Criteria.AddCondition(DataverseSchema.ServiceQueue.QueueType, ConditionOperator.Equal, (int)QueueType.Booking);
            }

            // Booking (100000000) sorts before NonBooking (100000001), then FIFO by CheckInTime
            query.AddOrder(DataverseSchema.ServiceQueue.QueueType, OrderType.Ascending);
            query.AddOrder(DataverseSchema.ServiceQueue.CheckInTime, OrderType.Ascending);

            return service.RetrieveMultiple(query).Entities.FirstOrDefault();
        }
    }
}
