
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Server;
using static Liberty.Game.Server.dlls_cpp;

public static partial class Pub
{
    public static global::Liberty.Game.Content.ContentModule? DLL_LoadLibrary(string? file)
    {
        string path = file!.StartsWith('\\') || (file.Length > 1 && file[1] == ':') ? file :
            global::System.IO.Path.GetFullPath(MakePath(ServerModule.Current.dllPath, file, null));

        if (Globals.IsModule(path, "Content"))
        {
            return global::Liberty.Game.Content.ContentModule.Load();
        }
        SERVER_WARNING("Server/dlls.cpp", 310, $"failed to load mission DLL '{path}'\n");
        return null;
    }
}

public static partial class Globals
{
    public static bool IsModule(string? dll, string module)
    {
        string file = global::System.IO.Path.GetFileName(dll ?? "");
        return file.Equals(module, global::System.StringComparison.OrdinalIgnoreCase) ||
            file.Equals(module + ".dll", global::System.StringComparison.OrdinalIgnoreCase);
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

            if (ServerModule.Current.sending != 0)
            {
                ControllerEntry controller = entry.Clone();
                ServerModule.Current.pending.Add(controller);
                if (!controller.CreateInstance(id, name, parms))
                {
                    controller.Unload();
                    ServerModule.Current.pending.RemoveAt(ServerModule.Current.pending.Count - 1);
                    return 0;
                }
            }
            else
            {
                LinkedListNode<ControllerEntry> node = AddController(entry);
                if (!node.Value.CreateInstance(id, name, parms))
                {
                    node.Value.Unload();
                    ServerModule.Current.controllers.Remove(node);
                    return 0;
                }
            }

            return id;
        }

        public static void Destroy(uint controller)
        {
            foreach (LinkedListNode<ControllerEntry> node in ServerModule.Current.destroyed)
            {
                if (node.Value.id == controller)
                {
                    return;
                }
            }

            for (LinkedListNode<ControllerEntry>? node = ServerModule.Current.controllers.First; node != null; node = node.Next)
            {
                if (node.Value.id == controller)
                {
                    ServerModule.Current.destroyed.Add(node);
                }
            }
        }

        public static void SetHeartbeatInterval(uint controller, float interval)
        {
            ControllerEntry? entry = FindController(controller);
            if (entry == null)
            {
                return;
            }

            entry.interval = interval;
            entry.elapsed = interval * GameRandom.NextSingle();
        }

        public static bool _SendMessage(uint controller, int message, object? data)
        {
            RefreshLoadingProgress();

            if ((controller & 0x3FFFFFFF) == 0)
            {
                ServerModule.Current.sending++;
                foreach (ControllerEntry entry2 in ServerModule.Current.controllers)
                {
                    entry2.instance!.handle_message(message, data);
                }
                EndSending();
                return true;
            }

            ControllerEntry? entry = FindController(controller);
            if (entry == null)
            {
                return false;
            }
            entry.instance!.handle_message(message, data);
            return true;
        }
    }
}

public static partial class Globals
{
    public static void SendControllerMessage(int message, object? data)
    {
        const uint all = 0;
        Pub.Controller._SendMessage(all, message, data);
    }

    public static void UpdateControllers(float delta)
    {
        foreach (LinkedListNode<ControllerEntry> node in ServerModule.Current.destroyed)
        {
            node.Value.Unload();
            ServerModule.Current.controllers.Remove(node);
        }
        ServerModule.Current.destroyed.Clear();

        ServerModule.Current.sending++;

        foreach (ControllerEntry controller in ServerModule.Current.controllers)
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
        INI_Reader ini = new();
        if (!ini.open(ini_file))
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
                    ServerModule.Current.dllPath = ini.get_value_string();
                }
                else if (ini.is_value("DLL"))
                {
                    string? dll = ini.get_value_string(0);
                    string? name = ini.get_value_string(1);
                    string? order = ini.get_value_string(2);

                    Pub.Controller.PRIORITY priority = (Pub.Controller.PRIORITY)2;
                    foreach (PriorityName entry in priorityNames)
                    {
                        if (string.Equals(entry.name, order, global::System.StringComparison.OrdinalIgnoreCase))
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
        List<LinkedListNode<ControllerEntry>> nodes = new();
        for (LinkedListNode<ControllerEntry>? node = ServerModule.Current.controllers.First; node != null; node = node.Next)
        {
            nodes.Add(node);
        }
        foreach (LinkedListNode<ControllerEntry> node in global::System.Linq.Enumerable.OrderBy(nodes, node => node.Value.id))
        {
            ServerModule.Current.controllers.Remove(node);
            ServerModule.Current.controllers.AddLast(node);
        }
        for (LinkedListNode<ControllerEntry>? node = ServerModule.Current.controllers.Last; node != null; node = node.Previous)
        {
            Pub.Controller.Destroy(node.Value.id);
        }

        UpdateControllers(0.0f);
    }
}

internal static partial class dlls_cpp
{

