using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Runtime.Serialization.Json;
using System.Text;
using Microsoft.Xrm.Sdk;
using TunasRidean.ServiceQueue.Domain.Contracts;

namespace TunasRidean.ServiceQueue.Plugins.Helpers
{
    /// <summary>
    /// Dataverse Sandbox-safe HTTP client for IDMS Integration (Reservation, Vehicle/WO, Gate Status, Service Queue Sync).
    /// Uses DataContractJsonSerializer to avoid external assembly merge dependencies inside Dataverse Sandbox isolation.
    /// </summary>
    public class DataverseIdmsClient
    {
        private readonly string _baseUrl;
        private readonly TimeSpan _timeout;
        private readonly ITracingService _tracing;

        public DataverseIdmsClient(string baseUrl, ITracingService tracing = null, int timeoutSeconds = 8)
        {
            _baseUrl = string.IsNullOrWhiteSpace(baseUrl) ? "https://idms-api.tunasridean.co.id" : baseUrl.TrimEnd('/');
            _tracing = tracing;
            _timeout = TimeSpan.FromSeconds(timeoutSeconds);
        }

        public List<IdmsReservationDto> GetReservationsByPlate(string normalizedPlate)
        {
            var url = $"{_baseUrl}/api/idms/reservations?plateNumber={Uri.EscapeDataString(normalizedPlate)}";
            return GetJson<List<IdmsReservationDto>>(url);
        }

        public IdmsVehicleWorkOrderDto GetVehicleWorkOrderByPlate(string normalizedPlate)
        {
            var url = $"{_baseUrl}/api/idms/vehicles-wo?plateNumber={Uri.EscapeDataString(normalizedPlate)}";
            return GetJson<IdmsVehicleWorkOrderDto>(url);
        }

        public IdmsGateStatusDto GetGateStatusByPlate(string normalizedPlate)
        {
            var url = $"{_baseUrl}/api/idms/workorders/gate-status?plateNumber={Uri.EscapeDataString(normalizedPlate)}";
            return GetJson<IdmsGateStatusDto>(url);
        }

        public IdmsServiceQueueSyncResponse PushServiceQueue(IdmsServiceQueueSyncRequest request)
        {
            var url = $"{_baseUrl}/api/idms/service-queues";
            return PostJson<IdmsServiceQueueSyncRequest, IdmsServiceQueueSyncResponse>(url, request);
        }

        private T GetJson<T>(string url)
        {
            _tracing?.Trace($"[IDMS GET] {url}");
            using (var client = new HttpClient { Timeout = _timeout })
            {
                var response = client.GetAsync(url).GetAwaiter().GetResult();
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                    return default;

                response.EnsureSuccessStatusCode();
                var json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                return Deserialize<T>(json);
            }
        }

        private TResponse PostJson<TRequest, TResponse>(string url, TRequest payload)
        {
            _tracing?.Trace($"[IDMS POST] {url}");
            using (var client = new HttpClient { Timeout = _timeout })
            {
                var json = Serialize(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = client.PostAsync(url, content).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();
                var respJson = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                return Deserialize<TResponse>(respJson);
            }
        }

        private static string Serialize<T>(T obj)
        {
            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream())
            {
                serializer.WriteObject(ms, obj);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private static T Deserialize<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return default;

            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                return (T)serializer.ReadObject(ms);
            }
        }
    }
}
