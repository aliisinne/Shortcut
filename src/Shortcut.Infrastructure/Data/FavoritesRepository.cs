using System.Globalization;
using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;

namespace Shortcut.Infrastructure.Data;

public sealed class FavoritesRepository : IFavoritesRepository
{
    private readonly SqliteDatabase _db;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private List<FavoriteEntry>? _cache;

    public event EventHandler? FavoritesChanged;

    public FavoritesRepository(SqliteDatabase db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<FavoriteEntry>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureLoadedLockedAsync(cancellationToken).ConfigureAwait(false);
            return _cache!.ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> IsFavoriteAsync(string itemId, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureLoadedLockedAsync(cancellationToken).ConfigureAwait(false);
            return _cache!.Any(f => f.ItemId.Equals(itemId, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task AddOrUpdateAsync(FavoriteEntry entry, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureLoadedLockedAsync(cancellationToken).ConfigureAwait(false);
            if (entry.AddedAt == default)
            {
                entry.AddedAt = DateTimeOffset.UtcNow;
            }
            if (entry.SortOrder <= 0)
            {
                entry.SortOrder = _cache!.Count == 0 ? 1 : _cache.Max(x => x.SortOrder) + 1;
            }

            await using var conn = _db.CreateConnection();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO favorites (item_id, title, subtitle, category, target, arguments, icon_path, glyph, added_at, sort_order)
                VALUES ($id, $title, $subtitle, $cat, $target, $args, $icon, $glyph, $added, $sort)
                ON CONFLICT(item_id) DO UPDATE SET
                    title = $title,
                    subtitle = $subtitle,
                    category = $cat,
                    target = $target,
                    arguments = $args,
                    icon_path = $icon,
                    glyph = $glyph;
                """;
            cmd.Parameters.AddWithValue("$id", entry.ItemId);
            cmd.Parameters.AddWithValue("$title", entry.Title);
            cmd.Parameters.AddWithValue("$subtitle", entry.Subtitle ?? string.Empty);
            cmd.Parameters.AddWithValue("$cat", (int)entry.Category);
            cmd.Parameters.AddWithValue("$target", entry.Target ?? string.Empty);
            cmd.Parameters.AddWithValue("$args", (object?)entry.Arguments ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$icon", (object?)entry.IconPath ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$glyph", (object?)entry.Glyph ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$added", entry.AddedAt.ToString("O", CultureInfo.InvariantCulture));
            cmd.Parameters.AddWithValue("$sort", entry.SortOrder);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

            _cache = null; // refresh cleanly on next read
        }
        finally
        {
            _gate.Release();
        }

        FavoritesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task RemoveAsync(string itemId, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var conn = _db.CreateConnection();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM favorites WHERE item_id = $id;";
            cmd.Parameters.AddWithValue("$id", itemId);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            _cache?.RemoveAll(f => f.ItemId.Equals(itemId, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _gate.Release();
        }

        FavoritesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task ReorderAsync(IReadOnlyList<string> orderedItemIds, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var conn = _db.CreateConnection();
            await using var tx = conn.BeginTransaction();
            for (int i = 0; i < orderedItemIds.Count; i++)
            {
                await using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = "UPDATE favorites SET sort_order = $order WHERE item_id = $id;";
                cmd.Parameters.AddWithValue("$order", i + 1);
                cmd.Parameters.AddWithValue("$id", orderedItemIds[i]);
                await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            _cache = null;
        }
        finally
        {
            _gate.Release();
        }

        FavoritesChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task EnsureLoadedLockedAsync(CancellationToken cancellationToken)
    {
        if (_cache is not null) return;

        var list = new List<FavoriteEntry>();
        await using var conn = _db.CreateConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT item_id, title, subtitle, category, target, arguments, icon_path, glyph, added_at, sort_order
            FROM favorites
            ORDER BY sort_order ASC, added_at ASC;
            """;

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            list.Add(new FavoriteEntry
            {
                ItemId = reader.GetString(0),
                Title = reader.GetString(1),
                Subtitle = reader.GetString(2),
                Category = (SearchCategory)reader.GetInt32(3),
                Target = reader.GetString(4),
                Arguments = reader.IsDBNull(5) ? null : reader.GetString(5),
                IconPath = reader.IsDBNull(6) ? null : reader.GetString(6),
                Glyph = reader.IsDBNull(7) ? null : reader.GetString(7),
                AddedAt = DateTimeOffset.TryParse(reader.GetString(8), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt)
                    ? dt
                    : DateTimeOffset.UtcNow,
                SortOrder = reader.GetInt32(9)
            });
        }

        _cache = list;
    }
}
