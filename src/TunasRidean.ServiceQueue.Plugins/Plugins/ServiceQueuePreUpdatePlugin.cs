using System;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using TunasRidean.ServiceQueue.Domain.Enums;
using TunasRidean.ServiceQueue.Domain.Services;
using TunasRidean.ServiceQueue.Plugins.Schema;

namespace TunasRidean.ServiceQueue.Plugins.Plugins
{
    /// <summary>
    /// Dataverse Pre-Operation Update Plugin on tr_servicequeue:
    /// - E4: Allows license plate edits ONLY before the ticket is called (Waiting); writes Audit Log.
    /// - E8: Validates SA Transfer and logs Old SA -> New SA in Audit Log.
    /// - Automatically calculates WaitTimeMinutes (CheckIn -> OnProgress) & ServiceDurationMinutes (OnProgress -> Finish).
    /// </summary>
    public class ServiceQueuePreUpdatePlugin : PluginBase
    {
        public ServiceQueuePreUpdatePlugin(string unsecureConfig = null, string secureConfig = null)
            : base(unsecureConfig, secureConfig) { }

        protected override void ExecutePlugin(LocalPluginContext localContext)
        {
            if (!localContext.Context.InputParameters.Contains("Target") ||
                !(localContext.Context.InputParameters["Target"] is Entity target))
            {
                return;
            }

            if (target.LogicalName != DataverseSchema.ServiceQueue.LogicalName)
                return;

            var preImage = localContext.Context.PreEntityImages.Contains("PreImage")
                ? localContext.Context.PreEntityImages["PreImage"]
                : localContext.Service.Retrieve(DataverseSchema.ServiceQueue.LogicalName, target.Id, new ColumnSet(true));

            var queueNumber = preImage.GetAttributeValue<string>(DataverseSchema.ServiceQueue.QueueNumber);
            var preStatus = (QueueStatus)(preImage.GetAttributeValue<OptionSetValue>(DataverseSchema.ServiceQueue.QueueStatus)?.Value ?? (int)QueueStatus.CheckIn);
            var preCallStatus = (CallStatus)(preImage.GetAttributeValue<OptionSetValue>(DataverseSchema.ServiceQueue.CallStatus)?.Value ?? (int)CallStatus.Waiting);

            // E4: License plate edit validation & audit log
            if (target.Contains(DataverseSchema.ServiceQueue.PlateNumber))
            {
                var oldPlate = preImage.GetAttributeValue<string>(DataverseSchema.ServiceQueue.PlateNumber);
                var newPlateRaw = target.GetAttributeValue<string>(DataverseSchema.ServiceQueue.PlateNumber);
                var newPlateDisplay = QueueBusinessRules.FormatPlateDisplay(newPlateRaw);
                var newPlateNormalized = QueueBusinessRules.NormalizePlateKey(newPlateRaw);

                if (!string.Equals(oldPlate, newPlateDisplay, StringComparison.OrdinalIgnoreCase))
                {
                    if (preStatus != QueueStatus.CheckIn || preCallStatus != CallStatus.Waiting)
                    {
                        throw new InvalidPluginExecutionException(
                            "Nomor polisi hanya dapat diubah sebelum antrian dipanggil oleh Service Advisor (aturan E4).");
                    }

                    target[DataverseSchema.ServiceQueue.PlateNumber] = newPlateDisplay;
                    target[DataverseSchema.ServiceQueue.NormalizedPlate] = newPlateNormalized;

                    WriteAuditLog(
                        localContext.Service,
                        target.Id,
                        queueNumber,
                        "EditPlate",
                        oldPlate,
                        newPlateDisplay,
                        "User",
                        "Perubahan nomor polisi sebelum dipanggil SA (E4)");
                }
            }

            // E8: SA Transfer validation & audit log
            if (target.Contains(DataverseSchema.ServiceQueue.ServiceAdvisorId))
            {
                var oldSaRef = preImage.GetAttributeValue<EntityReference>(DataverseSchema.ServiceQueue.ServiceAdvisorId);
                var newSaRef = target.GetAttributeValue<EntityReference>(DataverseSchema.ServiceQueue.ServiceAdvisorId);
                if (oldSaRef != null && newSaRef != null && oldSaRef.Id != newSaRef.Id)
                {
                    WriteAuditLog(
                        localContext.Service,
                        target.Id,
                        queueNumber,
                        "TransferSA",
                        oldSaRef.Name ?? oldSaRef.Id.ToString(),
                        newSaRef.Name ?? newSaRef.Id.ToString(),
                        "SA/Admin",
                        "Transfer antrian ke Service Advisor lain (E8)");
                }
            }

            // Automatic KPI calculation on status transition
            if (target.Contains(DataverseSchema.ServiceQueue.QueueStatus))
            {
                var newStatus = (QueueStatus)(target.GetAttributeValue<OptionSetValue>(DataverseSchema.ServiceQueue.QueueStatus)?.Value ?? (int)preStatus);
                var localNow = DateTime.UtcNow.AddHours(7);

                if (newStatus == QueueStatus.OnProgress && preStatus == QueueStatus.CheckIn)
                {
                    var checkInTime = preImage.GetAttributeValue<DateTime?>(DataverseSchema.ServiceQueue.CheckInTime);
                    var startTime = target.GetAttributeValue<DateTime?>(DataverseSchema.ServiceQueue.ServiceStartTime) ?? localNow;
                    target[DataverseSchema.ServiceQueue.ServiceStartTime] = startTime;
                    var waitMin = QueueBusinessRules.CalculateMinutes(checkInTime, startTime);
                    if (waitMin.HasValue)
                        target[DataverseSchema.ServiceQueue.WaitTimeMinutes] = Convert.ToDecimal(waitMin.Value);
                }
                else if (newStatus == QueueStatus.Finish && preStatus == QueueStatus.OnProgress)
                {
                    var startTime = preImage.GetAttributeValue<DateTime?>(DataverseSchema.ServiceQueue.ServiceStartTime);
                    var endTime = target.GetAttributeValue<DateTime?>(DataverseSchema.ServiceQueue.ServiceEndTime) ?? localNow;
                    target[DataverseSchema.ServiceQueue.ServiceEndTime] = endTime;
                    var durationMin = QueueBusinessRules.CalculateMinutes(startTime, endTime);
                    if (durationMin.HasValue)
                        target[DataverseSchema.ServiceQueue.ServiceDurationMinutes] = Convert.ToDecimal(durationMin.Value);
                }
            }
        }
    }
}
