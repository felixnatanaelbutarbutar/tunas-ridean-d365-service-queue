using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using TunasRidean.ServiceQueue.Domain.Contracts;
using TunasRidean.ServiceQueue.Domain.Enums;
using TunasRidean.ServiceQueue.Domain.Services;
using TunasRidean.ServiceQueue.Plugins.Helpers;
using TunasRidean.ServiceQueue.Plugins.Schema;

namespace TunasRidean.ServiceQueue.Plugins.CustomApis
{
    /// <summary>
    /// Dynamics 365 Custom API: tr_CheckInVehicle
    /// Handles Security mobile vehicle check-in:
    /// - Duplicate plate validation for today (E3)
    /// - IDMS Reservation inquiry with booking tolerance 0..7 days (E2) & closest booking selection (E11)
    /// - Fallback to IDMS Vehicle Info / Last PKB Work Order -> New Customer flag if not found (E1)
    /// - Resilience fallback if IDMS API is down/timeout -> Local Non-Booking + PendingSync (E7)
    /// - Separate daily B-001 / N-001 counter with optimistic concurrency retry
    /// - Push to IDMS Service Queue
    /// </summary>
    public class ServiceQueueCheckInPlugin : PluginBase
    {
        public ServiceQueueCheckInPlugin(string unsecureConfig = null, string secureConfig = null)
            : base(unsecureConfig, secureConfig) { }

