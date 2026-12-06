using BoardGameJournal.Data;
using BoardGameJournal.Models;
using Microsoft.EntityFrameworkCore;

namespace BoardGameJournal.Services;

public sealed record PlayerSaveRequest(int? Id, string DisplayName, string Nickname);

public class PlayerService
{
    private readonly IDbContextFactory<AppDbContext> _factory;

    public PlayerService(IDbContextFactory<AppDbContext> factory)
    {
        _factory = factory;
    }

    public async Task<List<PlayerListItem>> GetListAsync(
        bool includeArchived,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);

        var query = db.Players.AsNoTracking();
        if (!includeArchived)
        {
            query = query.Where(p => !p.IsArchived);
        }

        var rows = await query
            .OrderBy(p => p.DisplayName)
            .Select(p => new PlayerListItem(
                p.Id,
                p.DisplayName,
                p.Nickname,
                p.IsArchived,
                p.Participations.Count))
            .ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            rows = rows
                .Where(p => p.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase)
                            || p.Nickname.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return rows;
    }

    public async Task<List<PlayerOption>> GetOptionsAsync(bool includeArchived, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);

        var query = db.Players.AsNoTracking();
        if (!includeArchived)
        {
            query = query.Where(p => !p.IsArchived);
        }

        return await query
            .OrderBy(p => p.DisplayName)
            .Select(p => new PlayerOption(p.Id, p.DisplayName, p.Nickname, p.IsArchived))
            .ToListAsync(cancellationToken);
    }

    public async Task<int> SaveAsync(PlayerSaveRequest request, CancellationToken cancellationToken = default)
    {
        var displayName = NicknameNormalizer.Clean(request.DisplayName);
        var nickname = NicknameNormalizer.Clean(request.Nickname);
        var normalized = NicknameNormalizer.Normalize(request.Nickname);
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(displayName))
        {
            errors.Add("Отображаемое имя игрока не может быть пустым.");
        }
        else if (displayName.Length > 120)
        {
            errors.Add("Отображаемое имя не должно превышать 120 символов.");
        }

        if (string.IsNullOrWhiteSpace(nickname))
        {
            errors.Add("Псевдоним не может быть пустым.");
        }
        else if (nickname.Length > 60)
        {
            errors.Add("Псевдоним не должен превышать 60 символов.");
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);

        if (await db.Players.AnyAsync(p => p.NormalizedNickname == normalized && p.Id != request.Id, cancellationToken))
        {
            throw new ValidationException($"Псевдоним «{nickname}» уже используется другим игроком.");
        }

        Player player;
        if (request.Id is null)
        {
            player = new Player();
            db.Players.Add(player);
        }
        else
        {
            player = await db.Players.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
                ?? throw new ValidationException("Игрок не найден.");
        }

        player.DisplayName = displayName;
        player.Nickname = nickname;
        player.NormalizedNickname = normalized;

        await db.SaveChangesAsync(cancellationToken);
        return player.Id;
    }

    public async Task SetArchivedAsync(int id, bool archived, CancellationToken cancellationToken = default)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);

        var player = await db.Players.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new ValidationException("Игрок не найден.");

        player.IsArchived = archived;
        await db.SaveChangesAsync(cancellationToken);
    }
}
