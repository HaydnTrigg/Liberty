
namespace Liberty.Game.Content;

public partial class GcsCommRecord : IClone<GcsCommRecord>
{
    public GcsCommRecord(uint system, uint sender, uint receiver, uint line, float time)
    {
        this.system = system;
        this.sender = sender;
        this.receiver = receiver;
        this.line = line;
        elapsed = 0.0f;
        this.time = time;
    }

    public uint system;
    public uint sender;
    public uint receiver;
    public uint line;
    public float elapsed;
    public float time;

    public GcsCommRecord Clone()
    {
        GcsCommRecord copy = new(system, sender, receiver, line, time);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(GcsCommRecord other)
    {
        system = other.system;
        sender = other.sender;
        receiver = other.receiver;
        line = other.line;
        elapsed = other.elapsed;
        time = other.time;
    }
}

public partial class GcsLine
{
    public GcsLine(SystemInfo? sys, uint from, uint to)
    {
        sender = from;
        receiver = to;
        voice = 0;
        costume = 0;
        system = sys;
        text = 0;
        sender_name = 0;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public uint sender;
    public uint receiver;
    public uint voice;
    public int costume;
    public StdVector<uint> lines = new();
    public SystemInfo? system;
    public uint text;
    public uint sender_name;
}

public abstract partial class GcsCopyableLine : GcsLine
{
    public GcsCopyableLine(SystemInfo? sys, uint from, uint to) : base(sys, from, to)
    {
    }

    public abstract GcsCopyableLine? clone();
}

public partial class GcsPlayerLine : GcsCopyableLine, IClone<GcsPlayerLine>
{
    public StdVector<uint> clients = new();

    public GcsPlayerLine Clone()
    {
        GcsPlayerLine copy = new(system);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(GcsPlayerLine other)
    {
        sender = other.sender;
        receiver = other.receiver;
        voice = other.voice;
        costume = other.costume;
        lines.CopyFrom(other.lines);
        system = other.system;
        text = other.text;
        sender_name = other.sender_name;
        clients.CopyFrom(other.clients);
    }
}

public abstract partial class GcsSequence
{
    public GcsSequence()
    {
        done = false;
    }

    public abstract bool is_valid();

    public virtual bool is_done()
    {
        return done;
    }

    public StdVector<GcsLine?> lines = new();
    public bool done;
}

public abstract partial class GcsCopyableSequence : GcsSequence
{
    public abstract GcsCopyableSequence? clone();
}

public abstract partial class GcsEvent
{
    public GcsEvent(SystemInfo? system)
    {
        this.system = system;
    }

    public abstract int get_type();

    public SystemInfo? system;
}

public abstract partial class GcsCommEvent : GcsEvent
{
    public GcsCommEvent(SystemInfo? system) : base(system)
    {
    }

    public GcsCommEvent(SystemInfo? system, uint sender, uint receiver) : base(system)
    {
        this.sender = sender;
        this.receiver = receiver;
    }

    public uint sender;
    public uint receiver;
}

public partial class GcsDockEvent : GcsCommEvent
{
    public GcsDockEvent(SystemInfo? system) : base(system, 0, 0)
    {
        number = -1;
        dock_type = 0;
        response = 5;
        cleared = false;
    }

    public GcsDockEvent(SystemInfo? system, uint target, uint ship, int response) : base(system, target, ship)
    {
        number = -1;
        dock_type = 0;
        this.response = response;
        cleared = false;
    }

    public override int get_type()
    {
        return 2;
    }

    public int number;
    public int dock_type;
    public int response;
    public bool cleared;
}

public partial class GcsLaunchEvent : GcsCommEvent
{
    public GcsLaunchEvent(SystemInfo? system) : base(system)
    {
    }

    public override int get_type()
    {
        return 3;
    }

    public int number;
    public int dock_type;
}

public partial class GcsScanEvent : GcsEvent
{
    public GcsScanEvent(SystemInfo? system, int kind, uint receiver) : base(system)
    {
        this.kind = kind;
        this.receiver = receiver;
        loot = 0;
        good = 0;
        response = 1;
    }

    public GcsScanEvent(SystemInfo? system, int kind, uint scanner, uint target, uint other, uint good, int response) : base(system)
    {
        this.kind = kind;
        receiver = scanner;
        this.target = target;
        loot = other;
        this.good = good;
        this.response = response;
    }

    public override int get_type()
    {
        return kind;
    }

    public int kind;
    public uint receiver;
    public uint target;
    public uint loot;
    public uint good;
    public int response;
}

public partial class GcsManager : Singleton<GcsManager>
{
    public bool enabled;
    public StdList<GcsSequence?> sequences = new();
    public StdVector<GcsCommRecord> records = new();
    public static GcsManager instance;
}

public abstract partial class GcsHandler
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract void handle(int message, object? data);

    public abstract int get_type();
}

public partial class GcsPhantomHandler : GcsHandler
{
    public override int get_type()
    {
        return 0;
    }

    public bool is_pending(uint ship, long phantom)
    {
        for (StdList<StdPair<long, uint>>.Iterator it = pending.begin(); it != pending.end(); ++it)
        {
            if ((it.Value.first == phantom || it.Value.first == 0) && it.Value.second == ship)
            {
                return true;
            }
        }
        return false;
    }

    public StdMap<uint, StdMap<object?, uint>> phantoms = new(() => new StdMap<object?, uint>(ObjectSerial.Order<object>.Instance));
    public StdList<StdPair<long, uint>> pending = new();
}

public partial class GcsHandlerList
{
    public StdVector<GcsHandler?> handlers = new();
}
