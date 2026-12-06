using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BoardGameJournal.Data;

/// <summary>Фабрика для команд `dotnet ef migrations` / `dotnet ef database update`.</summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=boardgames-design.db")
            .Options;

        return new AppDbContext(options);
    }
}
