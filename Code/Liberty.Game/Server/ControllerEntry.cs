namespace Liberty.Game.Server;

public class ControllerEntry
{
    public void Load(string dll, Controllers.Priority order)
    {
        Priority = order;
        Module = GameApi.DllLoadLibrary(dll);
        if (Module == null)
        {
            GameLog.Error($"failed create DLL instance '{dll}' (make sure file exists)");
        }
    }

    public bool CreateInstance(uint controllerId, string? name, Controllers.CreateParameters? parameters)
    {
        LoadingProgress.Refresh();

        Instance = null;
        if (Module != null)
        {
            Instance = ContentModule.CreateInstance(controllerId, name, parameters);
        }
        return Instance != null;
    }

    public void Unload()
    {
        if (Module != null)
        {
            if (Instance != null)
            {
                ContentModule.DestroyInstance(Instance);
            }
            Module.Free();
        }
        Instance = null;
        Module = null;
    }

    public global::Liberty.Game.Content.ContentObject? Instance;

    public global::Liberty.Game.Content.ContentObject RequiredInstance => Instance ?? throw new global::System.InvalidOperationException("The controller has no instance.");

    public global::Liberty.Game.Content.ContentModule? Module;
    public float HeartbeatInterval;
    public float TimeSinceHeartbeat;
    public uint Id;
    public Controllers.Priority Priority;

    public ControllerEntry Clone()
    {
        ControllerEntry copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ControllerEntry other)
    {
        Instance = other.Instance;
        Module = other.Module;
        HeartbeatInterval = other.HeartbeatInterval;
        TimeSinceHeartbeat = other.TimeSinceHeartbeat;
        Id = other.Id;
        Priority = other.Priority;
    }
}
