using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class CSolar : CEqObj
{
    public new partial class CreateParms : CEqObj.CreateParms
    {
        public CreateParms()
        {
            visit = 0;
            destructible = false;
            dynamic = false;
            destSystem = 0;
            prevRing = 0;
            nextRing = 0;
            tradelaneSpaceName = 0;
            atmosphereRange = 0.0f;
            dockBase = 0;
        }

        public ID_String nickname = new();
        public VisitFlags visit;
        public ID_String parent = new();
        public bool destructible;
        public bool dynamic;
        public uint destSystem;
        public ID_String destGate = new();
        public uint prevRing;
        public uint nextRing;
        public uint tradelaneSpaceName;
        public float atmosphereRange;
        public uint dockBase;
        public List<CacheString> animations = [];
    }

    public bool is_planetary()
    {
        return (type & (OBJ_MOON | OBJ_PLANET | OBJ_SUN)) != 0;
    }

    public bool is_system_gate()
    {
        return type == (type & OBJ_GATES);
    }

    public bool is_waypoint()
    {
        return (type & OBJ_WAYPOINT) != 0;
    }

    public bool is_lane_ring()
    {
        return (type & OBJ_TRADELANE_RING) != 0;
    }

    public Archetype.Solar? solararch()
    {
        return (Archetype.Solar?)archetype;
    }

    public uint get_dest_system()
    {
        return jumpSystem;
    }

    public float get_atmosphere_range()
    {
        return atmosphereRange;
    }

    public uint get_prev_trade_ring()
    {
        return prevRing;
    }

    public uint get_next_trade_ring()
    {
        return nextRing;
    }

    public new static CSolar? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.CSOLAR_OBJECT) == CObject.Class.CSOLAR_OBJECT ? (CSolar)@object : null;
    }

    public new static CSolar? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }

    public uint nickname;
    public bool destructible;
    public bool dynamic;
    public float atmosphereRange;
    public uint jumpSystem;
    public uint jumpObject;
    public bool activated;
    public ContinualAnimHandle continualAnim = new();
    public int gateState;
    public float gateTimer;
    public List<ContinualAnimHandle> animations = [];
    public uint prevRing;
    public uint nextRing;
    public uint tradelaneSpaceName;
    public VisitFlags visitValue;
    public ID_String parentNickname = new();
}
