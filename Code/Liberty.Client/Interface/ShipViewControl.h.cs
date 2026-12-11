global using static Liberty.Client.ShipViewControl_h;

using System.Collections.Generic;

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

    public ID_String shipID = new();
    public Object3D model = new();
    public Matrix3 orientation;
    public Vector ypr;
    public EngineCamera camera = new();
    public RGBA ambient = new();
    public EngineLight?[] lights = new EngineLight?[8];
    public Vector viewSize;
    public Vector hardpointPos;
    public Vector viewOffset;
    public global::Liberty.Engine.Cameras.ViewPane rect;
    public float radius;
    public Vector center;
    public int instance;
    public RGBA wireColor = new();
    public RGBA rectColor = new();
    public EquipDescList equipment = new();
    public ShipEquipmentModels? models;
    public Vector rotation;
    public Vector rotSpeed;
    public int selected;
    public Vector dragYpr;
    public Vector lastMouse;
    public List<Object3D?> icons = [];
    public List<HpAttachmentType> types = [];
    public List<ShipViewHardpoint> hardpoints = [];
}

public static partial class ShipViewControl_h
{
    public const int HARDPOINT_KIND_WEAPON = 0;
    public const int HARDPOINT_KIND_EQUIPMENT = 1;
    public const int HARDPOINT_KIND_OTHER = 2;
}
