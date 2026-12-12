using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Server;

public static class Controllers
{
    public class CreateParameters
    {
        public CreateParameters()
        {
        }

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();
    }

    public enum Priority
    {
        PriorityAboveNormal = 1,
        PriorityNormal = 2,
    }

    public class TimerExpired
    {
        public TimerExpired()
        {
        }

        public TimerExpired(uint id)
        {
            this.Id = id;
            Data = null;
        }

        public uint Id;
        public object? Data;

        public void CopyFrom(TimerExpired other)
        {
            Id = other.Id;
            Data = other.Data;
        }
    }

    public static uint Create(string? dll, string? name, Controllers.CreateParameters? parameters, Controllers.Priority priority)
    {
        uint id = IdMaker.GetInstance()!.AllocateObjectId();
        if ((id & 0x3FFFFFFF) == 0)
        {
            return id;
        }

        ControllerEntry entry = new();
        entry.Instance = null;
        entry.Module = null;
        entry.Id = id;
        entry.TimeSinceHeartbeat = 0.0f;
        entry.HeartbeatInterval = -1.0f;
        entry.Load(dll, priority);

        if (ServerModule.Current._sendingDepth != 0)
        {
            ControllerEntry controller = entry.Clone();
            ServerModule.Current._pendingControllers.Add(controller);
            if (!controller.CreateInstance(id, name, parameters))
            {
                controller.Unload();
                ServerModule.Current._pendingControllers.RemoveAt(ServerModule.Current._pendingControllers.Count - 1);
                return 0;
            }
        }
        else
        {
            LinkedListNode<ControllerEntry> node = AddController(entry);
            if (!node.Value.CreateInstance(id, name, parameters))
            {
                node.Value.Unload();
                ServerModule.Current._controllers.Remove(node);
                return 0;
            }
        }

        return id;
    }

