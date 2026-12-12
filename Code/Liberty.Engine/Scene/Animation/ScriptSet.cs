using System;
using System.Collections.Generic;
using Liberty.Files.FileSystems;
using Liberty.Platform;

namespace Liberty.Engine.Scene.Animation;

public sealed class ScriptSet
{
    public SortedDictionary<uint, ScriptArchetype> Scripts { get; } = [];

    internal GeneralResult Load(FileSystem files)
    {
        if (!files.SetCurrentDirectory("Animation"))
        {
            return GeneralResult.Generic;
        }

        if (files.SetCurrentDirectory("Script"))
        {
            nint search = files.FindFirst("*", out FindData found);
            if (search != FileSystem.InvalidHandle)
            {
                do
                {
                    if (!found.Name.StartsWith('.'))
                    {
                        files.CreateInstance(SceneFiles.Describe(found.Name, search), out FileSystem? script);

                        if ((found.Attributes & FileAttribute.Directory) != 0 && script != null)
                        {
                            GetOrAdd(PartName.FromName(found.Name).Crc).Load(found.Name, script);
                        }
                        script?.Release();
                    }
                }
                while (files.FindNext(search, out found));

                files.FindClose(search);
            }

            files.SetCurrentDirectory("..");
        }

        files.SetCurrentDirectory("..");
        return GeneralResult.Ok;
    }

    internal void LoadSubset(FileSystem files, IReadOnlyList<string?> names)
    {
        if (!files.SetCurrentDirectory("Animation"))
        {
            return;
        }

        if (files.SetCurrentDirectory("Script"))
        {
            foreach (string? name in names)
            {
                if (name == null)
                {
                    Log.Warning("Null name in animation sub set. Aborting subset load.\n");
                    break;
                }

                if ((files.GetAttributes(name) & FileAttribute.Directory) != 0)
                {
                    if (!Scripts.ContainsKey(PartName.FromName(name).Crc))
                    {
                        if (files.CreateInstance(SceneFiles.Describe(name), out FileSystem? script) == GeneralResult.Ok && script != null)
                        {
                            GetOrAdd(PartName.FromName(name).Crc).Load(name, script);
                        }
                        else
                        {
                            Log.Warning($"Failed to open animation \"{name}\". Skipping.\n");
                        }
                        script?.Release();
                    }
                }
                else
                {
                    Log.Warning($"Unknown or old style animation \"{name}\". Skipping.\n");
                }
            }

            files.SetCurrentDirectory("..");
        }

        files.SetCurrentDirectory("..");
    }

    internal void UnloadSubset(IReadOnlyList<string?> names)
    {
        foreach (string? name in names)
        {
            if (name != null && !Scripts.Remove(PartName.FromName(name).Crc))
            {
                Log.Warning($"Failed to remove animation \"{name}\".\n");
            }
        }
    }

    internal static void EnumerateScripts(Action<string> callback, FileSystem files)
    {
        if (files.SetCurrentDirectory("Animation"))
        {
            if (files.SetCurrentDirectory("Script"))
            {
                nint search = files.FindFirst("*", out FindData found);
                if (search != FileSystem.InvalidHandle)
                {
                    do
                    {
                        if (!found.Name.StartsWith('.') && (found.Attributes & FileAttribute.Directory) != 0)
                        {
                            callback(found.Name);
                        }
                    }
                    while (files.FindNext(search, out found));

                    files.FindClose(search);
                }

                files.SetCurrentDirectory("..");
            }

            files.SetCurrentDirectory("..");
        }
    }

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
