using System;
using System.Collections.Generic;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server;

public sealed class ServerModule
{
    internal readonly BaseDatabase _baseDatabase = new();

    internal readonly IdAllocator _characterIds = new();
    internal readonly IdAllocator _behaviorIds = new();
    internal readonly IdAllocator _ambientIds = new();
    internal readonly IdAllocator _missionIds = new();
    internal readonly IdAllocator _newsIds = new();

    internal readonly BasePosition _lastBasePosition = new();

    internal string _dllPath = "";
    internal readonly LinkedList<ControllerEntry> _controllers = new();
    internal readonly List<ControllerEntry> _pendingControllers = new();
    internal readonly List<LinkedListNode<ControllerEntry>> _destroyedControllers = new();
    internal int _sendingDepth = 0;

    internal readonly global::System.Collections.Generic.LinkedList<ControllerTimer> _timers = new();

    internal uint _lastGroupId;

    internal readonly Timing.Delta _gameClock = new();
    internal double _startTime = 0.0;
    internal double _elapsedTime = 0.0;
    internal readonly global::System.Collections.BitArray _reputationIds = new((int)Reputations.IdCount);
    internal uint _lastReputationId = 0;

    internal IClient? _client;
    internal IChatClient? _chatClient;

    internal IClient Client => _client ?? throw new InvalidOperationException("The game server has no client interface.");

    internal IChatClient ChatClient => _chatClient ?? throw new InvalidOperationException("The game server has no chat client interface.");
    internal string _initialWorld = "";

    internal bool _allowPvp = true;

    public readonly PlayerDatabase Players = new();

    internal string _lastSaveFile = "";

    internal string _cheatMessage = "Possible cheating detected: ";
    internal readonly byte[] _cheatChat = new byte[512];

    public readonly GameServer Server = new();

    internal readonly byte[] _commandBuffer = new byte[1024];
    internal readonly byte[] _chatBuffer = new byte[1024];

    private static ServerModule? s_current;

    public static ServerModule Current => s_current ?? throw new InvalidOperationException("The server is not loaded.");

    public static bool IsLoaded => s_current != null;

    private ServerModule()
    {
        s_current = this;
    }

    private int _loads;

    public static ServerModule Load()
    {
        if (!IsLoaded)
        {
            _ = new ServerModule();
        }
        Current._loads++;
        return Current;
    }

    public void Free()
    {
        if (--_loads == 0)
        {
            s_current = null;
        }
    }

    internal readonly Dictionary<SystemId, AsteroidFields.SystemFields> _asteroidSystems = new();

    internal readonly global::System.Collections.Generic.List<Phantom.Listener> _phantoms = new();
    internal bool _phantomsUpdating;

    internal readonly ServerFuseDatabase _fuseDatabase = new();

    internal int _freeTerminal;

    internal readonly Watcher<ServerObject> _lastFoundObject = new();

    internal readonly List<ServerShip> _jumpedShips = new();

    internal readonly List<HomelessObject> _homelessObjects = new();

    internal readonly global::System.Collections.Generic.SortedDictionary<SystemId, StarSystem> _systemMap = new();
    internal readonly global::System.Collections.Generic.Dictionary<ObjectId, ServerObject> _globalSolarMap = new();
    internal readonly global::System.Collections.Generic.Dictionary<ObjectId, ServerObject> _globalNonSolarMap = new();
}
