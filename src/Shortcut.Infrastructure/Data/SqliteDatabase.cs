using Microsoft.Data.Sqlite;

namespace Shortcut.Infrastructure.Data;

public sealed class SqliteDatabase
{
    public string DatabasePath { get; }
    private readonly string _connectionString;

    public SqliteDatabase(string databasePath)
    {
        DatabasePath = databasePath;
        string? dir = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = true
        };
        _connectionString = builder.ToString();
    }

    public SqliteConnection CreateConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        const string sql = """
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;

            CREATE TABLE IF NOT EXISTS usage_records (
                item_id TEXT PRIMARY KEY,
                use_count INTEGER NOT NULL DEFAULT 1,
                last_used_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS favorites (
                item_id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                subtitle TEXT NOT NULL DEFAULT '',
                category INTEGER NOT NULL,
                target TEXT NOT NULL,
                arguments TEXT,
                icon_path TEXT,
                glyph TEXT,
                added_at TEXT NOT NULL,
                sort_order INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS clipboard_history (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                content TEXT NOT NULL,
                preview TEXT NOT NULL,
                content_hash TEXT NOT NULL UNIQUE,
                source_app TEXT,
                captured_at TEXT NOT NULL,
                is_pinned INTEGER NOT NULL DEFAULT 0,
                char_count INTEGER NOT NULL DEFAULT 0
            );

            CREATE INDEX IF NOT EXISTS idx_clipboard_captured_at ON clipboard_history(is_pinned DESC, captured_at DESC);
            CREATE INDEX IF NOT EXISTS idx_usage_last_used ON usage_records(last_used_at DESC);
            """;

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
