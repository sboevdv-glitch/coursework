using BoardGameJournal.Data;
using BoardGameJournal.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardGameJournal.Data;

/// <summary>Однократное заполнение пустой учебной базы вымышленными примерами.</summary>
public static class DatabaseSeeder
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        if (await db.Categories.AnyAsync(cancellationToken))
        {
            return;
        }

        var strategies = new Category { Name = "Стратегии" };
        var party = new Category { Name = "Вечеринки" };
        var cooperative = new Category { Name = "Кооперативные" };
        db.Categories.AddRange(strategies, party, cooperative);

        var carcassonne = new BoardGame
        {
            Category = strategies,
            Title = "Каркассон",
            MinPlayers = 2,
            MaxPlayers = 5,
            ExpectedDurationMinutes = 45,
            Description = "Выкладывание тайлов и захват территорий. Учебная запись для демонстрации каталога."
        };

        var dixit = new BoardGame
        {
            Category = party,
            Title = "Диксит",
            MinPlayers = 3,
            MaxPlayers = 6,
            ExpectedDurationMinutes = 30,
            Description = "Ассоциативная игра с картами. Несколько победителей допустимы по правилам."
        };

        var pandemic = new BoardGame
        {
            Category = cooperative,
            Title = "Пандемия",
            MinPlayers = 2,
            MaxPlayers = 4,
            ExpectedDurationMinutes = 60,
            Description = "Кооперативная игра: участники выигрывают или проигрывают вместе."
        };

        var splendor = new BoardGame
        {
            Category = strategies,
            Title = "Сплэндор",
            MinPlayers = 2,
            MaxPlayers = 4,
            ExpectedDurationMinutes = 30,
            Description = "Экономическая стратегия о торговле драгоценными камнями."
        };

        db.Games.AddRange(carcassonne, dixit, pandemic, splendor);

        var anna = new Player
        {
            DisplayName = "Анна",
            Nickname = "anna",
            NormalizedNickname = "anna"
        };
        var boris = new Player
        {
            DisplayName = "Борис",
            Nickname = "boris",
            NormalizedNickname = "boris"
        };
        var viktor = new Player
        {
            DisplayName = "Виктор",
            Nickname = "viktor",
            NormalizedNickname = "viktor"
        };
        db.Players.AddRange(anna, boris, viktor);

        var now = DateTime.UtcNow;
        var firstSession = new GameSession
        {
            Game = carcassonne,
            PlayedAtUtc = now.AddDays(-14),
            DurationMinutes = 50,
            Notes = "Первая партия в новой компании.",
            MinPlayersAtPlay = 2,
            MaxPlayersAtPlay = 5,
            Participants =
            {
                new SessionParticipant { Player = anna, Score = 45, IsWinner = false },
                new SessionParticipant { Player = boris, Score = 52, IsWinner = true },
                new SessionParticipant { Player = viktor, Score = 50, IsWinner = false }
            }
        };

        var secondSession = new GameSession
        {
            Game = dixit,
            PlayedAtUtc = now.AddDays(-7),
            DurationMinutes = 35,
            Notes = "Победителя отметили вручную.",
            MinPlayersAtPlay = 3,
            MaxPlayersAtPlay = 6,
            Participants =
            {
                new SessionParticipant { Player = anna, Score = null, IsWinner = true },
                new SessionParticipant { Player = boris, Score = null, IsWinner = false },
                new SessionParticipant { Player = viktor, Score = null, IsWinner = false }
            }
        };

        var thirdSession = new GameSession
        {
            Game = pandemic,
            PlayedAtUtc = now.AddDays(-3),
            DurationMinutes = 65,
            Notes = "Кооперативная победа: отмечены все участники.",
            MinPlayersAtPlay = 2,
            MaxPlayersAtPlay = 4,
            Participants =
            {
                new SessionParticipant { Player = anna, Score = null, IsWinner = true },
                new SessionParticipant { Player = viktor, Score = null, IsWinner = true }
            }
        };

        var fourthSession = new GameSession
        {
            Game = carcassonne,
            PlayedAtUtc = now.AddDays(-1),
            DurationMinutes = 40,
            Notes = null,
            MinPlayersAtPlay = 2,
            MaxPlayersAtPlay = 5,
            Participants =
            {
                new SessionParticipant { Player = anna, Score = 60, IsWinner = true },
                new SessionParticipant { Player = boris, Score = 58, IsWinner = false }
            }
        };

        db.GameSessions.AddRange(firstSession, secondSession, thirdSession, fourthSession);

        await db.SaveChangesAsync(cancellationToken);
    }
}
