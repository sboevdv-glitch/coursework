using BoardGameJournal.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BoardGameJournal.Tests;

public class ServiceIntegrationTests : IDisposable
{
    private readonly TestDatabase _database;
    private readonly CategoryService _categories;
    private readonly GameService _games;
    private readonly PlayerService _players;
    private readonly SessionService _sessions;
    private readonly StatisticsService _statistics;

    public ServiceIntegrationTests()
    {
        _database = new TestDatabase();
        _categories = new CategoryService(_database.Factory);
        _games = new GameService(_database.Factory);
        _players = new PlayerService(_database.Factory);
        _sessions = new SessionService(_database.Factory);
        _statistics = new StatisticsService(_database.Factory);
    }

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task FullScenario_PersistsSessionAndReadsItBack()
    {
        var seed = await SeedAsync();

        var sessionId = await _sessions.SaveAsync(new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddDays(-1),
            DurationMinutes = 45,
            Notes = "Тестовая партия",
            Participants =
            {
                new ParticipantInput(seed.AnnaId, 45, false),
                new ParticipantInput(seed.BorisId, 52, true),
                new ParticipantInput(seed.ViktorId, null, false)
            }
        });

        await using var db = _database.CreateContext();
        var session = await db.GameSessions
            .Include(s => s.Participants)
            .SingleAsync(s => s.Id == sessionId);

        Assert.Equal(3, session.Participants.Count);
        Assert.Equal(2, session.MinPlayersAtPlay);
        Assert.Equal(4, session.MaxPlayersAtPlay);
        Assert.True(Math.Abs((session.PlayedAtUtc - DateTime.Now.AddDays(-1).ToUniversalTime()).TotalMinutes) < 2);

