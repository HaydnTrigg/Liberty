
namespace Liberty.Game.Server;
using static Liberty.Game.Server.dlls_cpp;

public static partial class Pub
{
    public static object? DLL_LoadLibrary(string? file)
    {
        string path = "";

        if (CRuntime.CharAt(file!, 0) == '\\' || (CRuntime.CharAt(file!, 0) != 0 && CRuntime.CharAt(file!, 1) == ':'))
        {
            CopyTruncated(ref path, CRuntime.MAX_PATH, file);
        }
        else
        {
            if (dllPath.Length + file!.Length + 2 > CRuntime.MAX_PATH)
            {
                SERVER_WARNING("Server/dlls.cpp", 295, "failed to load mission DLL '%s'\n", file);
                return null;
            }

            string relative = CRuntime._makepath(null, dllPath, file, null);
            string? full = CRuntime._fullpath(relative, CRuntime.MAX_PATH);
            if (full == null)
            {
                CopyTruncated(ref path, CRuntime.MAX_PATH, relative);
            }
            else
            {
                path = full;
            }
        }

        object? module = Modules.Load(path);
        if (module == null)
        {
            SERVER_WARNING("Server/dlls.cpp", 310, "failed to load mission DLL '%s'\n", path);
        }
        return module;
    }
}

public static partial class Pub
{
    public static partial class Controller
    {
        public static uint Create(string? dll, string? name, Pub.Controller.CreateParms? parms, Pub.Controller.PRIORITY priority)
        {
            uint id = CFLIDMaker.GetInstance()!.AllocateObjectID();
            if ((id & 0x3FFFFFFF) == 0)
            {
                return id;
            }

            ControllerEntry entry = new();
            entry.instance = null;
            entry.module = null;
            entry.id = id;
            entry.elapsed = 0.0f;
            entry.interval = -1.0f;
            entry.Load(dll, priority);

            if (sending != 0)
            {
                pending.push_back(entry.Clone());
                ControllerEntry controller = pending.back();
                if (!controller.CreateInstance(id, name, parms))
                {
                    controller.Unload();
                    pending.pop_back();
                    return 0;
                }
            }
            else
            {
                StdList<ControllerEntry>.Iterator it = AddController(entry);
                if (!it.Value.CreateInstance(id, name, parms))
                {
                    it.Value.Unload();
                    controllers.erase(it);
                    return 0;
                }
            }

            return id;
        }

        public static void Destroy(uint controller)
        {
            foreach (StdList<ControllerEntry>.Iterator it in destroyed)
            {
                if (it.Value.id == controller)
                {
                    return;
                }
            }

            for (StdList<ControllerEntry>.Iterator it = controllers.begin(); it != controllers.end(); ++it)
            {
                if (it.Value.id == controller)
                {
                    destroyed.push_back(it);

                    uint id = it.Value.id;
                    SendControllerMessage((int)ControllerMessage.CONTROLLER_MSG_DESTROYED, id);
                }
            }
        }

        public static int SetHeartbeatInterval(uint controller, float interval)
        {
            ControllerEntry? entry = FindController(controller);
            if (entry == null)
            {
                return -2;
            }

            entry.interval = interval;
            entry.elapsed = interval * ((float)CRuntime.rand() / 32768.0f);
            return 0;
        }

        public static int _SendMessage(uint controller, int message, object? data)
        {
            RefreshLoadingProgress();

            if ((controller & 0x3FFFFFFF) == 0)
            {
                sending++;
                foreach (ControllerEntry entry2 in controllers)
                {
                    entry2.instance!.handle_message(message, data);
                }
                EndSending();
                return 0;
            }

            ControllerEntry? entry = FindController(controller);
            if (entry == null)
            {
                return -2;
            }
            entry.instance!.handle_message(message, data);
            return 0;
        }
    }
}

public static partial class Globals
{
    public static int SendControllerMessage(int message, object? data)
    {
        const uint all = 0;
        return Pub.Controller._SendMessage(all, message, data);
    }

    public static void UpdateControllers(float delta)
    {
        foreach (StdList<ControllerEntry>.Iterator it in destroyed)
        {
            it.Value.Unload();
            controllers.erase(it);
        }
        destroyed.clear();

        sending++;

        foreach (ControllerEntry controller in controllers)
        {
            if (controller.interval >= 0.0f)
            {
                controller.elapsed += delta;
                if (controller.elapsed >= controller.interval)
                {
                    double beats = global::System.Math.Floor(controller.elapsed / controller.interval);
                    float time = (float)(beats * controller.interval);
                    controller.instance!.handle_message((int)ControllerMessage.CONTROLLER_MSG_HEARTBEAT, time);
                    controller.elapsed -= time;
                }
            }
        }

        EndSending();
    }

    public static bool IsController(uint id)
    {
        return FindController(id) != null;
    }

