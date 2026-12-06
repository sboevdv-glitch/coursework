using BoardGameJournal.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace BoardGameJournal.Tests;

public sealed class TestDatabase : IDisposable
{
    public TestDatabase()
    {
        DatabasePath = Path.Combine(Path.GetTempPath(), $"boardgamejournal_{Guid.NewGuid():N}.db");
        Options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={DatabasePath}")
            .Options;

        Factory = new TestDbContextFactory(Options);

        using var context = Factory.CreateDbContext();
        context.Database.EnsureCreated();
    }

    public string DatabasePath { get; }

    public DbContextOptions<AppDbContext> Options { get; }

    public TestDbContextFactory Factory { get; }

    public AppDbContext CreateContext() => new(Options);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(DatabasePath))
        {
            try
            {
                File.Delete(DatabasePath);
            }
            catch (IOException)
            {
                // Временный файл будет очищен ОС позже.
            }
        }
    }
}

public sealed class TestDbContextFactory : IDbContextFactory<AppDbContext>
{
    private readonly DbContextOptions<AppDbContext> _options;

    public TestDbContextFactory(DbContextOptions<AppDbContext> options)
    {
        _options = options;
    }

    public AppDbContext CreateDbContext() => new(_options);
}
