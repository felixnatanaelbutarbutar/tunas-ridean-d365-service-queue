using System;
using System.ServiceModel;
using Microsoft.Xrm.Sdk;
using TunasRidean.ServiceQueue.Plugins.Schema;

namespace TunasRidean.ServiceQueue.Plugins
{
    /// <summary>
    /// Enterprise Dataverse IPlugin base class providing structured tracing, organization service access,
    /// secure/unsecure configuration handling, and standardized audit logging.
    /// </summary>
    public abstract class PluginBase : IPlugin
    {
        protected string UnsecureConfig { get; }
        protected string SecureConfig { get; }

        protected PluginBase(string unsecureConfig = null, string secureConfig = null)
        {
            UnsecureConfig = unsecureConfig;
            SecureConfig = secureConfig;
        }

        public void Execute(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
                throw new ArgumentNullException(nameof(serviceProvider));

            var tracing = (ITracingService)serviceProvider.GetService(typeof(ITracingService));
            var context = (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));
            var factory = (IOrganizationServiceFactory)serviceProvider.GetService(typeof(IOrganizationServiceFactory));
            var service = factory.CreateOrganizationService(context.UserId);

            tracing?.Trace($"[{GetType().Name}] Executing Message={context.MessageName}, Stage={context.Stage}, Depth={context.Depth}, UserId={context.UserId}");

            try
            {
                ExecutePlugin(new LocalPluginContext(tracing, context, service, UnsecureConfig, SecureConfig));
            }
            catch (InvalidPluginExecutionException)
            {
                throw;
            }
            catch (FaultException<OrganizationServiceFault> ex)
            {
                tracing?.Trace($"[{GetType().Name}] OrganizationServiceFault: {ex.Detail?.Message} | {ex}");
                throw new InvalidPluginExecutionException($"Dataverse error in {GetType().Name}: {ex.Message}", ex);
            }
            catch (Exception ex)
            {
                tracing?.Trace($"[{GetType().Name}] Unhandled Exception: {ex}");
                throw new InvalidPluginExecutionException($"Unexpected error in {GetType().Name}: {ex.Message}", ex);
            }
        }

        protected abstract void ExecutePlugin(LocalPluginContext localContext);

        protected static void WriteAuditLog(
            IOrganizationService service,
            Guid queueId,
            string queueNumber,
            string action,
            string oldValue,
            string newValue,
            string actorName,
            string notes = null)
        {
            var audit = new Entity(DataverseSchema.QueueAuditLog.LogicalName);
            audit[DataverseSchema.QueueAuditLog.ServiceQueueId] = new EntityReference(DataverseSchema.ServiceQueue.LogicalName, queueId);
            audit[DataverseSchema.QueueAuditLog.QueueNumber] = queueNumber ?? string.Empty;
            audit[DataverseSchema.QueueAuditLog.Action] = action;
            audit[DataverseSchema.QueueAuditLog.OldValue] = oldValue;
            audit[DataverseSchema.QueueAuditLog.NewValue] = newValue;
            audit[DataverseSchema.QueueAuditLog.ActorName] = string.IsNullOrWhiteSpace(actorName) ? "System" : actorName;
            audit[DataverseSchema.QueueAuditLog.Notes] = notes;
            audit[DataverseSchema.QueueAuditLog.Timestamp] = DateTime.UtcNow;
            service.Create(audit);
        }
    }

    public sealed class LocalPluginContext
    {
        public ITracingService Tracing { get; }
        public IPluginExecutionContext Context { get; }
        public IOrganizationService Service { get; }
        public string UnsecureConfig { get; }
        public string SecureConfig { get; }

        public LocalPluginContext(
            ITracingService tracing,
            IPluginExecutionContext context,
            IOrganizationService service,
            string unsecureConfig,
            string secureConfig)
        {
            Tracing = tracing;
            Context = context;
            Service = service;
            UnsecureConfig = unsecureConfig;
            SecureConfig = secureConfig;
        }
    }
}
