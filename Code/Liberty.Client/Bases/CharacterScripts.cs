using System.Collections.Generic;

namespace Liberty.Client.Bases;

public class CharacterScripts
{
    public List<string> Paths = [];

    public Dictionary<uint, CharacterScript> Scripts = [];

    public List<CharacterScript> Requests = [];

    public Liberty.Engine.Scene.Animation.ScriptSet? ScriptSet;

    public CharacterScripts()
    {
        ClearSet();
    }

    public void ClearSet()
    {
        ScriptSet = null;
    }

    public void Shutdown()
    {
        Paths.Clear();
        Scripts.Clear();
        Requests.Clear();
        ScriptSet = null;
    }

    public CharacterScript? Find(uint id)
    {
        return Scripts.GetValueOrDefault(id);
    }

    public Liberty.Engine.Scene.Animation.ScriptSet? LoadScripts(uint id)
    {
        CharacterScript? script = Find(id);
        if (script == null)
        {
            return null;
        }

        if (script.ReferenceCount == 0)
        {
            global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
            string path = script.Path;
            DataFiles.CreateFileSystem(path, ref fileSystem, null);
            if (fileSystem != null)
            {
                string name = script.Name;
                EngineHost.Animation.LoadScripts(ScriptSet, fileSystem, new[] { name });
                DataFiles.ReleaseFileSystem(ref fileSystem);
            }
            else
            {
                GameLog.Warning($"Failed to open {path}");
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
            EngineHost.Animation.RemoveScripts(ScriptSet, new[] { name });
        }
    }

    public Liberty.Engine.Scene.Animation.ScriptSet? LoadScripts(string? name)
    {
        return LoadScripts(NicknameId.Create(name));
    }

    public void ReleaseScripts(string? name)
    {
        ReleaseScripts(NicknameId.Create(name));
    }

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
        ScriptSet = EngineHost.Animation.CreateEmptyScriptSetArchetype();
        foreach (var directory in costumes.Animations)
        {
            string path = directory;
            if (FindPath(path) != null)
            {
                continue;
            }

            Paths.Add(path);
            global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
            DataFiles.CreateFileSystem(path, ref fileSystem, null);
            if (fileSystem != null)
            {
                EngineHost.Animation.EnumerateScriptsInFile(name => AddScript(name, path), fileSystem);
                DataFiles.ReleaseFileSystem(ref fileSystem);
            }
            else
            {
                GameLog.Warning($"Failed to open {path}");
            }
        }
    }

    public void RequestScripts(string? name)
    {
        CharacterScript? script = Find(NicknameId.Create(name));
        if (script != null)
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
                global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
                string directory = path;
                DataFiles.CreateFileSystem(directory, ref fileSystem, null);
                if (fileSystem != null)
                {
                    EngineHost.Animation.LoadScripts(ScriptSet, fileSystem, new global::System.ArraySegment<string?>(names, 0, count));
                    DataFiles.ReleaseFileSystem(ref fileSystem);
                }
                else
                {
                    GameLog.Warning($"Failed to open {directory}");
                }
            }
        }
    }

    public static CharacterScripts Get()
    {
        return Instance();
    }

    public static void LoadScriptPaths()
    {
        Instance().Init(CostumeDescriptions.Required);
    }

    public static void ShutdownInstance()
    {
        Instance().Shutdown();
    }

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
        if (EngineHost.HasAnimation)
        {
            manager.ScriptSet = EngineHost.Animation.CreateEmptyScriptSetArchetype();
        }
    }

    internal static CharacterScripts? s_instance;

    internal static CharacterScripts Instance()
    {
        s_instance ??= new CharacterScripts();
        return s_instance;
    }

    private const int MaxRequests = 256;
}