    public static void LoadControllers(string? ini_file)
    {
        using INI_Reader ini = new();
        if (!ini.open(ini_file, false))
        {
            return;
        }

        while (ini.read_header())
        {
            RefreshLoadingProgress();

            if (!(ini.is_header("Initial SP DLLs") && SinglePlayer()) && !(ini.is_header("Initial MP DLLs") && !SinglePlayer()))
            {
                continue;
            }

            while (ini.read_value())
            {
                if (ini.is_value("path"))
                {
                    dllPath = ini.get_value_string();
                }
                else if (ini.is_value("DLL"))
                {
                    string dll = Text.Fit(ini.get_value_string(0), 259);
                    string name = Text.Fit(ini.get_value_string(1), 259);
                    string order = Text.Fit(ini.get_value_string(2), 31);

                    Pub.Controller.PRIORITY priority = (Pub.Controller.PRIORITY)2;
                    foreach (PriorityName entry in priorityNames)
                    {
                        if (CRuntime.StrICmp(entry.name, order) == 0)
                        {
                            priority = entry.priority;
                            break;
                        }
                    }

                    Pub.Controller.Create(dll, name, null, priority);
                }
            }
        }
    }

    public static void ShutdownControllers()
    {
        controllers.sort((left, right) => left.CompareTo(right));
        for (StdList<ControllerEntry>.ReverseIterator it = controllers.rbegin(); it != controllers.rend(); ++it)
        {
            Pub.Controller.Destroy(it.Value.id);
        }

        UpdateControllers(0.0f);
    }
}

internal static partial class dlls_cpp
{

    public delegate global::Liberty.Game.Content.IDLL? CreateInstanceProc(uint id, string? name, Pub.Controller.CreateParms? parms);

    public delegate void DestroyInstanceProc(global::Liberty.Game.Content.IDLL? instance);

    public partial class ControllerEntry : IClone<ControllerEntry>
    {
        public void Load(string? dll, Pub.Controller.PRIORITY order)
        {
            priority = order;
            module = Pub.DLL_LoadLibrary(dll);
            if (module == null)
            {
                SERVER_ERROR("Server/dlls.cpp", 51, "failed create DLL instance '%s' (make sure file exists)\n", dll);
            }
        }

        public bool CreateInstance(uint controller_id, string? name, Pub.Controller.CreateParms? parms)
        {
            RefreshLoadingProgress();

            instance = null;
            if (module != null)
            {
                CreateInstanceProc? create = Modules.GetProcAddress<CreateInstanceProc>(module, "CreateInstance");
                if (create != null)
                {
                    instance = create(controller_id, name, parms);
                }
            }
            return instance != null;
        }

        public void Unload()
        {
            if (module != null)
            {
                DestroyInstanceProc? destroy = Modules.GetProcAddress<DestroyInstanceProc>(module, "DestroyInstance");
                if (destroy != null && instance != null)
                {
                    destroy(instance);
                }
                Modules.Free(module);
            }
            instance = null;
            module = null;
        }

        public bool CompareTo(ControllerEntry other)
        {
            return id < other.id;
        }

        public global::Liberty.Game.Content.IDLL? instance;
        public object? module;
        public float interval;
        public float elapsed;
        public uint id;
        public Pub.Controller.PRIORITY priority;

        public ControllerEntry Clone()
        {
            ControllerEntry copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(ControllerEntry other)
        {
            instance = other.instance;
            module = other.module;
            interval = other.interval;
            elapsed = other.elapsed;
            id = other.id;
            priority = other.priority;
        }
    }

    public partial class PriorityName
    {
        public string? name;
        public Pub.Controller.PRIORITY priority;
    }

    internal static readonly PriorityName[] priorityNames =
    [
        new() { name = "HIGHEST", priority = (Pub.Controller.PRIORITY)0 },
        new() { name = "ABOVE_NORMAL", priority = (Pub.Controller.PRIORITY)1 },
        new() { name = "NORMAL", priority = (Pub.Controller.PRIORITY)2 },
        new() { name = "BELOW_NORMAL", priority = (Pub.Controller.PRIORITY)3 },
        new() { name = "LOWEST", priority = (Pub.Controller.PRIORITY)4 },
    ];
    internal static string dllPath { get; set => field = Text.Fit(value, 259); } = "";
    internal static StdList<ControllerEntry> controllers = new(() => new ControllerEntry());
    internal static StdList<ControllerEntry> pending = new(() => new ControllerEntry());
    internal static StdList<StdList<ControllerEntry>.Iterator> destroyed = new();
    internal static int sending = 0;

    internal static ControllerEntry? FindController(uint id)
    {
        foreach (ControllerEntry controller in controllers)
        {
            if (controller.id == id)
            {
                return controller;
            }
        }
        foreach (ControllerEntry controller in pending)
        {
            if (controller.id == id)
            {
                return controller;
            }
        }
        return null;
    }

    internal static StdList<ControllerEntry>.Iterator AddController(ControllerEntry entry)
    {
        StdList<ControllerEntry>.Iterator position = controllers.begin();
        while (position != controllers.end() && (int)position.Value.priority < (int)entry.priority)
        {
            ++position;
        }
        return controllers.insert(position, entry.Clone());
    }

    internal static void EndSending()
    {
        if (--sending == 0)
        {
            foreach (ControllerEntry entry in pending)
            {
                AddController(entry);
            }
            pending.clear();
        }
    }
}