        protected override void ExecutePlugin(LocalPluginContext localContext)
        {
            var plateInput = localContext.Context.InputParameters.Contains("PlateNumber")
                ? localContext.Context.InputParameters["PlateNumber"] as string
                : null;
            var branchCode = localContext.Context.InputParameters.Contains("BranchCode")
                ? localContext.Context.InputParameters["BranchCode"] as string
                : "TR-JKT01";
            var actorName = localContext.Context.InputParameters.Contains("ActorName")
                ? localContext.Context.InputParameters["ActorName"] as string
                : "Security";

            var normalizedPlate = QueueBusinessRules.NormalizePlateKey(plateInput);
            if (string.IsNullOrEmpty(normalizedPlate))
                throw new InvalidPluginExecutionException("Nomor polisi wajib diisi.");

            var plateDisplay = QueueBusinessRules.FormatPlateDisplay(plateInput);
            var localNow = DateTime.UtcNow.AddHours(7); // WIB (UTC+7)
            var today = localNow.Date;

            // 1. Load Branch configuration
            var branch = GetBranchByCode(localContext.Service, branchCode);
            if (branch == null)
                throw new InvalidPluginExecutionException($"Master Cabang '{branchCode}' tidak ditemukan.");

            var branchId = branch.Id;
            var toleranceDays = branch.GetAttributeValue<int?>(DataverseSchema.Branch.BookingToleranceDays) ?? 3;

            // 2. E3: Reject duplicate check-in for same license plate on the same day
            var existing = FindActiveQueueToday(localContext.Service, branchId, today, normalizedPlate);
            if (existing != null)
            {
                var existingNumber = existing.GetAttributeValue<string>(DataverseSchema.ServiceQueue.QueueNumber);
                throw new InvalidPluginExecutionException(
                    $"Nomor polisi {plateDisplay} sudah check-in hari ini dengan nomor antrian {existingNumber}.");
            }

            // 3. Query IDMS (Reservation -> Vehicle Info / WO) with E7 resilience
            var idmsClient = new DataverseIdmsClient(localContext.UnsecureConfig, localContext.Tracing);
            var queueType = QueueType.NonBooking;
            var isNewCustomer = false;
            var isUnverified = false;
            var customerType = CustomerType.Retail;
            string customerName = null, customerPhone = null, vehicleModel = null, vehicleColor = null, vin = null;
            string reservationNo = null, workOrderNo = null;
            DateTime? scheduledArrival = null, lastPkbDate = null;
            string idmsError = null;

            try
            {
                var reservations = idmsClient.GetReservationsByPlate(normalizedPlate) ?? new List<IdmsReservationDto>();
                var matchedBooking = QueueBusinessRules.SelectEligibleBooking(reservations, localNow, toleranceDays);

                if (matchedBooking != null)
                {
                    queueType = QueueType.Booking;
                    reservationNo = matchedBooking.ReservationNo;
                    scheduledArrival = matchedBooking.ScheduledArrivalDateAndTime;
                    customerName = matchedBooking.CustomerName;
                    customerPhone = matchedBooking.CustomerPhone;
                    customerType = matchedBooking.CustomerType;
                    vehicleModel = matchedBooking.VehicleModel;
                    vehicleColor = matchedBooking.VehicleColor;
                    vin = matchedBooking.Vin;
                }
                else
                {
                    var vehicleWo = idmsClient.GetVehicleWorkOrderByPlate(normalizedPlate);
                    if (vehicleWo != null)
                    {
                        customerName = vehicleWo.CustomerName;
                        customerPhone = vehicleWo.CustomerPhone;
                        customerType = vehicleWo.CustomerType;
                        vehicleModel = vehicleWo.VehicleModel;
                        vehicleColor = vehicleWo.VehicleColor;
                        vin = vehicleWo.Vin;
                        workOrderNo = vehicleWo.LastWorkOrderNo;
                        lastPkbDate = vehicleWo.LastPkbDate;
                    }
                    else
                    {
                        // E1: Not found in Reservation or Vehicle/WO -> Customer Baru
                        isNewCustomer = true;
                        customerName = "Customer Baru";
                    }
                }
            }
            catch (Exception ex)
            {
                // E7: IDMS down/timeout -> fallback to local Non-Booking ("Belum Terverifikasi")
                localContext.Tracing?.Trace($"[E7 Fallback] IDMS inquiry failed: {ex.Message}");
                queueType = QueueType.NonBooking;
                isUnverified = true;
                idmsError = ex.Message;
            }

            // 4. Generate separate daily counter (B-001 / N-001) using optimistic concurrency
            var nextSeq = AllocateNextDailySequence(localContext.Service, branchId, today, queueType);
            var queueNumber = QueueBusinessRules.FormatQueueNumber(queueType, nextSeq);

            // 5. Create tr_servicequeue record in Dataverse
            var queueEntity = new Entity(DataverseSchema.ServiceQueue.LogicalName);
            queueEntity[DataverseSchema.ServiceQueue.BranchId] = new EntityReference(DataverseSchema.Branch.LogicalName, branchId);
            queueEntity[DataverseSchema.ServiceQueue.QueueDate] = today;
            queueEntity[DataverseSchema.ServiceQueue.SequenceNumber] = nextSeq;
            queueEntity[DataverseSchema.ServiceQueue.QueueNumber] = queueNumber;
            queueEntity[DataverseSchema.ServiceQueue.QueueType] = new OptionSetValue((int)queueType);
            queueEntity[DataverseSchema.ServiceQueue.QueueStatus] = new OptionSetValue((int)QueueStatus.CheckIn);
            queueEntity[DataverseSchema.ServiceQueue.CallStatus] = new OptionSetValue((int)CallStatus.Waiting);
            queueEntity[DataverseSchema.ServiceQueue.PlateNumber] = plateDisplay;
            queueEntity[DataverseSchema.ServiceQueue.NormalizedPlate] = normalizedPlate;
            queueEntity[DataverseSchema.ServiceQueue.IsNewCustomer] = isNewCustomer;
            queueEntity[DataverseSchema.ServiceQueue.IsUnverified] = isUnverified;
            queueEntity[DataverseSchema.ServiceQueue.CustomerType] = new OptionSetValue((int)customerType);
            queueEntity[DataverseSchema.ServiceQueue.CustomerName] = customerName;
            queueEntity[DataverseSchema.ServiceQueue.CustomerPhone] = customerPhone;
            queueEntity[DataverseSchema.ServiceQueue.VehicleModel] = vehicleModel;
            queueEntity[DataverseSchema.ServiceQueue.VehicleColor] = vehicleColor;
            queueEntity[DataverseSchema.ServiceQueue.Vin] = vin;
            queueEntity[DataverseSchema.ServiceQueue.IdmsReservationNo] = reservationNo;
            if (scheduledArrival.HasValue) queueEntity[DataverseSchema.ServiceQueue.ScheduledArrival] = scheduledArrival.Value;
            queueEntity[DataverseSchema.ServiceQueue.IdmsWorkOrderNo] = workOrderNo;
            if (lastPkbDate.HasValue) queueEntity[DataverseSchema.ServiceQueue.LastPkbDate] = lastPkbDate.Value;
            queueEntity[DataverseSchema.ServiceQueue.CheckInTime] = localNow;
            queueEntity[DataverseSchema.ServiceQueue.RecallCount] = 0;
            queueEntity[DataverseSchema.ServiceQueue.IsPaid] = false;
            queueEntity[DataverseSchema.ServiceQueue.IdmsSyncStatus] = new OptionSetValue((int)IdmsSyncStatus.PendingSync);
            queueEntity[DataverseSchema.ServiceQueue.IdmsSyncError] = idmsError;

            var createdId = localContext.Service.Create(queueEntity);

            // 6. Push to IDMS Service Queue API
            var syncStatus = IdmsSyncStatus.PendingSync;
            string idmsQueueId = null;
            if (!isUnverified)
            {
                try
                {
                    var syncResp = idmsClient.PushServiceQueue(new IdmsServiceQueueSyncRequest
                    {
                        ExternalQueueId = createdId.ToString(),
                        QueueNumber = queueNumber,
                        QueueType = queueType.ToString(),
                        PlateNumber = plateDisplay,
                        CheckInTime = localNow,
                        QueueStatus = QueueStatus.CheckIn.ToString(),
                        CallStatus = CallStatus.Waiting.ToString(),
                        IsNewCustomer = isNewCustomer,
                        ReservationNo = reservationNo,
                        WorkOrderNo = workOrderNo
                    });

                    if (syncResp != null)
                    {
                        syncStatus = IdmsSyncStatus.Synced;
                        idmsQueueId = syncResp.IdmsServiceQueueId;
                        var patch = new Entity(DataverseSchema.ServiceQueue.LogicalName, createdId);
                        patch[DataverseSchema.ServiceQueue.IdmsServiceQueueId] = idmsQueueId;
                        patch[DataverseSchema.ServiceQueue.IdmsSyncStatus] = new OptionSetValue((int)IdmsSyncStatus.Synced);
                        patch[DataverseSchema.ServiceQueue.IdmsSyncError] = null;
                        localContext.Service.Update(patch);
                    }
                }
                catch (Exception ex)
                {
                    localContext.Tracing?.Trace($"[E7 Sync Retry Queued] IDMS PushServiceQueue failed: {ex.Message}");
                    var patch = new Entity(DataverseSchema.ServiceQueue.LogicalName, createdId);
                    patch[DataverseSchema.ServiceQueue.IdmsSyncStatus] = new OptionSetValue((int)IdmsSyncStatus.PendingSync);
                    patch[DataverseSchema.ServiceQueue.IdmsSyncError] = ex.Message;
                    localContext.Service.Update(patch);
                }
            }

            // 7. Write Audit Log
            WriteAuditLog(
                localContext.Service,
                createdId,
                queueNumber,
                "CheckIn",
                null,
                $"{queueNumber} ({queueType}) - {plateDisplay}",
                actorName,
                isUnverified ? "IDMS down fallback (Belum Terverifikasi)" : (isNewCustomer ? "Customer Baru (E1)" : "IDMS Verified"));

            // 8. Return Custom API output parameters
            localContext.Context.OutputParameters["ServiceQueueId"] = createdId;
            localContext.Context.OutputParameters["QueueNumber"] = queueNumber;
            localContext.Context.OutputParameters["QueueType"] = queueType.ToString();
            localContext.Context.OutputParameters["IsNewCustomer"] = isNewCustomer;
            localContext.Context.OutputParameters["IsUnverified"] = isUnverified;
            localContext.Context.OutputParameters["IdmsSyncStatus"] = syncStatus.ToString();
        }

