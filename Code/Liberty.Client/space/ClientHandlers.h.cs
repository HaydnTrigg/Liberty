
using System.Collections.Generic;
namespace Liberty.Client;

public abstract partial class EquippedObj : Simple, INotify
{
    public partial struct GunTarget
    {
        public GunTarget()
        {
        }

        public uint target = 0;
        public ushort subObj = SUBOBJ_ID_NONE;
    }

    public List<ClientEquip> equipment = [];
    public List<ClientFuse> fuses = [];
    public Dictionary<ushort, EquippedObj.GunTarget> targets = [];
    public bool cloaked;
}

public partial class ShipLaneState
{
    public partial struct Flags
    {
        public bool laneSide;
        public bool ringSide;
        public bool travelStarted;
        public bool traveling;
        public bool splashed;
        public bool entered;
        public bool exited;
    }

    public ShipLaneState()
    {
        lane = null;
        flags = default;
    }

    public TradeLane? lane;
    public EffectInstance effect = new();
    public EffectInstance tunnel = new();
    public ShipLaneState.Flags flags;

    protected virtual void Destruct()
    {
        tunnel.Delete();
        effect.Delete();
    }

    public void Delete() => Destruct();
}

public partial class Ship : EquippedObj
{
    public static Ship? cast(GameObject? @object)
    {
        return @object!.kind == (int)OBJDB_SHIP ? (Ship)@object : null;
    }

    public float jettisonTimer;
    public int openBays;
    public IObjAffect.RequestCB? requestCallback;
    public CliThrusterSound? thrusterSound;
    public EffectInstance burnEffect = new();
    public Archetype.Root? pilotArch;
    public ObjectHandle pilot = new();
    public Transform pilotTransform = Transform.Identity;
    public Archetype_Client.ISound? fireFailedSound;
    public Sound.Source? fireFailedSource;
    public float fireFailedTimer;
    public bool hullWarned;
    public int jumpState;
    public bool arrivalSet;
    public ShipLaneState laneState = new();
    public JumpEffect? jumpEffect;
    public bool hullHit;
    public bool shieldHit;
    public bool tradeRequested;
    public bool landing;
}
