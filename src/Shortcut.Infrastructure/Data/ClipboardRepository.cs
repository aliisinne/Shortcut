using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;

namespace Shortcut.Infrastructure.Data;

public sealed class ClipboardRepository : IClipboardRepository
{
    private readonly SqliteDatabase _db;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public event EventHandler? HistoryChanged;

    public ClipboardRepository(SqliteDatabase db)
    {
        _db = db;
    }

    public async Task<ClipboardEntry?> AddOrTouchAsync(string content, string? sourceApp, int maxItems, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;

        string hash = ComputeHash(content);
        string preview = BuildPreview(content);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string nowIso = now.ToString("O", CultureInfo.InvariantCulture);

        ClipboardEntry entry;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var conn = _db.CreateConnection();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO clipboard_history (content, preview, content_hash, source_app, captured_at, is_pinned, char_count)
                VALUES ($content, $preview, $hash, $source, $captured, 0, $chars)
                ON CONFLICT(content_hash) DO UPDATE SET
                    captured_at = $captured,
                    source_app = COALESCE($source, clipboard_history.source_app);
                SELECT id, content, preview, content_hash, source_app, captured_at, is_pinned, char_count
                FROM clipboard_history WHERE content_hash = $hash;
                """;
            cmd.Parameters.AddWithValue("$content", content);
            cmd.Parameters.AddWithValue("$preview", preview);
            cmd.Parameters.AddWithValue("$hash", hash);
            cmd.Parameters.AddWithValue("$source", (object?)sourceApp ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$captured", nowIso);
            cmd.Parameters.AddWithValue("$chars", content.Length);

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            entry = ReadEntry(reader);
            await reader.CloseAsync().ConfigureAwait(false);

            // Prune excess non-pinned items
            int safeMax = Math.Clamp(maxItems, 10, 2000);
            await using var pruneCmd = conn.CreateCommand();
            pruneCmd.CommandText = """
                DELETE FROM clipboard_history
                WHERE is_pinned = 0 AND id NOT IN (
                    SELECT id FROM clipboard_history
                    WHERE is_pinned = 0
                    ORDER BY captured_at DESC
                    LIMIT $max
                );
                """;
            pruneCmd.Parameters.AddWithValue("$max", safeMax);
            await pruneCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        HistoryChanged?.Invoke(this, EventArgs.Empty);
        return entry;
    }

    public async Task<IReadOnlyList<ClipboardEntry>> GetRecentAsync(int limit = 100, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var result = new List<ClipboardEntry>();
            await using var conn = _db.CreateConnection();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT id, content, preview, content_hash, source_app, captured_at, is_pinned, char_count
                FROM clipboard_history
                ORDER BY is_pinned DESC, captured_at DESC
                LIMIT $limit;
                """;
            cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 1000));

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                result.Add(ReadEntry(reader));
            }
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<ClipboardEntry>> SearchAsync(string query, int limit = 50, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return await GetRecentAsync(limit, cancellationToken).ConfigureAwait(false);
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var result = new List<ClipboardEntry>();
            await using var conn = _db.CreateConnection();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT id, content, preview, content_hash, source_app, captured_at, is_pinned, char_count
                FROM clipboard_history
                WHERE content LIKE $pattern ESCAPE '\' OR COALESCE(source_app, '') LIKE $pattern ESCAPE '\'
                ORDER BY is_pinned DESC, captured_at DESC
                LIMIT $limit;
                """;
            string escaped = query.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
            cmd.Parameters.AddWithValue("$pattern", $"%{escaped}%");
            cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 500));

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                result.Add(ReadEntry(reader));
            }
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SetPinnedAsync(long id, bool isPinned, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var conn = _db.CreateConnection();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE clipboard_history SET is_pinned = $pin WHERE id = $id;";
            cmd.Parameters.AddWithValue("$pin", isPinned ? 1 : 0);
            cmd.Parameters.AddWithValue("$id", id);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var conn = _db.CreateConnection();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM clipboard_history WHERE id = $id;";
            cmd.Parameters.AddWithValue("$id", id);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task ClearAsync(bool keepPinned = true, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var conn = _db.CreateConnection();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = keepPinned
                ? "DELETE FROM clipboard_history WHERE is_pinned = 0;"
                : "DELETE FROM clipboard_history;";
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task PruneOlderThanAsync(int retentionDays, CancellationToken cancellationToken = default)
    {
        if (retentionDays <= 0) return;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string cutoff = DateTimeOffset.UtcNow.AddDays(-retentionDays).ToString("O", CultureInfo.InvariantCulture);
            await using var conn = _db.CreateConnection();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM clipboard_history WHERE is_pinned = 0 AND captured_at < $cutoff;";
            cmd.Parameters.AddWithValue("$cutoff", cutoff);
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static ClipboardEntry ReadEntry(Microsoft.Data.Sqlite.SqliteDataReader reader)
    {
        return new ClipboardEntry
        {
            Id = reader.GetInt64(0),
            Content = reader.GetString(1),
            Preview = reader.GetString(2),
            ContentHash = reader.GetString(3),
            SourceApp = reader.IsDBNull(4) ? null : reader.GetString(4),
            CapturedAt = DateTimeOffset.TryParse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt)
                ? dt
                : DateTimeOffset.UtcNow,
            IsPinned = reader.GetInt32(6) != 0,
            CharCount = reader.GetInt32(7)
        };
    }

    public static string ComputeHash(string content)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(bytes);
    }

    public static string BuildPreview(string content)
    {
        string singleLine = content
            .Replace("\r\n", " ")
            .Replace('\n', ' ')
            .Replace('\r', ' ')
            .Replace('\t', ' ')
            .Trim();

        while (singleLine.Contains("  ", StringComparison.Ordinal))
        {
            singleLine = singleLine.Replace("  ", " ", StringComparison.Ordinal);
        }

        return singleLine.Length <= 140 ? singleLine : string.Concat(singleLine.AsSpan(0, 137), "...");
    }
}