        private static Entity GetBranchByCode(IOrganizationService service, string branchCode)
        {
            var query = new QueryExpression(DataverseSchema.Branch.LogicalName)
            {
                ColumnSet = new ColumnSet(true),
                TopCount = 1
            };
            query.Criteria.AddCondition(DataverseSchema.Branch.Code, ConditionOperator.Equal, branchCode);
            return service.RetrieveMultiple(query).Entities.FirstOrDefault();
        }

        private static Entity FindActiveQueueToday(IOrganizationService service, Guid branchId, DateTime today, string normalizedPlate)
        {
            var query = new QueryExpression(DataverseSchema.ServiceQueue.LogicalName)
            {
                ColumnSet = new ColumnSet(DataverseSchema.ServiceQueue.QueueNumber, DataverseSchema.ServiceQueue.QueueStatus),
                TopCount = 1
            };
            query.Criteria.AddCondition(DataverseSchema.ServiceQueue.BranchId, ConditionOperator.Equal, branchId);
            query.Criteria.AddCondition(DataverseSchema.ServiceQueue.QueueDate, ConditionOperator.Equal, today);
            query.Criteria.AddCondition(DataverseSchema.ServiceQueue.NormalizedPlate, ConditionOperator.Equal, normalizedPlate);
            query.Criteria.AddCondition(DataverseSchema.ServiceQueue.QueueStatus, ConditionOperator.NotIn,
                (int)QueueStatus.Cancelled, (int)QueueStatus.GateOut, (int)QueueStatus.NoShow);
            return service.RetrieveMultiple(query).Entities.FirstOrDefault();
        }

