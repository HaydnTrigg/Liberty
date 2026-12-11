global using static Liberty.Game.Server.ConnectionType;
global using static Liberty.Game.Server.DOCK_HOST_RESPONSE;
global using static Liberty.Game.Server.DestroyType;
global using static Liberty.Game.Server.EQUIPMENT_RTYPE;
global using static Liberty.Game.Server.MVEmptyReason;
global using static Liberty.Game.Server.MissionMessageType;

namespace Liberty.Game.Server;

public enum DestroyType
{
    VANISH = 0,
    FUSE = 1,
}

public enum EQUIPMENT_RTYPE
{
}

public enum DOCK_HOST_RESPONSE
{
    ACCESS_DENIED = 1,
    DOCK_DENIED = 2,
    DOCK_IN_USE = 3,
    PROCEED_DOCK = 4,
    DOCK = 5,
}

public enum MissionMessageType
{
    MISSION_MESSAGE_FAILED = 0,
    MISSION_MESSAGE_SUCCEEDED = 1,
    MISSION_MESSAGE_FAILURE = 2,
    MISSION_MESSAGE_SUCCESS = 3,
    MISSION_MESSAGE_OBJECTIVE = 7,
    MISSION_MESSAGE_HISTORY = 8,
    MISSION_MESSAGE_OBJECTIVE_HISTORY = 9,
    MISSION_MESSAGE_START = 10,
}

public enum ConnectionType
{
    CONNECTION_ANY = 0,
    CONNECTION_JUMP_GATE = 1,
    CONNECTION_JUMP_HOLE = 2,
}

public enum MVEmptyReason
{
}

public static partial class Pub
{
    public abstract partial class CargoEnumerator
    {
        public abstract void cargo(uint good, ushort id);
    }

    public static partial class Audio
    {
        public partial struct Tryptich
        {
            public Tryptich()
            {
                spaceMusic = 0;
                dangerMusic = 0;
                battleMusic = 0;
                overrideMusic = 0;
                playOnce = false;
                crossFadeDuration = -1.0f;
            }

            public uint spaceMusic;
            public uint dangerMusic;
            public uint battleMusic;
            public uint overrideMusic;
            public bool playOnce;
            public float crossFadeDuration;
        }
    }

    public static partial class Controller
    {
        public partial class CreateParms
        {
            public CreateParms()
            {
            }

            protected virtual void Destruct()
            {
            }

            public void Delete() => Destruct();
        }

        public enum PRIORITY
        {
            PRIORITY_ABOVE_NORMAL = 1,
            PRIORITY_NORMAL = 2,
        }

        public partial class TimerExpired
        {
            public TimerExpired()
            {
            }

            public TimerExpired(uint id)
            {
                this.id = id;
                data = null;
            }

            public uint id;
            public object? data;

            public void CopyFrom(TimerExpired other)
            {
                id = other.id;
                data = other.data;
            }
        }
    }

    public static partial class Player
    {
        public enum ObjectiveKind : uint
        {
            Done = 3,
            Hidden = 9,
            Step = 10,
        }

        [global::System.Flags]
        public enum ObjectiveChanges : uint
        {
            None = 0,
            Queued = 0x10,
            Logged = 0x20,
            QueueAgain = 0x40,
            Reset = 0x80,
            RepeatChanges = 0x100,
        }

        public partial class MissionObjective
        {
            public const uint KIND_MASK = 0x0F;

            public ObjectiveKind kind = (ObjectiveKind)1;
            public ObjectiveChanges changes;
            public FmtStr text = new();

            public uint State
            {
                get => (uint)kind | (uint)changes;
                set
                {
                    kind = (ObjectiveKind)(value & KIND_MASK);
                    changes = (ObjectiveChanges)(value & ~KIND_MASK);
                }
            }

            protected virtual void Destruct()
            {
                text.Delete();
            }

            public void Delete() => Destruct();

            public void CopyFrom(MissionObjective other)
            {
                kind = other.kind;
                changes = other.changes;
                text.CopyFrom(other.text);
            }
        }
    }

    public static partial class Reputation
    {
        public abstract partial class Enumerator
        {
            public abstract bool process(uint group);
        }
    }

    public static partial class SpaceObj
    {
        public partial class CargoDesc
        {
            public uint good;
            public uint count;
        }

        public partial class EQInfo
        {
            public int type;
            public bool activate;
        }

