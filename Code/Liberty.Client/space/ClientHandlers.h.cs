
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

    private byte bitfield0;
    public bool unknownB0 { get => ((bitfield0 >> 0) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
    public StdList<ClientEquip?> equipment = new();
    public StdList<ClientFuse> fuses = new();
    public StdMap<ushort, EquippedObj.GunTarget> targets = new(() => new EquippedObj.GunTarget());
    public bool cloaked;
}

public partial class ShipLaneState
{
    public partial struct Flags
    {
        private byte bitfield0;
        public bool laneSide { get => ((bitfield0 >> 0) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
        public bool ringSide { get => ((bitfield0 >> 1) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 1)) | ((value ? 1 : 0) << 1)); }
        public bool unknown2 { get => ((bitfield0 >> 2) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 2)) | ((value ? 1 : 0) << 2)); }
        public bool unknown3 { get => ((bitfield0 >> 3) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 3)) | ((value ? 1 : 0) << 3)); }
        public bool unknown4 { get => ((bitfield0 >> 4) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 4)) | ((value ? 1 : 0) << 4)); }
        public bool travelStarted { get => ((bitfield0 >> 5) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 5)) | ((value ? 1 : 0) << 5)); }
        public bool tunnelKept { get => ((bitfield0 >> 6) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 6)) | ((value ? 1 : 0) << 6)); }
        public bool traveling { get => ((bitfield0 >> 7) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 7)) | ((value ? 1 : 0) << 7)); }
        private byte bitfield1;
        public bool splashed { get => ((bitfield1 >> 0) & 0x1) != 0; set => bitfield1 = (byte)((bitfield1 & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
        public bool entered { get => ((bitfield1 >> 1) & 0x1) != 0; set => bitfield1 = (byte)((bitfield1 & ~(0x1 << 1)) | ((value ? 1 : 0) << 1)); }
        public bool exited { get => ((bitfield1 >> 2) & 0x1) != 0; set => bitfield1 = (byte)((bitfield1 & ~(0x1 << 2)) | ((value ? 1 : 0) << 2)); }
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
    private byte bitfield0;
    public bool hullHit { get => ((bitfield0 >> 0) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
    public bool shieldHit { get => ((bitfield0 >> 1) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 1)) | ((value ? 1 : 0) << 1)); }
    public bool tradeRequested { get => ((bitfield0 >> 2) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 2)) | ((value ? 1 : 0) << 2)); }
    public bool landing { get => ((bitfield0 >> 3) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 3)) | ((value ? 1 : 0) << 3)); }
}
