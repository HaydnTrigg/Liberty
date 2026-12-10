using System;
using System.Collections.Generic;

namespace Liberty.Game.Runtime;

public static class Modules
{
    private static readonly Dictionary<string, object> Registered = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, (Action Load, Action? Unload)> Loaders = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, (Action Load, Action? Unload, int Loads)> Loaded = new(StringComparer.OrdinalIgnoreCase);

    public static void Register(string name, object module)
    {
        lock (Registered)
        {
            Registered[Normalize(name)] = module;
        }
    }

    public static void RegisterLoader(string name, Action load, Action? unload = null)
    {
        lock (Registered)
        {
            Loaders[Normalize(name)] = (load, unload);
        }
    }

    public static object? Load(string? name)
    {
        if (name is null)
        {
            return null;
        }
        lock (Registered)
        {
            string key = Normalize(name);
            if (Loaders.Remove(key, out (Action Load, Action? Unload) loader))
            {
                Loaded[key] = (loader.Load, loader.Unload, 0);
                loader.Load();
            }
            if (Loaded.TryGetValue(key, out (Action Load, Action? Unload, int Loads) loaded))
            {
                Loaded[key] = loaded with { Loads = loaded.Loads + 1 };
            }
            return Registered.GetValueOrDefault(key);
        }
    }

    public static void Free(object? module)
    {
        if (module is null)
        {
            return;
        }
        lock (Registered)
        {
            foreach ((string key, object registered) in Registered)
            {
                if (!ReferenceEquals(registered, module))
                {
                    continue;
                }
                if (Loaded.TryGetValue(key, out (Action Load, Action? Unload, int Loads) loaded) && loaded.Unload is not null)
                {
                    if (loaded.Loads > 1)
                    {
                        Loaded[key] = loaded with { Loads = loaded.Loads - 1 };
                        return;
                    }
                    Loaded.Remove(key);
                    Registered.Remove(key);
                    Loaders[key] = (loaded.Load, loaded.Unload);
                    loaded.Unload();
                }
                return;
            }
        }
    }

    public static object? Find(string? name)
    {
        if (name is null)
        {
            return null;
        }
        lock (Registered)
        {
            return Registered.GetValueOrDefault(Normalize(name));
        }
    }

    public static T? Find<T>(string? name) where T : class => Find(name) as T;

    public static T? GetProcAddress<T>(object? module, string name) where T : Delegate =>
        (module as ModuleExports)?.Get<T>(name);

    private static string Normalize(string name)
    {
        string file = name.Replace('/', '\\');
        file = file[(file.LastIndexOf('\\') + 1)..];
        return file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? file[..^4] : file;
    }
}

public sealed class ModuleExports
{
    private readonly Dictionary<string, Delegate> exports = new(StringComparer.Ordinal);

    public ModuleExports Export(string name, Delegate entry)
    {
        exports[name] = entry;
        return this;
    }

    public T? Get<T>(string name) where T : Delegate
    {
        if (!exports.TryGetValue(name, out Delegate? entry))
        {
            return null;
        }
        return entry as T ?? (T)Delegate.CreateDelegate(typeof(T), entry.Target, entry.Method);
    }
}