        private static int AllocateNextDailySequence(IOrganizationService service, Guid branchId, DateTime today, QueueType queueType)
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                var query = new QueryExpression(DataverseSchema.QueueCounter.LogicalName)
                {
                    ColumnSet = new ColumnSet(DataverseSchema.QueueCounter.LastSequence),
                    TopCount = 1
                };
                query.Criteria.AddCondition(DataverseSchema.QueueCounter.BranchId, ConditionOperator.Equal, branchId);
                query.Criteria.AddCondition(DataverseSchema.QueueCounter.QueueDate, ConditionOperator.Equal, today);
                query.Criteria.AddCondition(DataverseSchema.QueueCounter.QueueType, ConditionOperator.Equal, (int)queueType);

                var counter = service.RetrieveMultiple(query).Entities.FirstOrDefault();
                if (counter == null)
                {
                    var newCounter = new Entity(DataverseSchema.QueueCounter.LogicalName);
                    newCounter[DataverseSchema.QueueCounter.BranchId] = new EntityReference(DataverseSchema.Branch.LogicalName, branchId);
                    newCounter[DataverseSchema.QueueCounter.QueueDate] = today;
                    newCounter[DataverseSchema.QueueCounter.QueueType] = new OptionSetValue((int)queueType);
                    newCounter[DataverseSchema.QueueCounter.LastSequence] = 1;
                    service.Create(newCounter);
                    return 1;
                }

                var nextSeq = (counter.GetAttributeValue<int?>(DataverseSchema.QueueCounter.LastSequence) ?? 0) + 1;
                var update = new Entity(DataverseSchema.QueueCounter.LogicalName, counter.Id)
                {
                    RowVersion = counter.RowVersion
                };
                update[DataverseSchema.QueueCounter.LastSequence] = nextSeq;

                try
                {
                    service.Execute(new UpdateRequest
                    {
                        Target = update,
                        ConcurrencyBehavior = ConcurrencyBehavior.IfRowVersionMatches
                    });
                    return nextSeq;
                }
                catch
                {
                    if (attempt == 4) throw;
                }
            }

            throw new InvalidPluginExecutionException("Gagal mengalokasikan nomor antrian karena konflik konkurensi.");
        }
    }
}
