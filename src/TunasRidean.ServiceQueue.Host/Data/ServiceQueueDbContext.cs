using Microsoft.EntityFrameworkCore;
using TunasRidean.ServiceQueue.Domain.Entities;

namespace TunasRidean.ServiceQueue.Host.Data;

public class ServiceQueueDbContext : DbContext
{
    public ServiceQueueDbContext(DbContextOptions<ServiceQueueDbContext> options) : base(options) { }

    public DbSet<BranchConfig> Branches => Set<BranchConfig>();
    public DbSet<ServiceAdvisor> ServiceAdvisors => Set<ServiceAdvisor>();
    public DbSet<QueueCounter> QueueCounters => Set<QueueCounter>();
    public DbSet<ServiceQueueRecord> ServiceQueues => Set<ServiceQueueRecord>();
    public DbSet<QueueAuditLog> QueueAuditLogs => Set<QueueAuditLog>();
    public DbSet<VoiceAnnouncement> VoiceAnnouncements => Set<VoiceAnnouncement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BranchConfig>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.BranchCode).IsUnique();
        });

        modelBuilder.Entity<ServiceAdvisor>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.BranchId, x.SaCode }).IsUnique();
        });

        modelBuilder.Entity<QueueCounter>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.BranchId, x.QueueDate, x.QueueType }).IsUnique();
            e.Property(x => x.RowVersion).IsConcurrencyToken();
        });

        modelBuilder.Entity<ServiceQueueRecord>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.BranchId, x.QueueDate, x.QueueNumber }).IsUnique();
            e.HasIndex(x => new { x.BranchId, x.QueueDate, x.NormalizedPlateNumber });
            e.HasIndex(x => x.GatePassQrCode);
            e.Property(x => x.RowVersion).IsConcurrencyToken();
        });

        modelBuilder.Entity<QueueAuditLog>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ServiceQueueId);
            e.HasIndex(x => x.Timestamp);
        });

        modelBuilder.Entity<VoiceAnnouncement>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.SequenceNo);
        });
    }
}

