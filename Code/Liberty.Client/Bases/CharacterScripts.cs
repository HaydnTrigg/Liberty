using System;
using System.Collections.Generic;
using Liberty.Engine.Scene.Animation;
using Liberty.Files.Utf;

namespace Liberty.Client.Bases;

public class CharacterScripts
{
    public readonly List<string> Paths = [];

    public readonly Dictionary<uint, CharacterScript> Scripts = [];

    public readonly List<CharacterScript> Requests = [];

    public Liberty.Engine.Scene.Animation.ScriptSet? ScriptSet;

    public CharacterScripts() => ClearSet();

    public void ClearSet() => ScriptSet = null;

    public void Shutdown()
    {
        Paths.Clear();
        Scripts.Clear();
        Requests.Clear();
        ScriptSet = null;
    }

    public CharacterScript? Find(uint id) => Scripts.GetValueOrDefault(id);

    public Liberty.Engine.Scene.Animation.ScriptSet? LoadScripts(uint id)
    {
        if (Find(id) is not { } script)
        {
            return null;
        }

        if (script.ReferenceCount == 0)
        {
            string path = script.Path;
            using UtfArchive? archive = DataFiles.OpenArchive(path);
            if (archive != null)
            {
                string name = script.Name;
                ScriptSet?.LoadSubset(archive.Root, new[] { name });
            }
            else
            {
                Log.Warning($"Failed to open {path}");
            }
        }
        script.ReferenceCount++;
        return ScriptSet;
    }

    public void ReleaseScripts(uint id)
    {
        CharacterScript? script = Find(id);
        if (script != null && --script.ReferenceCount == 0)
        {
            string name = script.Name;
            ScriptSet?.UnloadSubset(new[] { name });
        }
    }

    public Liberty.Engine.Scene.Animation.ScriptSet? LoadScripts(string? name) => LoadScripts(NicknameId.Create(name));

    public void ReleaseScripts(string? name) => ReleaseScripts(NicknameId.Create(name));

    public void AddScript(string name, string path)
    {
        CharacterScript script = new() { Path = path };
        script.Name = name;
        script.Id = NicknameId.Create(name);
        script.ReferenceCount = 0;
        Scripts.TryAdd(script.Id, script);
    }

    public string? FindPath(string? path)
    {
        foreach (string entry in Paths)
        {
            if (string.CompareOrdinal(path, entry) == 0)
            {
                return entry;
            }
        }
        return null;
    }

    public void Init(CostumeDescriptions costumes)
    {
        ScriptSet = EngineHost.Engine.Animation.CreateScriptSet();
        foreach (var directory in costumes.Animations)
        {
            string path = directory;
            if (FindPath(path) != null)
            {
                continue;
            }

            Paths.Add(path);
            using UtfArchive? archive = DataFiles.OpenArchive(path);
            if (archive != null)
            {
                ScriptSet.EnumerateScripts(name => AddScript(name, path), archive.Root);
            }
            else
            {
                Log.Warning($"Failed to open {path}");
            }
        }
    }

    public void RequestScripts(string? name)
    {
        if (Find(NicknameId.Create(name)) is { } script)
        {
            Requests.Add(script);
        }
    }

    public void LoadRequestedScripts()
    {
        string?[] names = new string?[MaxRequests];

        while (Requests.Count != 0)
        {
            string path = Requests[0].Path;
            int count = 0;
            for (int requestIndex = 0; requestIndex < Requests.Count;)
            {
                CharacterScript script = Requests[requestIndex];
                if (!ReferenceEquals(path, script.Path))
                {
                    requestIndex++;
                    continue;
                }
                if (count >= MaxRequests)
                {
                    break;
                }
                if (script.ReferenceCount == 0)
                {
                    names[count++] = script.Name;
                }
                script.ReferenceCount++;
                Requests.RemoveAt(requestIndex);
            }

            if (count > 0)
            {
                string directory = path;
                using UtfArchive? archive = DataFiles.OpenArchive(directory);
                if (archive != null)
                {
                    ScriptSet?.LoadSubset(archive.Root, new ArraySegment<string?>(names, 0, count));
                }
                else
                {
                    Log.Warning($"Failed to open {directory}");
                }
            }
        }
    }

    public static CharacterScripts Get() => Instance();

    public static void LoadScriptPaths() => Instance().Init(CostumeDescriptions.Required);

    public static void ShutdownInstance() => Instance().Shutdown();

    public static void LoadDefaultScripts()
    {
        foreach (var name in CostumeDescriptions.Required.Preloads)
        {
            Instance().LoadScripts(name);
        }
    }

    public static void ResetScripts()
    {
        CharacterScripts manager = Instance();
        foreach (CharacterScript script in manager.Scripts.Values)
        {
            script.ReferenceCount = 0;
        }
        manager.ScriptSet = EngineHost.Engine.Animation.CreateScriptSet();
    }

    internal static CharacterScripts? s_instance;

    internal static CharacterScripts Instance()
    {
        s_instance ??= new CharacterScripts();
        return s_instance;
    }

    private const int MaxRequests = 256;
}
