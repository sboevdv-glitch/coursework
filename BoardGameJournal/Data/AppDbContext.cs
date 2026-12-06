using BoardGameJournal.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardGameJournal.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<BoardGame> Games => Set<BoardGame>();

    public DbSet<Player> Players => Set<Player>();

    public DbSet<GameSession> GameSessions => Set<GameSession>();

    public DbSet<SessionParticipant> SessionParticipants => Set<SessionParticipant>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Category>(entity =>
        {
            entity.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(80)
                .UseCollation("NOCASE");

            entity.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<BoardGame>(entity =>
        {
            entity.Property(x => x.Title).IsRequired().HasMaxLength(160);
            entity.Property(x => x.Description).HasMaxLength(2000);

            entity.HasOne(x => x.Category)
                .WithMany(x => x.Games)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => x.Title);

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_Games_PlayerRange",
                    "\"MinPlayers\" >= 1 AND \"MaxPlayers\" >= \"MinPlayers\"");
                table.HasCheckConstraint(
                    "CK_Games_ExpectedDuration",
                    "\"ExpectedDurationMinutes\" > 0");
            });
        });

        modelBuilder.Entity<Player>(entity =>
        {
            entity.Property(x => x.DisplayName).IsRequired().HasMaxLength(120);
            entity.Property(x => x.Nickname).IsRequired().HasMaxLength(60);
            entity.Property(x => x.NormalizedNickname).IsRequired().HasMaxLength(60);

            entity.HasIndex(x => x.NormalizedNickname).IsUnique();
        });

        modelBuilder.Entity<GameSession>(entity =>
        {
            entity.Property(x => x.Notes).HasMaxLength(2000);

            entity.HasOne(x => x.Game)
                .WithMany(x => x.Sessions)
                .HasForeignKey(x => x.GameId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => x.PlayedAtUtc);

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_Sessions_PlayerSnapshot",
                    "\"MinPlayersAtPlay\" >= 1 AND \"MaxPlayersAtPlay\" >= \"MinPlayersAtPlay\"");
                table.HasCheckConstraint(
                    "CK_Sessions_Duration",
                    "\"DurationMinutes\" IS NULL OR \"DurationMinutes\" > 0");
            });
        });

        modelBuilder.Entity<SessionParticipant>(entity =>
        {
            entity.HasKey(x => new { x.SessionId, x.PlayerId });

            entity.HasOne(x => x.Session)
                .WithMany(x => x.Participants)
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Player)
                .WithMany(x => x.Participations)
                .HasForeignKey(x => x.PlayerId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
