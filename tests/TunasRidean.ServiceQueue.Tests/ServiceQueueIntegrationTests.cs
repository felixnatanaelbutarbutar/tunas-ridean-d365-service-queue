using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using TunasRidean.ServiceQueue.Domain.Contracts;
using TunasRidean.ServiceQueue.Domain.Enums;
using TunasRidean.ServiceQueue.Domain.Services;
using TunasRidean.ServiceQueue.Host.Data;
using TunasRidean.ServiceQueue.Host.Hubs;
using TunasRidean.ServiceQueue.Host.Services;
using TunasRidean.ServiceQueue.MockIdmsApi.Services;

namespace TunasRidean.ServiceQueue.Tests;

public class ServiceQueueIntegrationTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<ServiceQueueDbContext> _dbOptions;
    private readonly MockIdmsStore _idmsStore;
    private readonly HybridIdmsGateway _idmsGateway;
    private readonly IConfiguration _config;

    public ServiceQueueIntegrationTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _dbOptions = new DbContextOptionsBuilder<ServiceQueueDbContext>()
            .UseSqlite(_connection)
            .Options;

        _config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string> { ["TimeZoneOffsetHours"] = "7" })
            .Build();

        _idmsStore = new MockIdmsStore();
        _idmsGateway = new HybridIdmsGateway(_idmsStore, new DummyHttpClientFactory(), _config);

        using var db = new ServiceQueueDbContext(_dbOptions);
        DbSeeder.SeedAsync(db).GetAwaiter().GetResult();
    }

    private (ServiceQueueDbContext Db, ServiceQueueManager Manager) CreateManager()
    {
        var db = new ServiceQueueDbContext(_dbOptions);
        var mgr = new ServiceQueueManager(db, _idmsGateway, new DummyHubContext(), _config, NullLogger<ServiceQueueManager>.Instance);
        return (db, mgr);
    }

    // TC-001: Booking today -> B-001 with IDMS Reservation info
    [Fact]
    public async Task TC001_CheckIn_BookingToday_CreatesBookingTicket_AndSyncsIdms()
    {
        using var ctx = CreateManager().Db;
        var mgr = new ServiceQueueManager(ctx, _idmsGateway, new DummyHubContext(), _config, NullLogger<ServiceQueueManager>.Instance);

        var q = await mgr.CheckInAsync("b 1234 xyz", "TR-JKT01", "Security Pos 1");

        Assert.Equal("B-001", q.QueueNumber);
        Assert.Equal(QueueType.Booking, q.QueueType);
        Assert.Equal("B 1234 XYZ", q.PlateNumber);
        Assert.Equal("RSV-2026-00101", q.IdmsReservationNo);
        Assert.Equal("Budi Santoso", q.CustomerName);
        Assert.Equal(IdmsSyncStatus.Synced, q.IdmsSyncStatus);
        Assert.False(q.IsNewCustomer);
    }

    // TC-002: Booking Tolerance E2 (0 = unlimited, 1..7 = +-N days) & Duplicate Bookings E11 (closest time)
    [Fact]
    public async Task TC002_BookingTolerance_E2_And_DuplicateBookingClosestTime_E11()
    {
        var (db, mgr) = CreateManager();
        using (db)
        {
            // E11: B 8888 TRN has 2 bookings today -> picks closest slot (RSV-2026-00102B)
            var e11 = await mgr.CheckInAsync("B 8888 TRN");
            Assert.Equal(QueueType.Booking, e11.QueueType);
            Assert.Equal("RSV-2026-00102B", e11.IdmsReservationNo);

            // E2: Default tolerance = 3 days -> +2 days (B 5678 E2T) IS Booking, +14 days (B 9012 FAR) is Non-Booking
            var plus2 = await mgr.CheckInAsync("B 5678 E2T");
            Assert.Equal(QueueType.Booking, plus2.QueueType);

            var plus14Blocked = QueueBusinessRules.SelectEligibleBooking(
                _idmsStore.FindReservations("B 9012 FAR"), mgr.LocalNow(), bookingToleranceDays: 3);
            Assert.Null(plus14Blocked);

            // E2: Tolerance = 0 (unlimited) -> +14 days IS Booking
            var branch = await db.Branches.FirstAsync();
            branch.BookingToleranceDays = 0;
            await db.SaveChangesAsync();

            var plus14Unlimited = await mgr.CheckInAsync("B 9012 FAR");
            Assert.Equal(QueueType.Booking, plus14Unlimited.QueueType);
            Assert.Equal("RSV-2026-00104", plus14Unlimited.IdmsReservationNo);
        }
    }

    // TC-003: Non-Booking WO & New Customer (E1)
    [Fact]
    public async Task TC003_NonBooking_VehicleWorkOrder_And_NewCustomer_E1()
    {
        var (db, mgr) = CreateManager();
        using (db)
        {
            var nb = await mgr.CheckInAsync("B 2468 NBK");
            Assert.Equal("N-001", nb.QueueNumber);
            Assert.Equal(QueueType.NonBooking, nb.QueueType);
            Assert.Equal("PKB-2026-08812", nb.IdmsWorkOrderNo);
            Assert.False(nb.IsNewCustomer);

            var newCust = await mgr.CheckInAsync("D 9999 NEW");
            Assert.Equal("N-002", newCust.QueueNumber);
            Assert.Equal(QueueType.NonBooking, newCust.QueueType);
            Assert.True(newCust.IsNewCustomer);

            var completed = await mgr.CompleteNewCustomerAsync(newCust.Id, "Rahmat Hidayat", "0819000111", "Toyota Veloz", "Putih", CustomerType.Retail, "Dina Maharani");
            Assert.Equal("Rahmat Hidayat", completed.CustomerName);
        }
    }

    // TC-004: Duplicate Same-Day Check-In Rejection (E3)
    [Fact]
    public async Task TC004_DuplicateCheckInSameDay_E3_IsRejectedWithExistingNumber()
    {
        var (db, mgr) = CreateManager();
        using (db)
        {
            var first = await mgr.CheckInAsync("B 1234 XYZ");
            var ex = await Assert.ThrowsAsync<ServiceQueueException>(() => mgr.CheckInAsync("B1234XYZ"));
            Assert.Equal(409, ex.StatusCode);
            Assert.Equal("DUPLICATE_CHECKIN", ex.ErrorCode);
            Assert.Equal(first.QueueNumber, ex.ExistingQueueNumber);
        }
    }

    // TC-005 & THREAT-004: Pre-Call Edit Plate Allowed + Audit Log; Post-Call Blocked (E4)
    [Fact]
    public async Task TC005_THREAT004_EditPlate_E4_AllowedBeforeCall_BlockedAfterCall()
    {
        var (db, mgr) = CreateManager();
        using (db)
        {
            var q = await mgr.CheckInAsync("D 9999 NEW");
            var edited = await mgr.EditPlateAsync(q.Id, "D 9998 FIX", "Security Pos 1");
            Assert.Equal("D 9998 FIX", edited.PlateNumber);

            var audit = await db.QueueAuditLogs.FirstOrDefaultAsync(a => a.ServiceQueueId == q.Id && a.Action == "EditPlate");
            Assert.NotNull(audit);
            Assert.Equal("D 9999 NEW", audit.OldValue);
            Assert.Equal("D 9998 FIX", audit.NewValue);

            var saGeneral = await db.ServiceAdvisors.FirstAsync(a => !a.IsBookingOnly);
            await mgr.CallNextAsync(saGeneral.Id, q.Id);

            // Post-call edit MUST be rejected (THREAT-004 / E4)
            var ex = await Assert.ThrowsAsync<ServiceQueueException>(() => mgr.EditPlateAsync(q.Id, "D 1111 BAD", "Security"));
            Assert.Equal(400, ex.StatusCode);
            Assert.Equal("EDIT_PLATE_LOCKED", ex.ErrorCode);
        }
    }

    // TC-006 & THREAT-001: Booking Priority & Khusus Booking SA Restriction
    [Fact]
    public async Task TC006_THREAT001_BookingPriority_And_KhususBookingSaRestriction()
    {
        var (db, mgr) = CreateManager();
        using (db)
        {
            // Non-booking checks in FIRST, Booking checks in SECOND
            var nb = await mgr.CheckInAsync("B 2468 NBK");
            var bk = await mgr.CheckInAsync("B 1234 XYZ");

            var saBookingOnly = await db.ServiceAdvisors.FirstAsync(a => a.IsBookingOnly);
            var saGeneral = await db.ServiceAdvisors.FirstAsync(a => !a.IsBookingOnly);

            // THREAT-001: Booking-Only SA attempting to call Non-Booking ticket directly MUST get 403
            var forbidden = await Assert.ThrowsAsync<ServiceQueueException>(() => mgr.CallNextAsync(saBookingOnly.Id, nb.Id));
            Assert.Equal(403, forbidden.StatusCode);

            // CallNext by General SA MUST pick Booking FIRST despite Non-Booking checking in earlier
            var (called, ann) = await mgr.CallNextAsync(saGeneral.Id);
            Assert.Equal(bk.QueueNumber, called.QueueNumber);
            Assert.Contains("Nomor antrian B 1", ann.SpokenText);
            Assert.Contains($"meja {saGeneral.CounterNumber}", ann.SpokenText);
        }
    }

    // TC-007 & THREAT-005: Concurrency Lock E6 — 10 parallel SAs calling simultaneously on 1 ticket
    [Fact]
    public async Task TC007_THREAT005_ConcurrentCallNext_E6_AssignsExactlyOneAdvisor()
    {
        var (seedDb, seedMgr) = CreateManager();
        List<Guid> saIds;
        using (seedDb)
        {
            await seedMgr.CheckInAsync("B 1234 XYZ");
            saIds = await seedDb.ServiceAdvisors.Where(a => a.IsActive).Select(a => a.Id).ToListAsync();
        }

        var tasks = Enumerable.Range(0, 10).Select(i => Task.Run(async () =>
        {
            var (db, mgr) = CreateManager();
            using (db)
            {
                try
                {
                    var res = await mgr.CallNextAsync(saIds[i % saIds.Count]);
                    return (Success: true, QueueNumber: res.Queue.QueueNumber);
                }
                catch (ServiceQueueException)
                {
                    return (Success: false, QueueNumber: (string)null);
                }
            }
        }));

        var results = await Task.WhenAll(tasks);
        Assert.Equal(1, results.Count(r => r.Success));
        Assert.Equal(9, results.Count(r => !r.Success));
    }

    // TC-008: Full Status Lifecycle, Absent -> ClosingTime Auto NoShow (E5), Transfer SA (E8)
    [Fact]
    public async Task TC008_Lifecycle_AbsentNoShow_E5_And_TransferSA_E8()
    {
        var (db, mgr) = CreateManager();
        using (db)
        {
            var advisors = await db.ServiceAdvisors.OrderBy(a => a.CounterNumber).ToListAsync();
            var sa2 = advisors[1];
            var sa3 = advisors[2];

            // Ticket 1: Absent -> Recallable -> Auto NoShow at 17:00 (E5)
            var qAbsent = await mgr.CheckInAsync("B 1234 XYZ");
            await mgr.CallNextAsync(sa2.Id, qAbsent.Id);
            await mgr.MarkAbsentAsync(qAbsent.Id, sa2.Name);

            // Before closing time (16:59) -> still NOT NoShow
            var beforeClose = await mgr.RunClosingTimeNoShowJobAsync(false, mgr.LocalNow().Date.AddHours(16).AddMinutes(59));
            Assert.Equal(0, beforeClose);

            // At closing time (17:00) -> auto NoShow
            var atClose = await mgr.RunClosingTimeNoShowJobAsync(false, mgr.LocalNow().Date.AddHours(17));
            Assert.Equal(1, atClose);
            await db.Entry(qAbsent).ReloadAsync();
            Assert.Equal(QueueStatus.NoShow, qAbsent.QueueStatus);

            // Ticket 2: Call -> Transfer SA (E8) -> Start -> Finish
            var qWork = await mgr.CheckInAsync("B 4321 TUN");
            await mgr.CallNextAsync(sa2.Id, qWork.Id);
            var transferred = await mgr.TransferServiceAdvisorAsync(qWork.Id, sa3.Id, sa2.Name, "SA istirahat");
            Assert.Equal(sa3.Id, transferred.ServiceAdvisorId);
            Assert.Contains(db.QueueAuditLogs, a => a.ServiceQueueId == qWork.Id && a.Action == "TransferSA");

            var started = await mgr.StartServiceAsync(qWork.Id, sa3.Id);
            Assert.Equal(QueueStatus.OnProgress, started.QueueStatus);
            Assert.NotNull(started.WaitTimeMinutes);

            var finished = await mgr.FinishServiceAsync(qWork.Id, sa3.Name);
            Assert.Equal(QueueStatus.Finish, finished.QueueStatus);
            Assert.NotNull(finished.ServiceDurationMinutes);
        }
    }

    // TC-009 & THREAT-003: Gate Out Retail (QR Paid Mandatory) vs Fleet (No Payment Required)
    [Fact]
    public async Task TC009_THREAT003_GateOut_RetailQrPaid_Vs_FleetPlateAllowed()
    {
        var (db, mgr) = CreateManager();
        using (db)
        {
            var sa2 = await db.ServiceAdvisors.FirstAsync(a => !a.IsBookingOnly);

            // 1. Retail flow
            var retail = await mgr.CheckInAsync("B 1234 XYZ");
            await mgr.CallNextAsync(sa2.Id, retail.Id);
            await mgr.StartServiceAsync(retail.Id, sa2.Id);
            await mgr.FinishServiceAsync(retail.Id, sa2.Name);
            var (_, payAnn) = await mgr.CounterCallPaymentAsync(retail.Id, sa2.Name);
            Assert.Equal(AnnouncementType.PaymentCounterCall, payAnn.AnnouncementType);

            // THREAT-003: Unpaid Retail via Plate MUST be denied
            await Assert.ThrowsAsync<ServiceQueueException>(() => mgr.GateOutAsync(null, "B 1234 XYZ"));
            // Fake QR MUST be denied
            await Assert.ThrowsAsync<ServiceQueueException>(() => mgr.GateOutAsync("TRGP|FAKE|QR", null));

            // Mark paid -> Generate QR -> Retail via Plate STILL denied (must scan QR) -> Via QR SUCCEEDS
            var paid = await mgr.MarkPaidAndGenerateQrAsync(retail.Id, "Kasir");
            Assert.False(string.IsNullOrEmpty(paid.GatePassQrCode));
            await Assert.ThrowsAsync<ServiceQueueException>(() => mgr.GateOutAsync(null, "B 1234 XYZ"));

            var (gateOutRetail, _) = await mgr.GateOutAsync(paid.GatePassQrCode, null);
            Assert.Equal(QueueStatus.GateOut, gateOutRetail.QueueStatus);

            // Reusing same QR MUST be denied
            await Assert.ThrowsAsync<ServiceQueueException>(() => mgr.GateOutAsync(paid.GatePassQrCode, null));

            // 2. Fleet flow (allowed Gate Out via plate without payment)
            var fleet = await mgr.CheckInAsync("B 7777 FLT");
            await mgr.CallNextAsync(sa2.Id, fleet.Id);
            await mgr.StartServiceAsync(fleet.Id, sa2.Id);
            await mgr.FinishServiceAsync(fleet.Id, sa2.Name);

            var (gateOutFleet, msg) = await mgr.GateOutAsync(null, "B 7777 FLT");
            Assert.Equal(QueueStatus.GateOut, gateOutFleet.QueueStatus);
            Assert.Contains("Fleet", msg);
        }
    }

    // TC-010: IDMS Outage Fallback & Auto-Retry Sync (E7)
    [Fact]
    public async Task TC010_IdmsOutage_E7_CreatesLocalQueue_AndAutoRetriesOnRecovery()
    {
        var (db, mgr) = CreateManager();
        using (db)
        {
            _idmsGateway.IsSimulatedDown = true;

            var q = await mgr.CheckInAsync("B 1234 XYZ");
            Assert.Equal(QueueType.NonBooking, q.QueueType);
            Assert.True(q.IsUnverified);
            Assert.Equal(IdmsSyncStatus.PendingSync, q.IdmsSyncStatus);

            // Recover IDMS & run retry job
            _idmsGateway.IsSimulatedDown = false;
            var synced = await mgr.RunIdmsRetrySyncJobAsync();
            Assert.Equal(1, synced);

            await db.Entry(q).ReloadAsync();
            Assert.Equal(IdmsSyncStatus.Synced, q.IdmsSyncStatus);
            Assert.False(q.IsUnverified);
            Assert.False(string.IsNullOrEmpty(q.IdmsServiceQueueId));
        }
    }

    // TC-011: Daily Reset 00:00 (E9) & Per-SA KPI Report
    [Fact]
    public async Task TC011_DailyReset_E9_And_KpiReportPerSa()
    {
        var (db, mgr) = CreateManager();
        using (db)
        {
            var yesterday = mgr.LocalNow().AddDays(-1);
            var oldTicket = await mgr.CheckInAsync("B 1234 XYZ", "TR-JKT01", "Security", yesterday);
            Assert.Equal("B-001", oldTicket.QueueNumber);

            // Midnight reset closes yesterday's waiting ticket as Cancelled
            var closedCount = await mgr.RunDailyResetJobAsync(false, mgr.LocalNow());
            Assert.Equal(1, closedCount);
            await db.Entry(oldTicket).ReloadAsync();
            Assert.Equal(QueueStatus.Cancelled, oldTicket.QueueStatus);

            // Today's counter starts fresh at B-001
            var todayTicket = await mgr.CheckInAsync("B 1234 XYZ");
            Assert.Equal("B-001", todayTicket.QueueNumber);

            var sa2 = await db.ServiceAdvisors.FirstAsync(a => !a.IsBookingOnly);
            await mgr.CallNextAsync(sa2.Id, todayTicket.Id);
            await mgr.StartServiceAsync(todayTicket.Id, sa2.Id);
            await mgr.FinishServiceAsync(todayTicket.Id, sa2.Name);

            var kpi = await mgr.GetKpiReportAsync();
            Assert.Equal(1, kpi.TotalQueues);
            Assert.Equal(1, kpi.BookingCount);
            var saKpi = kpi.PerServiceAdvisor.First(x => x.ServiceAdvisorId == sa2.Id);
            Assert.Equal(1, saKpi.TotalHandled);
            Assert.Equal(1, saKpi.CompletedCount);
        }
    }

    // TC-012 & THREAT-002 & THREAT-006: Monitor TV Privacy (No PII) + Monotonic FIFO Voice Queue (E10) + Safe Normalization
    [Fact]
    public async Task TC012_THREAT002_THREAT006_TvMonitorNoPii_And_FifoVoiceQueue_E10()
    {
        var (db, mgr) = CreateManager();
        using (db)
        {
            var sa2 = await db.ServiceAdvisors.FirstAsync(a => a.SaCode == "SA-02");
            var sa3 = await db.ServiceAdvisors.FirstAsync(a => a.SaCode == "SA-03");

            var q1 = await mgr.CheckInAsync("B 1234 XYZ"); // Budi Santoso, 0812-8801-1234, MHKM5FA3JPK012345

            // THREAT-006: Overlong XSS script payload is rejected outright
            await Assert.ThrowsAsync<ServiceQueueException>(() => mgr.CheckInAsync("<script>alert(1)</script> B 4321 TUN"));

            // THREAT-006: Special HTML characters inside plate are stripped/sanitized
            var q2 = await mgr.CheckInAsync("<b>B 4321 TUN");
            Assert.DoesNotContain("<", q2.PlateNumber);
            Assert.DoesNotContain(">", q2.PlateNumber);

            var (_, ann1) = await mgr.CallNextAsync(sa2.Id, q1.Id);
            var (_, ann2) = await mgr.CallNextAsync(sa3.Id, q2.Id);

            // E10: Monotonic FIFO sequence numbers
            Assert.True(ann2.SequenceNo > ann1.SequenceNo);

            // THREAT-002 / NFR-004: Monitor TV payload MUST NOT expose IDMS PII
            var tvState = await mgr.GetTvMonitorStateAsync();
            var rawJson = JsonSerializer.Serialize(tvState);

            Assert.Contains("B-001", rawJson);
            Assert.DoesNotContain("Budi Santoso", rawJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("0812-8801-1234", rawJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("MHKM5FA3JPK012345", rawJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Avanza", rawJson, StringComparison.OrdinalIgnoreCase);
        }
    }

    // TC-013: System Health & Observability Check (Healthy vs Degraded during IDMS Outage E7)
    [Fact]
    public async Task TC013_HealthEndpoint_ReportsHealthyAndDegradedAccurately()
    {
        var (db, mgr) = CreateManager();
        using (db)
        {
            var controller = new TunasRidean.ServiceQueue.Host.Controllers.ServiceQueueController(mgr, db, _idmsGateway)
            {
                ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext
                {
                    HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { TraceIdentifier = "trace-health-01" }
                }
            };

            var healthyResult = await controller.GetHealth(CancellationToken.None) as Microsoft.AspNetCore.Mvc.OkObjectResult;
            Assert.NotNull(healthyResult);
            var healthyJson = JsonSerializer.Serialize(healthyResult.Value);
            Assert.Contains("\"status\":\"Healthy\"", healthyJson);
            Assert.Contains("trace-health-01", healthyJson);

            _idmsGateway.IsSimulatedDown = true;
            var degradedResult = await controller.GetHealth(CancellationToken.None) as Microsoft.AspNetCore.Mvc.OkObjectResult;
            Assert.NotNull(degradedResult);
            var degradedJson = JsonSerializer.Serialize(degradedResult.Value);
            Assert.Contains("\"status\":\"Degraded\"", degradedJson);
        }
    }

    public void Dispose()
    {
        _connection?.Dispose();
    }

    private sealed class DummyHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private sealed class DummyHubContext : IHubContext<QueueHub>
    {
        public IHubClients Clients { get; } = new DummyClients();
        public IGroupManager Groups => null;

        private sealed class DummyClients : IHubClients
        {
            private static readonly IClientProxy Proxy = new DummyProxy();
            public IClientProxy All => Proxy;
            public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => Proxy;
            public IClientProxy Client(string connectionId) => Proxy;
            public IClientProxy Clients(IReadOnlyList<string> connectionIds) => Proxy;
            public IClientProxy Group(string groupName) => Proxy;
            public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => Proxy;
            public IClientProxy Groups(IReadOnlyList<string> groupNames) => Proxy;
            public IClientProxy User(string userId) => Proxy;
            public IClientProxy Users(IReadOnlyList<string> userIds) => Proxy;
        }

        private sealed class DummyProxy : IClientProxy
        {
            public Task SendCoreAsync(string method, object[] args, CancellationToken cancellationToken = default) => Task.CompletedTask;
        }
    }
}
