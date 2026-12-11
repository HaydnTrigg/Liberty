global using static Liberty.Game.Common.ObjActivateResult;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public enum ObjActivateResult
{
}

[global::System.Flags]
public enum ControlExclusion : uint
{
    NONE = 0,
    BEHAVIOR = 0x1,
    RESERVED = 0x2,
    PLAYER = 0x4,
    ALL = BEHAVIOR | RESERVED | PLAYER,
}

public abstract partial class CEqObj : CSimple
{

    public new partial class CreateParms : CSimple.CreateParms
    {
        public CreateParms()
        {
            @base = 0;
            vibe = -1;
            voiceID = 0;
        }

        public uint @base;
        public int vibe;
        public Costume costume = new();
        public uint voiceID;
        public EquipDescVector equipment = new();
        public List<CollisionGroupDesc> collisionGroups = new();
    }

    public bool is_cloaked()
    {
        return cloakPercentage >= 1.0f;
    }

    public float get_cloak_percentage()
    {
        return cloakPercentage;
    }

    public override bool is_targetable()
    {
        return targetable && !is_cloaked();
    }

    public partial class DockAnimInfo
    {
        public DockAnimInfo()
        {
            active = false;
            index = -1;
            time = 0.0f;
        }

        public bool active;
        public int index;
        public float time;
    }

    public partial struct BehaviorID
    {
        public BehaviorID()
        {
            id = -1;
        }

        public BehaviorID(int value)
        {
            id = value;
        }

        public readonly int ToInt()
        {
            return id;
        }

        public int id;
    }

    public Archetype.EqObj? eqobjarch()
    {
        return (Archetype.EqObj?)archetype;
    }

    public bool is_base()
    {
        return @base != 0;
    }

    public uint get_base()
    {
        return @base;
    }

    public ref readonly uint get_dock_target()
    {
        return ref dockTarget;
    }

    public float get_power()
    {
        return power;
    }

    public void set_power(float value)
    {
        power = value;
    }

    public float get_max_power()
    {
        return maxPower;
    }

    public float get_power_ratio()
    {
        if (maxPower <= 0.0f)
        {
            return 0.0f;
        }
        return power / maxPower;
    }

    public int get_vibe()
    {
        return vibe;
    }

    public new static CEqObj? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.CEQOBJ_MASK) == CObject.Class.CEQOBJ_MASK ? (CEqObj)@object : null;
    }

    public new static CEqObj? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }

    public CEquipManager equipManager = new();
    public int vibe;
    public Costume commCostume = new();
    public uint voiceID;
    public float cloakPercentage;
    public CArchGroupManager archGroupManager = new();
    public bool recovers;
    public uint @base;
    public uint dockTarget;
    public INotify? notifier;
    public bool explosionSphereValid;
    public float explosionRadius;
    public Vector explosionCenter;
    public List<CEqObj.DockAnimInfo> dockAnimations = [];
    public ControlExclusion controlExclusion;
    public IBehaviorManager? behaviorManager;
    public float power;
    public float maxPower;
    public CEqObj.BehaviorID behaviorID = new();
}
