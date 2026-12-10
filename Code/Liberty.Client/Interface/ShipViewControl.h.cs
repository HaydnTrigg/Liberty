global using static Liberty.Client.ShipViewControl_h;

namespace Liberty.Client;

public partial class ShipViewHardpoint
{
    public ShipViewHardpoint(int ids, string name, int kind, int group, int order = 0)
    {
        this.ids = ids;
        this.name = name;
        this.order = order;
        this.kind = kind;
        this.group = group;
    }

    public int ids;
    public string name = "";
    public int order;
    public int kind;
    public int group;
}

public partial class ShipViewControl : WinControl
{
    public override void move_to(in Vector position)
    {
        move_to_Own(position);
    }

    public void begin_load(bool unknown)
    {
    }

    public ID_String shipID = new();
    public Object3D model = new();
    public Matrix3 orientation;
    public Vector ypr;
    public EngineCamera camera = new();
    public RGBA ambient = new();
    public EngineLight?[] lights = new EngineLight?[8];
    public int lightCount;
    public Vector viewSize;
    public Vector hardpointPos;
    public Vector viewOffset;
    public global::Liberty.Engine.Cameras.ViewPane rect;
    public float radius;
    public Vector center;
    public float fovy;
    public int instance;
    public RGBA wireColor = new();
    public RGBA rectColor = new();
    public RGBA unknown4C4 = new();
    public EquipDescList equipment = new();
    public ShipEquipmentModels? models;
    public Vector rotation;
    public Vector rotSpeed;
    public int unknown4F0;
    public int unknown4F4;
    public int unknown4F8;
    public int hpType;
    public Archetype.Gun? gun;
    public Archetype.ShieldGenerator? shield;
    public int selected;
    public float selectedSize;
    public float selectedRadius;
    public int unknown514;
    public bool unknown518_0;
    public bool unknown518_1;
    public bool showRect;
    public bool showWireframe;
    public bool unknown518_4;
    public bool unknown518_5;
    public bool unknown518_6;
    public bool unknown518_7;
    public int hardpointKind;
    public Vector dragYpr;
    public Vector lastMouse;
    public StdVector<Object3D?> icons = new();
    public int unknown548;
    public StdVector<HpAttachmentType> types = new();
    public bool unknown55C;
    public StdVector<ShipViewHardpoint> hardpoints = new();
}

public static partial class ShipViewControl_h
{
    public const int SHIPVIEW_SET_HARDPOINT_KIND = 0x4C;
    public const int HARDPOINT_KIND_WEAPON = 0;
    public const int HARDPOINT_KIND_EQUIPMENT = 1;
    public const int HARDPOINT_KIND_OTHER = 2;
}
