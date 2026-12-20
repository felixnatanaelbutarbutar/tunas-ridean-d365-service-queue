using System;
using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using TunasRidean.ServiceQueue.Domain.Enums;
using TunasRidean.ServiceQueue.Domain.Services;
using TunasRidean.ServiceQueue.Plugins.Helpers;
using TunasRidean.ServiceQueue.Plugins.Schema;

namespace TunasRidean.ServiceQueue.Plugins.CustomApis
{
    /// <summary>
    /// Dynamics 365 Custom API: tr_GateOutVehicle
    /// Implements Gate Out rules (Note #6):
    /// - Retail customer: scans QR Gate Pass -> verifies paid -> automatic Gate Out.
    /// - Fleet customer: Security inputs license plate -> verifies PKB customer type in IDMS -> allowed without settlement.
    /// - Retail via plate without QR/payment -> blocked with clear business error.
    /// </summary>
    public class ServiceQueueGateOutPlugin : PluginBase
    {
        public ServiceQueueGateOutPlugin(string unsecureConfig = null, string secureConfig = null)
            : base(unsecureConfig, secureConfig) { }

        protected override void ExecutePlugin(LocalPluginContext localContext)
        {
            var qrCode = localContext.Context.InputParameters.Contains("QrCode")
                ? localContext.Context.InputParameters["QrCode"] as string
                : null;
            var plateInput = localContext.Context.InputParameters.Contains("PlateNumber")
                ? localContext.Context.InputParameters["PlateNumber"] as string
                : null;
            var actorName = localContext.Context.InputParameters.Contains("ActorName")
                ? localContext.Context.InputParameters["ActorName"] as string
                : "Security Gate Out";

            var usedQr = !string.IsNullOrWhiteSpace(qrCode);
            Entity queueEntity = null;

            if (usedQr)
            {
                var q = new QueryExpression(DataverseSchema.ServiceQueue.LogicalName)
                {
                    ColumnSet = new ColumnSet(true),
                    TopCount = 1
                };
                q.Criteria.AddCondition(DataverseSchema.ServiceQueue.GatePassQrCode, ConditionOperator.Equal, qrCode.Trim());
                queueEntity = localContext.Service.RetrieveMultiple(q).Entities.FirstOrDefault();
                if (queueEntity == null)
                    throw new InvalidPluginExecutionException("QR Gate Pass tidak valid atau tidak ditemukan.");
            }
            else
            {
                var normalizedPlate = QueueBusinessRules.NormalizePlateKey(plateInput);
                if (string.IsNullOrEmpty(normalizedPlate))
                    throw new InvalidPluginExecutionException("Scan QR Gate Pass atau input Nomor Polisi wajib diisi.");

                var q = new QueryExpression(DataverseSchema.ServiceQueue.LogicalName)
                {
                    ColumnSet = new ColumnSet(true),
                    TopCount = 1
                };
                q.Criteria.AddCondition(DataverseSchema.ServiceQueue.NormalizedPlate, ConditionOperator.Equal, normalizedPlate);
                q.Criteria.AddCondition(DataverseSchema.ServiceQueue.QueueStatus, ConditionOperator.NotIn,
                    (int)QueueStatus.Cancelled, (int)QueueStatus.NoShow);
                q.AddOrder(DataverseSchema.ServiceQueue.CheckInTime, OrderType.Descending);
                queueEntity = localContext.Service.RetrieveMultiple(q).Entities.FirstOrDefault();
                if (queueEntity == null)
                    throw new InvalidPluginExecutionException($"Antrian aktif untuk kendaraan {QueueBusinessRules.FormatPlateDisplay(plateInput)} tidak ditemukan.");
            }

            var currentStatus = (QueueStatus)(queueEntity.GetAttributeValue<OptionSetValue>(DataverseSchema.ServiceQueue.QueueStatus)?.Value ?? (int)QueueStatus.CheckIn);
            var customerType = (CustomerType)(queueEntity.GetAttributeValue<OptionSetValue>(DataverseSchema.ServiceQueue.CustomerType)?.Value ?? (int)CustomerType.Retail);
            var isPaid = queueEntity.GetAttributeValue<bool?>(DataverseSchema.ServiceQueue.IsPaid) ?? false;
            var normalizedQueuePlate = queueEntity.GetAttributeValue<string>(DataverseSchema.ServiceQueue.NormalizedPlate);

            // If checking out by plate, cross-check PKB status in IDMS (Note #6)
            if (!usedQr && !string.IsNullOrEmpty(normalizedQueuePlate))
            {
                try
                {
                    var idmsClient = new DataverseIdmsClient(localContext.UnsecureConfig, localContext.Tracing);
                    var gateStatus = idmsClient.GetGateStatusByPlate(normalizedQueuePlate);
                    if (gateStatus != null && gateStatus.Found)
                    {
                        customerType = gateStatus.CustomerType;
                        isPaid = isPaid || gateStatus.IsPaid;
                    }
                }
                catch (Exception ex)
                {
                    localContext.Tracing?.Trace($"[IDMS Gate Check Fallback] Using local Dataverse record: {ex.Message}");
                }
            }

            var validation = QueueBusinessRules.ValidateGateOut(customerType, isPaid, usedQr, currentStatus);
            if (!validation.Allowed)
                throw new InvalidPluginExecutionException(validation.Reason);

            var localNow = DateTime.UtcNow.AddHours(7);
            var update = new Entity(DataverseSchema.ServiceQueue.LogicalName, queueEntity.Id);
            update[DataverseSchema.ServiceQueue.QueueStatus] = new OptionSetValue((int)QueueStatus.GateOut);
            update[DataverseSchema.ServiceQueue.CallStatus] = new OptionSetValue((int)CallStatus.Completed);
            update[DataverseSchema.ServiceQueue.GateOutTime] = localNow;
            localContext.Service.Update(update);

            var queueNumber = queueEntity.GetAttributeValue<string>(DataverseSchema.ServiceQueue.QueueNumber);
            WriteAuditLog(
                localContext.Service,
                queueEntity.Id,
                queueNumber,
                "GateOut",
                currentStatus.ToString(),
                "GateOut",
                actorName,
                $"{validation.Reason} | Method={(usedQr ? "QR Scan" : "Plate Check")}");

            localContext.Context.OutputParameters["Allowed"] = true;
            localContext.Context.OutputParameters["QueueNumber"] = queueNumber;
            localContext.Context.OutputParameters["Message"] = validation.Reason;
        }
    }
}