    public static void Destroy(uint controller)
    {
        foreach (LinkedListNode<ControllerEntry> node in ServerModule.Current._destroyedControllers)
        {
            if (node.Value.Id == controller)
            {
                return;
            }
        }

        for (LinkedListNode<ControllerEntry>? node = ServerModule.Current._controllers.First; node != null; node = node.Next)
        {
            if (node.Value.Id == controller)
            {
                ServerModule.Current._destroyedControllers.Add(node);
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

        entry.HeartbeatInterval = interval;
        entry.TimeSinceHeartbeat = interval * GameRandom.NextSingle();
    }

    public static bool SendMessage(uint controller, int message, object? data)
    {
        LoadingProgress.Refresh();

        if ((controller & 0x3FFFFFFF) == 0)
        {
            ServerModule.Current._sendingDepth++;
            foreach (ControllerEntry listener in ServerModule.Current._controllers)
            {
                listener.Instance!.HandleMessage(message, data);
            }
            EndSending();
            return true;
        }

        ControllerEntry? entry = FindController(controller);
        if (entry == null)
        {
            return false;
        }
        entry.Instance!.HandleMessage(message, data);
        return true;
    }

    public static void SendToAll(int message, object? data)
    {
        const uint All = 0;
        Controllers.SendMessage(All, message, data);
    }

    public static void Update(float delta)
    {
        foreach (LinkedListNode<ControllerEntry> node in ServerModule.Current._destroyedControllers)
        {
            node.Value.Unload();
            ServerModule.Current._controllers.Remove(node);
        }
        ServerModule.Current._destroyedControllers.Clear();

        ServerModule.Current._sendingDepth++;

        foreach (ControllerEntry controller in ServerModule.Current._controllers)
        {
            if (controller.HeartbeatInterval >= 0.0f)
            {
                controller.TimeSinceHeartbeat += delta;
                if (controller.TimeSinceHeartbeat >= controller.HeartbeatInterval)
                {
                    double beats = global::System.Math.Floor(controller.TimeSinceHeartbeat / controller.HeartbeatInterval);
                    float time = (float)(beats * controller.HeartbeatInterval);
                    controller.Instance!.HandleMessage((int)ControllerMessage.Heartbeat, time);
                    controller.TimeSinceHeartbeat -= time;
                }
            }
        }

        EndSending();
    }

    public static bool IsController(uint id)
    {
        return FindController(id) != null;
    }

    public static void Load(string? iniFile)
    {
        IniFileReader ini = new();
        if (!ini.Open(iniFile))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            LoadingProgress.Refresh();

            if (!(ini.IsHeader("Initial SP DLLs") && GameMode.IsSinglePlayer()) && !(ini.IsHeader("Initial MP DLLs") && !GameMode.IsSinglePlayer()))
            {
                continue;
            }

            while (ini.ReadValue())
            {
                if (ini.IsValue("path"))
                {
                    ServerModule.Current._dllPath = ini.GetValueString();
                }
                else if (ini.IsValue("DLL"))
                {
                    string? dll = ini.GetValueString(0);
                    string? name = ini.GetValueString(1);
                    string? order = ini.GetValueString(2);

                    Controllers.Priority priority = (Controllers.Priority)2;
                    foreach (PriorityName entry in s_priorityNames)
                    {
                        if (string.Equals(entry.Name, order, global::System.StringComparison.OrdinalIgnoreCase))
                        {
                            priority = entry.Priority;
                            break;
                        }
                    }

                    Controllers.Create(dll, name, null, priority);
                }
            }
        }
    }

    public static void Shutdown()
    {
        List<LinkedListNode<ControllerEntry>> nodes = new();
        for (LinkedListNode<ControllerEntry>? node = ServerModule.Current._controllers.First; node != null; node = node.Next)
        {
            nodes.Add(node);
        }
        foreach (LinkedListNode<ControllerEntry> node in global::System.Linq.Enumerable.OrderBy(nodes, node => node.Value.Id))
        {
            ServerModule.Current._controllers.Remove(node);
            ServerModule.Current._controllers.AddLast(node);
        }
        for (LinkedListNode<ControllerEntry>? node = ServerModule.Current._controllers.Last; node != null; node = node.Previous)
        {
            Controllers.Destroy(node.Value.Id);
        }

        Update(0.0f);
    }

    public static bool IsModule(string? dll, string module)
    {
        string file = global::System.IO.Path.GetFileName(dll ?? "");
        return file.Equals(module, global::System.StringComparison.OrdinalIgnoreCase) ||
            file.Equals(module + ".dll", global::System.StringComparison.OrdinalIgnoreCase);
    }

    internal static readonly ImmutableArray<PriorityName> s_priorityNames =
    [
        new() { Name = "HIGHEST", Priority = (Controllers.Priority)0 },
        new() { Name = "ABOVE_NORMAL", Priority = (Controllers.Priority)1 },
        new() { Name = "NORMAL", Priority = (Controllers.Priority)2 },
        new() { Name = "BELOW_NORMAL", Priority = (Controllers.Priority)3 },
        new() { Name = "LOWEST", Priority = (Controllers.Priority)4 },
    ];

    internal static ControllerEntry? FindController(uint id)
    {
        foreach (ControllerEntry controller in ServerModule.Current._controllers)
        {
            if (controller.Id == id)
            {
                return controller;
            }
        }
        foreach (ControllerEntry controller in ServerModule.Current._pendingControllers)
        {
            if (controller.Id == id)
            {
                return controller;
            }
        }
        return null;
    }

    internal static LinkedListNode<ControllerEntry> AddController(ControllerEntry entry)
    {
        LinkedListNode<ControllerEntry>? position = ServerModule.Current._controllers.First;
        while (position != null && (int)position.Value.Priority < (int)entry.Priority)
        {
            position = position.Next;
        }
        return position != null ? ServerModule.Current._controllers.AddBefore(position, entry.Clone()) : ServerModule.Current._controllers.AddLast(entry.Clone());
    }

    internal static void EndSending()
    {
        if (--ServerModule.Current._sendingDepth == 0)
        {
            foreach (ControllerEntry entry in ServerModule.Current._pendingControllers)
            {
                AddController(entry);
            }
            ServerModule.Current._pendingControllers.Clear();
        }
    }
}
