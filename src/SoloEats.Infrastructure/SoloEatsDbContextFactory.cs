using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SoloEats.Infrastructure;

/// <summary>Design-time factory for `dotnet ef` tooling; connection string is replaced at runtime.</summary>
public class SoloEatsDbContextFactory : IDesignTimeDbContextFactory<SoloEatsDbContext>
{
    public SoloEatsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SoloEatsDbContext>()
            .UseNpgsql("Host=localhost;Database=soloates_design;Username=postgres;Password=design")
            .Options;
        return new SoloEatsDbContext(options);
    }
}
