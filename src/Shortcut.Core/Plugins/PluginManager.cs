using System.Reflection;
using System.Runtime.Loader;
using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;
using Shortcut.Core.Search;

namespace Shortcut.Core.Plugins;

public sealed class PluginManager : IDisposable
{
    private readonly List<IShortcutPlugin> _plugins = new();
    private readonly List<PluginInfo> _pluginInfos = new();
    private readonly SearchEngine _searchEngine;
    private readonly ISettingsService _settingsService;
    private readonly string _pluginsDirectory;

    public PluginManager(SearchEngine searchEngine, ISettingsService settingsService, string pluginsDirectory)
    {
        _searchEngine = searchEngine;
        _settingsService = settingsService;
        _pluginsDirectory = pluginsDirectory;
    }

    public string PluginsDirectory => _pluginsDirectory;
    public IReadOnlyList<PluginInfo> LoadedPlugins => _pluginInfos.AsReadOnly();

    public void RegisterBuiltInPlugin(IShortcutPlugin plugin)
    {
        if (_plugins.Any(p => p.Metadata.Id.Equals(plugin.Metadata.Id, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }
        _plugins.Add(plugin);
    }

    public async Task InitializeAllAsync(PluginContext context, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_pluginsDirectory);
        DiscoverExternalPlugins();

        _pluginInfos.Clear();
        var states = _settingsService.Current.PluginStates;

        foreach (var plugin in _plugins)
        {
            try
            {
                await plugin.InitializeAsync(context, cancellationToken).ConfigureAwait(false);
                bool enabled = !states.TryGetValue(plugin.Metadata.Id, out bool savedState) || savedState;
                plugin.Metadata.IsEnabled = enabled;
                _pluginInfos.Add(plugin.Metadata);

                if (enabled)
                {
                    foreach (var provider in plugin.CreateProviders())
                    {
                        _searchEngine.RegisterProvider(provider);
                    }
                }
            }
            catch
            {
                // Faulty external plugin must never crash Shortcut
            }
        }
    }

    public async Task SetPluginEnabledAsync(string pluginId, bool enabled, CancellationToken cancellationToken = default)
    {
        var plugin = _plugins.FirstOrDefault(p => p.Metadata.Id.Equals(pluginId, StringComparison.OrdinalIgnoreCase));
        if (plugin is null) return;

        plugin.Metadata.IsEnabled = enabled;
        var providers = plugin.CreateProviders();

        if (enabled)
        {
            foreach (var p in providers) _searchEngine.RegisterProvider(p);
        }
        else
        {
            foreach (var p in providers) _searchEngine.UnregisterProvider(p.ProviderId);
        }

        var settings = _settingsService.Current;
        settings.PluginStates[pluginId] = enabled;
        await _settingsService.SaveAsync(settings, cancellationToken).ConfigureAwait(false);
    }

    private void DiscoverExternalPlugins()
    {
        if (!Directory.Exists(_pluginsDirectory)) return;

        foreach (string dllPath in Directory.EnumerateFiles(_pluginsDirectory, "*.dll", SearchOption.TopDirectoryOnly))
        {
            try
            {
                var loadContext = new AssemblyLoadContext(Path.GetFileNameWithoutExtension(dllPath), isCollectible: false);
                var assembly = loadContext.LoadFromAssemblyPath(dllPath);
                var pluginTypes = assembly.GetTypes()
                    .Where(t => typeof(IShortcutPlugin).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

                foreach (var type in pluginTypes)
                {
                    if (Activator.CreateInstance(type) is IShortcutPlugin instance)
                    {
                        RegisterBuiltInPlugin(instance);
                    }
                }
            }
            catch
            {
                // Ignore incompatible or corrupt plugin DLLs cleanly
            }
        }
    }

    public void Dispose()
    {
        foreach (var plugin in _plugins)
        {
            try { plugin.Dispose(); } catch { }
        }
        _plugins.Clear();
    }
}