    public partial class ControllerEntry
    {
        public void Load(string? dll, Pub.Controller.PRIORITY order)
        {
            priority = order;
            module = Pub.DLL_LoadLibrary(dll);
            if (module == null)
            {
                SERVER_ERROR("Server/dlls.cpp", 51, $"failed create DLL instance '{dll}' (make sure file exists)\n");
            }
        }

        public bool CreateInstance(uint controller_id, string? name, Pub.Controller.CreateParms? parms)
        {
            RefreshLoadingProgress();

            instance = null;
            if (module != null)
            {
                instance = global::Liberty.Game.Content.Globals.CreateInstance(controller_id, name, parms);
            }
            return instance != null;
        }

        public void Unload()
        {
            if (module != null)
            {
                if (instance != null)
                {
                    global::Liberty.Game.Content.Globals.DestroyInstance(instance);
                }
                module.Free();
            }
            instance = null;
            module = null;
        }

        public global::Liberty.Game.Content.IDLL? instance;
        public global::Liberty.Game.Content.ContentModule? module;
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

    public sealed partial class PriorityName
    {
        public string? name { get; init; }
        public Pub.Controller.PRIORITY priority { get; init; }
    }

    internal static readonly ImmutableArray<PriorityName> priorityNames =
    [
        new() { name = "HIGHEST", priority = (Pub.Controller.PRIORITY)0 },
        new() { name = "ABOVE_NORMAL", priority = (Pub.Controller.PRIORITY)1 },
        new() { name = "NORMAL", priority = (Pub.Controller.PRIORITY)2 },
        new() { name = "BELOW_NORMAL", priority = (Pub.Controller.PRIORITY)3 },
        new() { name = "LOWEST", priority = (Pub.Controller.PRIORITY)4 },
    ];

    internal static ControllerEntry? FindController(uint id)
    {
        foreach (ControllerEntry controller in ServerModule.Current.controllers)
        {
            if (controller.id == id)
            {
                return controller;
            }
        }
        foreach (ControllerEntry controller in ServerModule.Current.pending)
        {
            if (controller.id == id)
            {
                return controller;
            }
        }
        return null;
    }

    internal static LinkedListNode<ControllerEntry> AddController(ControllerEntry entry)
    {
        LinkedListNode<ControllerEntry>? position = ServerModule.Current.controllers.First;
        while (position != null && (int)position.Value.priority < (int)entry.priority)
        {
            position = position.Next;
        }
        return position != null ? ServerModule.Current.controllers.AddBefore(position, entry.Clone()) : ServerModule.Current.controllers.AddLast(entry.Clone());
    }

    internal static void EndSending()
    {
        if (--ServerModule.Current.sending == 0)
        {
            foreach (ControllerEntry entry in ServerModule.Current.pending)
            {
                AddController(entry);
            }
            ServerModule.Current.pending.Clear();
        }
    }
}

public sealed partial class ServerModule
{
    internal string dllPath = "";
    internal readonly LinkedList<dlls_cpp.ControllerEntry> controllers = new();
    internal readonly List<dlls_cpp.ControllerEntry> pending = new();
    internal readonly List<LinkedListNode<dlls_cpp.ControllerEntry>> destroyed = new();
    internal int sending = 0;
}
