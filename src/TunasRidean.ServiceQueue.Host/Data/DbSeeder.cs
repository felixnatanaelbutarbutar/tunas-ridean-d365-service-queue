using Microsoft.EntityFrameworkCore;
using TunasRidean.ServiceQueue.Domain.Entities;

namespace TunasRidean.ServiceQueue.Host.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(ServiceQueueDbContext db)
    {
        await db.Database.EnsureCreatedAsync();

        var branch = await db.Branches.FirstOrDefaultAsync(b => b.BranchCode == "TR-JKT01");
        if (branch == null)
        {
            branch = new BranchConfig
            {
                BranchCode = "TR-JKT01",
                Name = "Tunas Toyota Kebayoran Lama",
                ClosingTime = "17:00",
                BookingToleranceDays = 3,
                MonitorCount = 2,
                VoiceLanguage = "id-ID",
                VoiceRate = 0.95,
                VoicePitch = 1.0,
                IsActive = true
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
        }

        if (!await db.ServiceAdvisors.AnyAsync(a => a.BranchId == branch.Id))
        {
            db.ServiceAdvisors.AddRange(new[]
            {
                new ServiceAdvisor
                {
                    BranchId = branch.Id,
                    SaCode = "SA-01",
                    Name = "Rizky Pratama",
                    Email = "rizky.pratama@tunasridean.co.id",
                    CounterNumber = 1,
                    IsBookingOnly = true,
                    IsActive = true
                },
                new ServiceAdvisor
                {
                    BranchId = branch.Id,
                    SaCode = "SA-02",
                    Name = "Dina Maharani",
                    Email = "dina.maharani@tunasridean.co.id",
                    CounterNumber = 2,
                    IsBookingOnly = false,
                    IsActive = true
                },
                new ServiceAdvisor
                {
                    BranchId = branch.Id,
                    SaCode = "SA-03",
                    Name = "Fajar Nugroho",
                    Email = "fajar.nugroho@tunasridean.co.id",
                    CounterNumber = 3,
                    IsBookingOnly = false,
                    IsActive = true
                },
                new ServiceAdvisor
                {
                    BranchId = branch.Id,
                    SaCode = "SA-04",
                    Name = "Surya Wijaya",
                    Email = "surya.wijaya@tunasridean.co.id",
                    CounterNumber = 4,
                    IsBookingOnly = false,
                    IsActive = true
                }
            });
            await db.SaveChangesAsync();
        }
    }
}