        var history = await _sessions.GetHistoryAsync(new SessionFilter());
        var item = Assert.Single(history);
        Assert.Equal(seed.GameId, item.GameId);
        Assert.Contains("Анна", item.ParticipantsText);
        Assert.Equal("Борис", item.WinnersText);
        Assert.Equal(3, item.ParticipantCount);
    }

    [Fact]
    public async Task PlayerService_RejectsDuplicateNormalizedNickname()
    {
        await _players.SaveAsync(new PlayerSaveRequest(null, "Анна", "anna"));

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            _players.SaveAsync(new PlayerSaveRequest(null, "Другая Анна", "  ANNA  ")));

        Assert.Contains("уже используется", exception.Message);
    }

    [Fact]
    public async Task SaveSession_RejectsParticipantCountOutsideRange()
    {
        var seed = await SeedAsync();
        var tooFew = new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddHours(-2),
            Participants = { new ParticipantInput(seed.AnnaId, null, false) }
        };

        var exception = await Assert.ThrowsAsync<ValidationException>(() => _sessions.SaveAsync(tooFew));
        Assert.Contains("не меньше", exception.Message);

        var tooMany = new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddHours(-2),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.BorisId, null, false),
                new ParticipantInput(seed.ViktorId, null, false),
                new ParticipantInput(seed.DmitryId, null, false),
                new ParticipantInput(await CreatePlayerAsync("Елена", "elena"), null, false)
            }
        };

        var tooManyException = await Assert.ThrowsAsync<ValidationException>(() => _sessions.SaveAsync(tooMany));
        Assert.Contains("не больше", tooManyException.Message);
    }

    [Fact]
    public async Task SaveSession_RejectsDuplicatePlayersAndFutureDate()
    {
        var seed = await SeedAsync();

        var duplicate = new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddHours(-1),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.AnnaId, 10, true),
                new ParticipantInput(seed.BorisId, null, false)
            }
        };

        var duplicateException = await Assert.ThrowsAsync<ValidationException>(() => _sessions.SaveAsync(duplicate));
        Assert.Contains("несколько раз", duplicateException.Message);

        var future = new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddDays(1),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.BorisId, null, false)
            }
        };

        var futureException = await Assert.ThrowsAsync<ValidationException>(() => _sessions.SaveAsync(future));
        Assert.Contains("будущее", futureException.Message);
    }

    [Fact]
    public async Task UpdateSession_ReplacesParticipantsWithoutKeyConflict()
    {
        var seed = await SeedAsync();
        var sessionId = await _sessions.SaveAsync(new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddDays(-2),
            DurationMinutes = 30,
            Participants =
            {
                new ParticipantInput(seed.AnnaId, 10, false),
                new ParticipantInput(seed.BorisId, 11, true)
            }
        });

        await _sessions.SaveAsync(new SessionSaveRequest
        {
            Id = sessionId,
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddDays(-2),
            DurationMinutes = 55,
            Participants =
            {
                new ParticipantInput(seed.BorisId, 20, false),
                new ParticipantInput(seed.ViktorId, 21, true)
            }
        });

        var data = await _sessions.GetEditDataAsync(sessionId);
        Assert.NotNull(data);
        Assert.Equal(55, data!.DurationMinutes);
        Assert.Equal(2, data.Participants.Count);
        Assert.DoesNotContain(data.Participants, p => p.PlayerId == seed.AnnaId);
        Assert.Contains(data.Participants, p => p.PlayerId == seed.ViktorId && p.Score == 21 && p.IsWinner);
        Assert.Contains(data.Participants, p => p.PlayerId == seed.BorisId && p.Score == 20 && !p.IsWinner);
    }

    [Fact]
    public async Task ArchivedPlayer_CannotBeAddedToNewSessionButStaysInOldOne()
    {
        var seed = await SeedAsync();
        var sessionId = await _sessions.SaveAsync(new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddDays(-1),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.BorisId, null, false)
            }
        });

        await _players.SetArchivedAsync(seed.BorisId, true);

        var newSession = new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddHours(-3),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.BorisId, null, false)
            }
        };

        var exception = await Assert.ThrowsAsync<ValidationException>(() => _sessions.SaveAsync(newSession));
        Assert.Contains("Архивного", exception.Message);

        // Редактирование старой встречи с уже участвовавшим архивным игроком разрешено.
        await _sessions.SaveAsync(new SessionSaveRequest
        {
            Id = sessionId,
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddDays(-1),
            Notes = "Обновлено после архивирования игрока",
            Participants =
            {
                new ParticipantInput(seed.AnnaId, 5, false),
                new ParticipantInput(seed.BorisId, 7, true)
            }
        });

        var data = await _sessions.GetEditDataAsync(sessionId);
        Assert.Contains(data!.Participants, p => p.PlayerId == seed.BorisId && p.IsArchived);
    }

    [Fact]
    public async Task ArchivedGame_RejectsNewSession()
    {
        var seed = await SeedAsync();
        await _games.SetArchivedAsync(seed.GameId, true);

        var request = new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddHours(-2),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.BorisId, null, false)
            }
        };

        var exception = await Assert.ThrowsAsync<ValidationException>(() => _sessions.SaveAsync(request));
        Assert.Contains("архивной", exception.Message);
    }

    [Fact]
    public async Task HistoricalSession_KeepsPlayerRangeSnapshotWhenGameChanges()
    {
        var seed = await SeedAsync(minPlayers: 2, maxPlayers: 4);
        var sessionId = await _sessions.SaveAsync(new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddDays(-1),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.BorisId, null, false),
                new ParticipantInput(seed.ViktorId, null, false)
            }
        });

        // Сужаем диапазон игры после записи встречи.
        await _games.SaveAsync(new GameSaveRequest(
            seed.GameId,
            seed.CategoryId,
            "Каркассон",
            2,
            2,
            45,
            null));

        // Старая встреча проверяется по снимку 2-4 и сохраняется с тремя участниками.
        await _sessions.SaveAsync(new SessionSaveRequest
        {
            Id = sessionId,
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddDays(-1),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, 1, false),
                new ParticipantInput(seed.BorisId, 2, true),
                new ParticipantInput(seed.ViktorId, 3, false)
            }
        });

        await using (var db = _database.CreateContext())
        {
            var session = await db.GameSessions.SingleAsync(s => s.Id == sessionId);
            Assert.Equal(2, session.MinPlayersAtPlay);
            Assert.Equal(4, session.MaxPlayersAtPlay);
        }

        var newSession = new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddHours(-5),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.BorisId, null, false),
                new ParticipantInput(seed.ViktorId, null, false)
            }
        };

        await Assert.ThrowsAsync<ValidationException>(() => _sessions.SaveAsync(newSession));
    }

    [Fact]
    public async Task Statistics_CountSessionsNotParticipantRows()
    {
        var seed = await SeedAsync();
        var secondGameId = await _games.SaveAsync(new GameSaveRequest(
            null,
            seed.CategoryId,
            "Диксит",
            3,
            6,
            30,
            null));

        await _sessions.SaveAsync(new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddDays(-5),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.BorisId, null, true)
            }
        });

        await _sessions.SaveAsync(new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddDays(-2),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.BorisId, null, false),
                new ParticipantInput(seed.ViktorId, null, true)
            }
        });

        await _sessions.SaveAsync(new SessionSaveRequest
        {
            GameId = secondGameId,
            PlayedAtLocal = DateTime.Now.AddDays(-1),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, true),
                new ParticipantInput(seed.BorisId, null, false),
                new ParticipantInput(seed.ViktorId, null, false)
            }
        });

        var snapshot = await _statistics.GetSnapshotAsync();

        Assert.Equal(2, snapshot.TotalGames);
        Assert.Equal(4, snapshot.TotalPlayers);
        Assert.Equal(3, snapshot.TotalSessions);

        var carcassonne = Assert.Single(snapshot.Games, g => g.Title == "Каркассон");
        Assert.Equal(2, carcassonne.SessionsCount);
        Assert.NotNull(carcassonne.LastPlayedLocal);

        var anna = Assert.Single(snapshot.Players, p => p.Nickname == "anna");
        Assert.Equal(3, anna.Participations);
        Assert.Equal(1, anna.Wins);

        var boris = Assert.Single(snapshot.Players, p => p.Nickname == "boris");
        Assert.Equal(3, boris.Participations);
        Assert.Equal(1, boris.Wins);
    }

    [Fact]
    public async Task HistoryFilter_CombinesGamePlayerAndDate()
    {
        var seed = await SeedAsync();
        var secondGameId = await _games.SaveAsync(new GameSaveRequest(
            null,
            seed.CategoryId,
            "Диксит",
            3,
            6,
            30,
            null));

        await _sessions.SaveAsync(new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Today.AddDays(-10).AddHours(19),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.BorisId, null, true),
                new ParticipantInput(seed.ViktorId, null, false)
            }
        });

        await _sessions.SaveAsync(new SessionSaveRequest
        {
            GameId = secondGameId,
            PlayedAtLocal = DateTime.Today.AddDays(-2).AddHours(20),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, true),
                new ParticipantInput(seed.ViktorId, null, false),
                new ParticipantInput(seed.DmitryId, null, false)
            }
        });

        var byPlayer = await _sessions.GetHistoryAsync(new SessionFilter(PlayerId: seed.BorisId));
        Assert.Single(byPlayer);

        var byGame = await _sessions.GetHistoryAsync(new SessionFilter(GameId: secondGameId));
        Assert.Single(byGame);

        var byPeriod = await _sessions.GetHistoryAsync(new SessionFilter(
            FromDate: DateTime.Today.AddDays(-3),
            ToDate: DateTime.Today.AddDays(-1)));
        Assert.Single(byPeriod);

        var byDateBoundaries = await _sessions.GetHistoryAsync(new SessionFilter(
            FromDate: DateTime.Today.AddDays(-2),
            ToDate: DateTime.Today.AddDays(-2)));
        Assert.Single(byDateBoundaries);

        var combined = await _sessions.GetHistoryAsync(new SessionFilter(
            GameId: secondGameId,
            PlayerId: seed.ViktorId,
            FromDate: DateTime.Today.AddDays(-3),
            ToDate: DateTime.Today));
        Assert.Single(combined);
    }

    [Fact]
    public async Task DeleteSession_CascadesParticipants_AndStatisticsShrink()
    {
        var seed = await SeedAsync();
        var sessionId = await _sessions.SaveAsync(new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddDays(-1),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.BorisId, null, true)
            }
        });

        await _sessions.DeleteAsync(sessionId);

        await using var db = _database.CreateContext();
        Assert.Empty(await db.GameSessions.ToListAsync());
        Assert.Empty(await db.SessionParticipants.ToListAsync());

        var snapshot = await _statistics.GetSnapshotAsync();
        Assert.Equal(0, snapshot.TotalSessions);
    }

    [Fact]
    public async Task DatabaseCompositeKey_RejectsDuplicateParticipantRows()
    {
        var seed = await SeedAsync();
        var sessionId = await _sessions.SaveAsync(new SessionSaveRequest
        {
            GameId = seed.GameId,
            PlayedAtLocal = DateTime.Now.AddDays(-1),
            Participants =
            {
                new ParticipantInput(seed.AnnaId, null, false),
                new ParticipantInput(seed.BorisId, null, false)
            }
        });

        await using var db = _database.CreateContext();

        const string sql = """
            INSERT INTO "SessionParticipants" ("SessionId", "PlayerId", "Score", "IsWinner")
            VALUES ({0}, {1}, NULL, 0)
            """;

        await db.Database.ExecuteSqlRawAsync(sql, sessionId, seed.ViktorId);

        await Assert.ThrowsAsync<SqliteException>(() =>
            db.Database.ExecuteSqlRawAsync(sql, sessionId, seed.ViktorId));
    }

    [Fact]
    public async Task CategoryWithGamesCannotBeDeleted()
    {
        var seed = await SeedAsync();

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            _categories.DeleteAsync(seed.CategoryId));

        Assert.Contains("Нельзя удалить", exception.Message);
    }

    [Fact]
    public async Task GameSearch_IsCaseInsensitiveForCyrillic()
    {
        await SeedAsync();

        var found = await _games.GetCatalogAsync(includeArchived: false, search: "каркас");
        Assert.Single(found);

        var byCategory = await _games.GetCatalogAsync(includeArchived: false, search: "стратег");
        Assert.Single(byCategory);

        var missing = await _games.GetCatalogAsync(includeArchived: false, search: "несуществующая");
        Assert.Empty(missing);
    }

    [Fact]
    public async Task ArchivedPlayer_DisappearsFromActiveOptions()
    {
        var seed = await SeedAsync();
        await _players.SetArchivedAsync(seed.BorisId, true);

        var active = await _players.GetOptionsAsync(includeArchived: false);
        var all = await _players.GetOptionsAsync(includeArchived: true);

        Assert.DoesNotContain(active, p => p.Id == seed.BorisId);
        Assert.Contains(all, p => p.Id == seed.BorisId && p.IsArchived);
    }

    private async Task<Seed> SeedAsync(int minPlayers = 2, int maxPlayers = 4)
    {
        var categoryId = await _categories.CreateAsync("Стратегии");
        var gameId = await _games.SaveAsync(new GameSaveRequest(
            null,
            categoryId,
            "Каркассон",
            minPlayers,
            maxPlayers,
            45,
            "Учебная игра"));

        var annaId = await CreatePlayerAsync("Анна", "anna");
        var borisId = await CreatePlayerAsync("Борис", "boris");
        var viktorId = await CreatePlayerAsync("Виктор", "viktor");
        var dmitryId = await CreatePlayerAsync("Дмитрий", "dmitry");

        return new Seed(categoryId, gameId, annaId, borisId, viktorId, dmitryId);
    }

    private Task<int> CreatePlayerAsync(string displayName, string nickname)
    {
        return _players.SaveAsync(new PlayerSaveRequest(null, displayName, nickname));
    }

    private sealed record Seed(
        int CategoryId,
        int GameId,
        int AnnaId,
        int BorisId,
        int ViktorId,
        int DmitryId);
}
