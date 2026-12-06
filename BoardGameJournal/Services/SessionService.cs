using BoardGameJournal.Data;
using BoardGameJournal.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardGameJournal.Services;

public class SessionService
{
    private readonly IDbContextFactory<AppDbContext> _factory;

    public SessionService(IDbContextFactory<AppDbContext> factory)
    {
        _factory = factory;
    }

    public async Task<List<SessionListItem>> GetHistoryAsync(
        SessionFilter filter,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);

        var query = db.GameSessions
            .AsNoTracking()
            .Include(s => s.Game)
            .Include(s => s.Participants)
            .ThenInclude(p => p.Player)
            .AsQueryable();

        if (filter.GameId is > 0)
        {
            query = query.Where(s => s.GameId == filter.GameId);
        }

        if (filter.PlayerId is > 0)
        {
            query = query.Where(s => s.Participants.Any(p => p.PlayerId == filter.PlayerId));
        }

        if (filter.FromDate.HasValue)
        {
            var fromUtc = ToUtc(filter.FromDate.Value.Date);
            query = query.Where(s => s.PlayedAtUtc >= fromUtc);
        }

        if (filter.ToDate.HasValue)
        {
            var toUtc = ToUtc(filter.ToDate.Value.Date.AddDays(1));
            query = query.Where(s => s.PlayedAtUtc < toUtc);
        }

        var sessions = await query
            .OrderByDescending(s => s.PlayedAtUtc)
            .ToListAsync(cancellationToken);

