global using static Liberty.Client.PropObject_h;

using System.Collections.Generic;
namespace Liberty.Client;

public partial class PropDesc
{
    public string archetype = "";
    public string name = "";
    public int category;
    public Csys csys = new();
    public string loadout = "";
}

public partial class PropObject : SupportObject
{
    public override int get_instance()
    {
        return instance;
    }

    public void set_room_set(bool value)
    {
        room_set = value;
    }

    public bool is_room_set()
    {
        return room_set;
    }

    public Liberty.Engine.Scene.Animation.ScriptSet? get_script_set()
    {
        return animations.scripts;
    }

    public int instance = -1;
    public int category;
    public string name = "";
    public bool connected = false;
    public bool room_set = false;
    public ModelAnimations animations = new();
    public HardpointSummary? hardpoints;
    public List<int> parts = [];
    public HardpointLights lights = new();
}

public static partial class PropObject_h
{
    public const int PROP_ROOM = 0;
    public const int PROP_SHIP = 1;
    public const int PROP_SOLAR = 2;
    public const int PROP_ASTEROID = 3;
    public const int PROP_EQUIPMENT = 4;
    public const int PROP_EQUIPMENT_CART = 5;
    public const int PROP_PROP = 6;
}