        public partial class EQScanInfo : Pub.SpaceObj.EQInfo
        {
            public uint target;
            public EquipDescVector cargo = new();

            protected virtual void Destruct()
            {
                cargo.Delete();
            }

            public void Delete() => Destruct();
        }

        public partial class LootInfo
        {
            public LootInfo()
            {
                system = 0;
                archID = 0;
                infocard = 0;
                owner = 0;
                velocity = new Vector(0.0f, 0.0f, 0.0f);
                position = new Vector(0.0f, 0.0f, 0.0f);
                angularVelocity = new Vector(0.0f, 0.0f, 0.0f);
                count = 0;
                hitPtsPercentage = 0.0f;
                canAITractor = true;
                isMissionLoot = false;
                flaggedClient = 0;
                orientation = Matrix3.Identity;
            }

            public uint system;
            public uint archID;
            public uint infocard;
            public uint owner;
            public Vector velocity;
            public Vector position;
            public Matrix3 orientation;
            public Vector angularVelocity;
            public uint count;
            public float hitPtsPercentage;
            public bool canAITractor;
            public bool isMissionLoot;
            public uint flaggedClient;

            public void CopyFrom(LootInfo other)
            {
                system = other.system;
                archID = other.archID;
                infocard = other.infocard;
                owner = other.owner;
                velocity = other.velocity;
                position = other.position;
                orientation = other.orientation;
                angularVelocity = other.angularVelocity;
                count = other.count;
                hitPtsPercentage = other.hitPtsPercentage;
                canAITractor = other.canAITractor;
                isMissionLoot = other.isMissionLoot;
                flaggedClient = other.flaggedClient;
            }
        }

        public partial class TerminalInfo
        {
            public string hardpoint = "";
            public int type;
        }

        public enum PosSelectionType
        {
        }
    }

    public static partial class System
    {
        public partial class SysObj
        {
            public string nickname = "";
            public Vector position;
            public uint dockWith;
        }

        public abstract partial class SysObjEnumerator
        {
            public abstract bool Invoke(Pub.System.SysObj @object);
        }

        public abstract partial class ZoneEnumerator
        {
            public abstract void zone(uint id, INI_Reader ini);
        }

        public partial class ConnectionEnumerator
        {
            public ConnectionEnumerator()
            {
                count = 0;
            }

            public uint[] system = new uint[10];
            public uint[] @object = new uint[10];
            public Vector[] position = new Vector[10];
            public uint count;
        }
    }
}

public static partial class Pub
{
    public static partial class SpaceObj
    {
        public partial class ShipInfo
        {
            public ShipInfo()
            {
                controller = 0;
                system = 0;
                archID = 0;
                position = new Vector(0.0f, 0.0f, 0.0f);
                angularVelocity = new Vector(0.0f, 0.0f, 0.0f);
                velocity = new Vector(0.0f, 0.0f, 0.0f);
                loadout = 0;
                vibe = -1;
                voiceID = 0;
                @base = 0;
                hitPts = -1;
                flaggedClient = 0;
                rank = 0;
                orientation = Matrix3.Identity;
            }

            public uint controller;
            public uint system;
            public uint archID;
            public Vector position;
            public Vector angularVelocity;
            public Vector velocity;
            public Matrix3 orientation;
            public uint loadout;
            public OwnerList<Pub.SpaceObj.CargoDesc> cargo = new();
            public Costume costume = new();
            public int vibe;
            public uint voiceID;
            public uint @base;
            public int hitPts;
            public uint flaggedClient;
            public uint rank;
        }

        public partial class SolarInfo
        {
            public SolarInfo()
            {
                archID = 0;
                system = 0;
                position = new Vector(0.0f, 0.0f, 0.0f);
                loadout = 0;
                vibe = -1;
                voiceID = 0;
                @base = 0;
                visit = VisitFlags.SEEN;
                hitPts = -1;
                flaggedClient = 0;
                nickname = "";
                orientation = Matrix3.Identity;
            }

            public uint archID;
            public uint system;
            public Vector position;
            public Matrix3 orientation;
            public uint loadout;
            public Costume costume = new();
            public int vibe;
            public uint voiceID;
            public uint @base;
            public VisitFlags visit;
            public int hitPts;
            public string nickname = "";
            public uint flaggedClient;
        }
    }
}
