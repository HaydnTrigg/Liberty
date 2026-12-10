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
        public abstract void cargo(uint good, int count, ushort id);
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
            PRIORITY_HIGHEST = 0,
            PRIORITY_ABOVE_NORMAL = 1,
            PRIORITY_NORMAL = 2,
            PRIORITY_BELOW_NORMAL = 3,
            PRIORITY_LOWEST = 4,
        }

        public partial class TimerExpired : IClone<TimerExpired>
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

            public TimerExpired Clone()
            {
                TimerExpired copy = new();
                copy.CopyFrom(this);
                return copy;
            }

            public void CopyFrom(TimerExpired other)
            {
                id = other.id;
                data = other.data;
            }
        }
    }

    public static partial class Player
    {
        public partial class MissionObjective : IClone<MissionObjective>
        {
            public MissionObjective()
            {
                unknown00 = 1;
            }

            public uint unknown00;
            public FmtStr text = new();

            protected virtual void Destruct()
            {
                text.Delete();
            }

            public void Delete() => Destruct();

            public MissionObjective Clone()
            {
                MissionObjective copy = new();
                copy.CopyFrom(this);
                return copy;
            }

            public void CopyFrom(MissionObjective other)
            {
                unknown00 = other.unknown00;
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
            public int unknown08;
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

        public partial class LootInfo : IClone<LootInfo>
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
                flag = 0;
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
            public uint flag;

            public LootInfo Clone()
            {
                LootInfo copy = new();
                copy.CopyFrom(this);
                return copy;
            }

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
                flag = other.flag;
            }
        }

        public partial class TerminalInfo
        {
            public string hardpoint { get; set => field = Text.Fit(value, 31); } = "";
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
            public string nickname { get; set => field = Text.Fit(value, 31); } = "";
            public Vector position;
            public uint archID;
            public uint idsName;
            public uint idsInfo;
            public string reputation { get; set => field = Text.Fit(value, 31); } = "";
            public uint dockWith;
            public uint gotoSystem;
            public uint system;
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
            public ID_String[] destination = new ID_String[10];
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
                groupName = 0;
                loadout = 0;
                vibe = -1;
                voiceID = 0;
                @base = 0;
                hitPts = -1;
                unknownB4 = 0;
                flag = 0;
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
            public uint groupName;
            public uint loadout;
            public OwnerList<Pub.SpaceObj.CargoDesc> cargo = new();
            public Costume costume = new();
            public int vibe;
            public uint voiceID;
            public uint @base;
            public int hitPts;
            public uint unknownB4;
            public uint flag;
            public uint rank;
        }

        public partial class SolarInfo
        {
            public SolarInfo()
            {
                unknown00 = 0;
                archID = 0;
                system = 0;
                position = new Vector(0.0f, 0.0f, 0.0f);
                loadout = 0;
                vibe = -1;
                voiceID = 0;
                @base = 0;
                unknown80 = true;
                hitPts = -1;
                unknownC8 = 0;
                flag = 0;
                nickname = "";
                orientation = Matrix3.Identity;
            }

            public uint unknown00;
            public uint archID;
            public uint system;
            public Vector position;
            public Matrix3 orientation;
            public uint loadout;
            public Costume costume = new();
            public int vibe;
            public uint voiceID;
            public uint @base;
            public bool unknown80;
            public int hitPts;
            public string nickname { get; set => field = Text.Fit(value, 63); } = "";
            public uint unknownC8;
            public uint flag;
        }
    }
}