        return sessions.Select(ToListItem).ToList();
    }

    public async Task<List<SessionCardItem>> GetForGameAsync(int gameId, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);

        var sessions = await db.GameSessions
            .AsNoTracking()
            .Include(s => s.Participants)
            .ThenInclude(p => p.Player)
            .Where(s => s.GameId == gameId)
            .OrderByDescending(s => s.PlayedAtUtc)
            .ToListAsync(cancellationToken);

        return sessions.Select(s => new SessionCardItem(
            s.Id,
            ToLocal(s.PlayedAtUtc),
            s.DurationMinutes,
            ParticipantsText(s.Participants),
            WinnersText(s.Participants),
            s.Notes)).ToList();
    }

    public async Task<SessionEditData?> GetEditDataAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);

        var session = await db.GameSessions
            .AsNoTracking()
            .Include(s => s.Participants)
            .ThenInclude(p => p.Player)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (session is null)
        {
            return null;
        }

        var participants = session.Participants
            .OrderBy(p => p.Player.DisplayName)
            .Select(p => new ParticipantEditData(
                p.PlayerId,
                p.Player.DisplayName,
                p.Player.Nickname,
                p.Player.IsArchived,
                p.Score,
                p.IsWinner))
            .ToList();

        return new SessionEditData(
            session.Id,
            session.GameId,
            ToLocal(session.PlayedAtUtc),
            session.DurationMinutes,
            session.Notes,
            session.MinPlayersAtPlay,
            session.MaxPlayersAtPlay,
            participants);
    }

    public async Task<int> SaveAsync(SessionSaveRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);

        var isNew = request.Id is null;
        GameSession? session = null;
        var originalGameId = 0;
        var existingPlayerIds = new HashSet<int>();

        if (!isNew)
        {
            session = await db.GameSessions
                .Include(s => s.Participants)
                .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken)
                ?? throw new ValidationException("Запись встречи не найдена.");

            originalGameId = session.GameId;
            existingPlayerIds = session.Participants.Select(p => p.PlayerId).ToHashSet();
        }

        var game = await db.Games.FirstOrDefaultAsync(g => g.Id == request.GameId, cancellationToken)
            ?? throw new ValidationException("Выбранная игра не найдена.");

        if (game.IsArchived && (isNew || originalGameId != game.Id))
        {
            throw new ValidationException("Нельзя записать встречу для архивной игры.");
        }

        var requestedIds = request.Participants.Select(p => p.PlayerId).Distinct().ToList();
        var players = await db.Players
            .Where(p => requestedIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var errors = new List<string>();
        if (players.Count != requestedIds.Count)
        {
            errors.Add("Один или несколько выбранных игроков не найдены.");
        }

        var participantsForValidation = request.Participants
            .Select(p => new ParticipantForValidation(
                p.PlayerId,
                players.TryGetValue(p.PlayerId, out var player) && player.IsArchived,
                existingPlayerIds.Contains(p.PlayerId)))
            .ToList();

        int minPlayers;
        int maxPlayers;
        if (!isNew && originalGameId == game.Id && session is not null)
        {
            // Для той же игры проверяем по снимку диапазона, записанному при создании встречи.
            minPlayers = session.MinPlayersAtPlay;
            maxPlayers = session.MaxPlayersAtPlay;
        }
        else
        {
            minPlayers = game.MinPlayers;
            maxPlayers = game.MaxPlayers;
        }

        var playedAtUtc = ToUtc(request.PlayedAtLocal);
        errors.AddRange(SessionRules.Validate(
            playedAtUtc,
            request.DurationMinutes,
            participantsForValidation,
            minPlayers,
            maxPlayers,
            DateTime.UtcNow));

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        if (isNew)
        {
            session = new GameSession { GameId = game.Id };
            db.GameSessions.Add(session);
        }
        else
        {
            session!.GameId = game.Id;
        }

        session!.PlayedAtUtc = playedAtUtc;
        session.DurationMinutes = request.DurationMinutes;
        session.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

        if (isNew || originalGameId != game.Id)
        {
            session.MinPlayersAtPlay = game.MinPlayers;
            session.MaxPlayersAtPlay = game.MaxPlayers;
        }

        var currentParticipants = session.Participants.ToDictionary(p => p.PlayerId);
        var selectedIds = request.Participants.Select(p => p.PlayerId).ToHashSet();

        foreach (var stale in session.Participants.Where(p => !selectedIds.Contains(p.PlayerId)).ToList())
        {
            session.Participants.Remove(stale);
        }

        foreach (var input in request.Participants)
        {
            if (currentParticipants.TryGetValue(input.PlayerId, out var existing))
            {
                existing.Score = input.Score;
                existing.IsWinner = input.IsWinner;
            }
            else
            {
                session.Participants.Add(new SessionParticipant
                {
                    PlayerId = input.PlayerId,
                    Score = input.Score,
                    IsWinner = input.IsWinner
                });
            }
        }

        // Один SaveChanges - одна транзакция: встреча и весь состав сохраняются вместе.
        await db.SaveChangesAsync(cancellationToken);
        return session.Id;
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);

        var session = await db.GameSessions
            .Include(s => s.Participants)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new ValidationException("Запись встречи не найдена.");

        db.GameSessions.Remove(session);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static SessionListItem ToListItem(GameSession session)
    {
        return new SessionListItem(
            session.Id,
            session.GameId,
            session.Game.Title,
            ToLocal(session.PlayedAtUtc),
            session.DurationMinutes,
            ParticipantsText(session.Participants),
            WinnersText(session.Participants),
            session.Participants.Count,
            session.Notes);
    }

    private static string ParticipantsText(IEnumerable<SessionParticipant> participants)
    {
        var names = participants
            .Select(p => p.Player.DisplayName)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return names.Count == 0 ? "-" : string.Join(", ", names);
    }

    private static string WinnersText(IEnumerable<SessionParticipant> participants)
    {
        var winners = participants
            .Where(p => p.IsWinner)
            .Select(p => p.Player.DisplayName)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return winners.Count == 0 ? "-" : string.Join(", ", winners);
    }

    private static DateTime ToLocal(DateTime utc)
    {
        var kind = utc.Kind == DateTimeKind.Utc ? utc : DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return kind.ToLocalTime();
    }

    private static DateTime ToUtc(DateTime local)
    {
        return local.Kind switch
        {
            DateTimeKind.Utc => local,
            DateTimeKind.Local => local.ToUniversalTime(),
            _ => DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime()
        };
    }
}
