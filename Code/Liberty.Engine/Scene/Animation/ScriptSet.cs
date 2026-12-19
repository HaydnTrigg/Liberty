using System;
using System.Collections.Generic;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Engine.Scene.Animation;

public sealed class ScriptSet(AnimationComponent animation)
{
    public SortedDictionary<uint, ScriptArchetype> Scripts { get; } = [];

    public IEnumerable<string> Names
    {
        get
        {
            foreach (ScriptArchetype script in Scripts.Values)
            {
                yield return script.Name;
            }
        }
    }

    public float Duration(string? name) => Find(name)?.Duration ?? -1.0f;

    public bool TryGetStartHeight(string? name, out float startHeight)
    {
        ScriptArchetype? script = Find(name);
        startHeight = script is { StartHeightValid: true } ? script.StartHeight : 0;
        return script is { StartHeightValid: true };
    }

    public ScriptInstance? CreateInstance(EngineInstance? root, string? name, IAnimationEventHandler? handler = null)
    {
        if (Find(name) is not ScriptArchetype archetype)
        {
            return null;
        }
        ScriptInstance script = new(animation, archetype, animation.NextScriptId++);
        script.Connect(root, handler, animation.ExcludedInstances);
        return script;
    }

    internal bool Load(UtfEntry root)
    {
        if (root.Directory("Animation") is not UtfEntry animation)
        {
            return false;
        }

        foreach (UtfEntry script in animation.Directory("Script")?.Children ?? [])
        {
            if (!script.Name.StartsWith('.') && script.IsDirectory)
            {
                GetOrAdd(PartName.FromName(script.Name).Crc).Load(script.Name, script);
            }
        }
        return true;
    }

    public void LoadSubset(UtfEntry root, IReadOnlyList<string?> names)
    {
        if (root.Directory("Animation")?.Directory("Script") is not UtfEntry scripts)
        {
            return;
        }

        foreach (string? name in names)
        {
            if (name == null)
            {
                Log.Warning("Null name in animation sub set. Aborting subset load.\n");
                break;
            }

            UtfEntry? script = scripts.Child(name);
            if (script is { IsDirectory: false })
            {
                Log.Warning($"Unknown or old style animation \"{name}\". Skipping.\n");
            }
            else if (!Scripts.ContainsKey(PartName.FromName(name).Crc))
            {
                if (script is UtfEntry directory)
                {
                    GetOrAdd(PartName.FromName(name).Crc).Load(name, directory);
                }
                else
                {
                    Log.Warning($"Failed to open animation \"{name}\". Skipping.\n");
                }
            }
        }
    }

    public void UnloadSubset(IReadOnlyList<string?> names)
    {
        foreach (string? name in names)
        {
            if (name != null && !Scripts.Remove(PartName.FromName(name).Crc))
            {
                Log.Warning($"Failed to remove animation \"{name}\".\n");
            }
        }
    }

    public static void EnumerateScripts(Action<string> callback, UtfEntry? root)
    {
        foreach (UtfEntry script in root?.Directory("Animation")?.Directory("Script")?.Children ?? [])
        {
            if (!script.Name.StartsWith('.') && script.IsDirectory)
            {
                callback(script.Name);
            }
        }
    }

    private ScriptArchetype? Find(string? name) => Scripts.GetValueOrDefault(PartName.FromName(name).Crc);

    private ScriptArchetype GetOrAdd(uint crc)
    {
        if (!Scripts.TryGetValue(crc, out ScriptArchetype? script))
        {
            script = new ScriptArchetype();
            Scripts.Add(crc, script);
        }
        return script;
    }
}
