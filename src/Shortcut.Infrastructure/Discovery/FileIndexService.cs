using System.Collections.Concurrent;
using System.IO;
using Shortcut.Core.Abstractions;

namespace Shortcut.Infrastructure.Discovery;

public sealed class IndexedFileEntry
{
    public required string FullPath { get; init; }
    public required string Name { get; init; }
    public required string DirectoryPath { get; init; }
    public required bool IsDirectory { get; init; }
    public string Extension { get; init; } = string.Empty;
    public DateTime LastWriteUtc { get; init; }
}

public sealed class FileIndexService : IDisposable
{
    private readonly ISettingsService _settingsService;
    private readonly SemaphoreSlim _rebuildGate = new(1, 1);
    private readonly ConcurrentDictionary<string, IndexedFileEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<FileSystemWatcher> _watchers = new();
    private volatile IndexedFileEntry[] _snapshot = Array.Empty<IndexedFileEntry>();
    private CancellationTokenSource? _rebuildCts;
    private bool _disposed;

    public int IndexedCount => _snapshot.Length;
    public bool IsIndexing { get; private set; }
    public DateTimeOffset? LastIndexedAt { get; private set; }
    public event EventHandler? IndexUpdated;

    public FileIndexService(ISettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    public IndexedFileEntry[] GetSnapshot() => _snapshot;

    public async Task RebuildIndexAsync(CancellationToken cancellationToken = default)
    {
        _rebuildCts?.Cancel();
        _rebuildCts?.Dispose();
        _rebuildCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var ct = _rebuildCts.Token;

        await _rebuildGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            IsIndexing = true;
            var searchSettings = _settingsService.Current.Search;
            var roots = searchSettings.IndexedFolders
                .Where(f => !string.IsNullOrWhiteSpace(f) && Directory.Exists(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var excludedNames = new HashSet<string>(
                searchSettings.ExcludedFolderNames ?? new List<string>(),
                StringComparer.OrdinalIgnoreCase);

            int maxDepth = Math.Clamp(searchSettings.MaxIndexedDepth, 1, 10);
            int maxFiles = Math.Clamp(searchSettings.MaxIndexedFiles, 1000, 100000);

            var fresh = await Task.Run(() => CrawlFolders(roots, excludedNames, maxDepth, maxFiles, ct), ct)
                .ConfigureAwait(false);

            ct.ThrowIfCancellationRequested();

            _entries.Clear();
            foreach (var entry in fresh)
            {
                _entries[entry.FullPath] = entry;
            }

            _snapshot = fresh.ToArray();
            LastIndexedAt = DateTimeOffset.UtcNow;
            SetupWatchers(roots, excludedNames);
            IndexUpdated?.Invoke(this, EventArgs.Empty);
        }
        catch (OperationCanceledException)
        {
            // Cancelled due to newer rebuild or shutdown
        }
        finally
        {
            IsIndexing = false;
            _rebuildGate.Release();
        }
    }

    private static List<IndexedFileEntry> CrawlFolders(
        IReadOnlyList<string> roots,
        HashSet<string> excludedNames,
        int maxDepth,
        int maxFiles,
        CancellationToken ct)
    {
        var results = new List<IndexedFileEntry>(Math.Min(maxFiles, 4096));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<(string Path, int Depth)>();

        foreach (string root in roots)
        {
            if (seen.Add(root))
            {
                queue.Enqueue((root, 0));
            }
        }

        while (queue.Count > 0 && results.Count < maxFiles)
        {
            ct.ThrowIfCancellationRequested();
            var (currentDir, depth) = queue.Dequeue();

            IEnumerable<FileSystemInfo> infos;
            try
            {
                var dirInfo = new DirectoryInfo(currentDir);
                infos = dirInfo.EnumerateFileSystemInfos();
            }
            catch
            {
                continue;
            }

            foreach (var info in infos)
            {
                ct.ThrowIfCancellationRequested();
                if (results.Count >= maxFiles) break;

                try
                {
                    var attrs = info.Attributes;
                    // Skip hidden/system items and reparse points (prevents symlink loops)
                    if (attrs.HasFlag(FileAttributes.System) || attrs.HasFlag(FileAttributes.ReparsePoint))
                    {
                        continue;
                    }

                    if (attrs.HasFlag(FileAttributes.Hidden) && info.Name.StartsWith('.'))
                    {
                        continue;
                    }

                    bool isDir = attrs.HasFlag(FileAttributes.Directory);
                    if (isDir && excludedNames.Contains(info.Name))
                    {
                        continue;
                    }

                    if (!seen.Add(info.FullName)) continue;

                    results.Add(new IndexedFileEntry
                    {
                        FullPath = info.FullName,
                        Name = info.Name,
                        DirectoryPath = currentDir,
                        IsDirectory = isDir,
                        Extension = isDir ? string.Empty : info.Extension,
                        LastWriteUtc = info.LastWriteTimeUtc
                    });

                    if (isDir && depth < maxDepth)
                    {
                        queue.Enqueue((info.FullName, depth + 1));
                    }
                }
                catch
                {
                    // Skip inaccessible files or overly long paths
                }
            }
        }

        return results;
    }

    private void SetupWatchers(IReadOnlyList<string> roots, HashSet<string> excludedNames)
    {
        ClearWatchers();
        if (_disposed) return;

        foreach (string root in roots)
        {
            try
            {
                var watcher = new FileSystemWatcher(root)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName,
                    EnableRaisingEvents = true
                };

                watcher.Created += (_, e) => OnFsCreated(e.FullPath, excludedNames);
                watcher.Deleted += (_, e) => OnFsDeleted(e.FullPath);
                watcher.Renamed += (_, e) =>
                {
                    OnFsDeleted(e.OldFullPath);
                    OnFsCreated(e.FullPath, excludedNames);
                };

                _watchers.Add(watcher);
            }
            catch
            {
                // Non-fatal if a folder cannot be watched
            }
        }
    }

    private void OnFsCreated(string fullPath, HashSet<string> excludedNames)
    {
        try
        {
            if (IsPathExcluded(fullPath, excludedNames)) return;
            if (_entries.Count >= _settingsService.Current.Search.MaxIndexedFiles) return;

            bool isDir = Directory.Exists(fullPath);
            if (!isDir && !File.Exists(fullPath)) return;

            string? parent = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrWhiteSpace(parent)) return;

            var entry = new IndexedFileEntry
            {
                FullPath = fullPath,
                Name = Path.GetFileName(fullPath),
                DirectoryPath = parent,
                IsDirectory = isDir,
                Extension = isDir ? string.Empty : Path.GetExtension(fullPath),
                LastWriteUtc = DateTime.UtcNow
            };

            _entries[fullPath] = entry;
            _snapshot = _entries.Values.ToArray();
        }
        catch { }
    }

    private void OnFsDeleted(string fullPath)
    {
        if (_entries.TryRemove(fullPath, out _))
        {
            _snapshot = _entries.Values.ToArray();
        }
    }

    private static bool IsPathExcluded(string fullPath, HashSet<string> excludedNames)
    {
        string[] segments = fullPath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        foreach (string seg in segments)
        {
            if (excludedNames.Contains(seg)) return true;
        }
        return false;
    }

    private void ClearWatchers()
    {
        foreach (var w in _watchers)
        {
            try
            {
                w.EnableRaisingEvents = false;
                w.Dispose();
            }
            catch { }
        }
        _watchers.Clear();
    }

    public void Dispose()
    {
        _disposed = true;
        _rebuildCts?.Cancel();
        _rebuildCts?.Dispose();
        ClearWatchers();
        _rebuildGate.Dispose();
    }
}
