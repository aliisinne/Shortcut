using System.Globalization;
using Microsoft.Data.Sqlite;
using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;

namespace Shortcut.Infrastructure.Data;

public sealed class UsageRepository : IUsageRepository
{
    private readonly SqliteDatabase _db;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Dictionary<string, UsageRecord>? _cache;

    public UsageRepository(SqliteDatabase db)
    {
        _db = db;
    }

    public async Task RecordUsageAsync(string itemId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(itemId)) return;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            string nowIso = now.ToString("O", CultureInfo.InvariantCulture);

            await using var conn = _db.CreateConnection();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO usage_records (item_id, use_count, last_used_at)
                VALUES ($id, 1, $now)
                ON CONFLICT(item_id) DO UPDATE SET
                    use_count = usage_records.use_count + 1,
                    last_used_at = $now;
                """;
            cmd.Parameters.AddWithValue("$id", itemId);
            cmd.Parameters.AddWithValue("$now", nowIso);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

            if (_cache is not null)
            {
                if (_cache.TryGetValue(itemId, out var existing))
                {
                    existing.UseCount++;
                    existing.LastUsedAt = now;
                }
                else
                {
                    _cache[itemId] = new UsageRecord
                    {
                        ItemId = itemId,
                        UseCount = 1,
                        LastUsedAt = now
                    };
                }
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyDictionary<string, UsageRecord>> GetAllUsageAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_cache is null)
            {
                _cache = new Dictionary<string, UsageRecord>(StringComparer.OrdinalIgnoreCase);
                await using var conn = _db.CreateConnection();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT item_id, use_count, last_used_at FROM usage_records;";

                await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    string id = reader.GetString(0);
                    int count = reader.GetInt32(1);
                    DateTimeOffset lastUsed = DateTimeOffset.TryParse(reader.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt)
                        ? dt
                        : DateTimeOffset.UtcNow;

                    _cache[id] = new UsageRecord
                    {
                        ItemId = id,
                        UseCount = count,
                        LastUsedAt = lastUsed
                    };
                }
            }

            return new Dictionary<string, UsageRecord>(_cache, StringComparer.OrdinalIgnoreCase);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<UsageRecord>> GetTopRecentAsync(int limit, CancellationToken cancellationToken = default)
    {
        var all = await GetAllUsageAsync(cancellationToken).ConfigureAwait(false);
        return all.Values
            .OrderByDescending(u => u.LastUsedAt)
            .ThenByDescending(u => u.UseCount)
            .Take(limit)
            .ToList();
    }

    public async Task ClearAllAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var conn = _db.CreateConnection();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM usage_records;";
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            _cache?.Clear();
        }
        finally
        {
            _gate.Release();
        }
    }
}
