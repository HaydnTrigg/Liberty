
namespace Liberty.Client;
using static Liberty.Client.HUD_Waypoint_cpp;

public partial class HUD_Waypoint
{
    public HUD_Waypoint(INI_Reader ini)
    {
        hudWaypoint = this;
        HUDItem_state.name = "Waypoint";
        setup(null, 0);
        angle = 0.0f;
        name = "HUD_Waypoint";
        solarCount = -1;
        number = -1;
        type = "HUD_Waypoint";
        player = false;
        fade = 1.0f;
        reached = false;
        targeted = false;
    }

    protected override void Destruct()
    {
        hudWaypoint = null;
        solar.Delete();
        base.Destruct();
        HUDItem_state.Delete();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        set_offset(new Vector(0.0f, 0.0f, -1.0f));
        move_to(transform.Translation);
        return base.setup(parent, param);
    }

    public virtual void render(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt)
    {
        GameObject? ship = Space_GetPlayer();
        if (ship == null)
        {
            return;
        }

        fade = 1.0f;
        if (solar.get() != null && targeted)
        {
            IObjRW? target = null;
            ship.get_target(ref target);
            if (target != null && target.get_id() == solar.get()!.get_id())
            {
                bool exists = false;
                if (player)
                {
                    int count = Player_GetWaypointCount();
                    for (int i = 0; i < count; i++)
                    {
                        if (Player_GetWaypoint(i)!.number == number)
                        {
                            exists = true;
                            break;
                        }
                    }
                }
                else
                {
                    int count = Player_GetObjectiveCount();
                    Vector position = solar.get()!.get_position();
                    for (int i = 0; i < count; i++)
                    {
                        Vector location = default;
                        uint system = 0;
                        if (Player_GetObjective(i)!.get_location(ref location, ref system) && Player_GetSystem() == system &&
                            (location - position).MagnitudeSquared() < 16.0f)
                        {
                            exists = true;
                            break;
                        }
                    }
                }
                if (!exists)
                {
                    remove_object();
                    if (!player)
                    {
                        ContactList_ShowObjective(0);
                    }
                    return;
                }

                float distance = (ship.get_position() - target.get_position()).Magnitude();
                if (distance < 15.0f)
                {
                    fade = 0.0f;
                }
                else if (distance < 100.0f)
                {
                    fade = 0.01f * distance;
                }

                if (!reached && distance < 150.0f)
                {
                    reached = true;
                    Messaging_Say(ObjectiveReachedLine(), false);
                    if (player)
                    {
                        for (int i = index; i >= 0; i--)
                        {
                            Player_RemoveWaypoint(i);
                        }
                        remove_object();
                        PlayerWaypoint? next = Player_GetWaypoint(0);
                        if (next != null)
                        {
                            set_waypoint(next.pos, true, 0, next.number);
                        }
                    }
                }
            }
            else
            {
                targeted = false;
            }
        }
        else
        {
            int count = Player_GetWaypointCount();
            for (int i = 0; i < count; i++)
            {
                PlayerWaypoint? waypoint = Player_GetWaypoint(i);
                if (waypoint != null && (ship.get_position() - waypoint.pos).Magnitude() < 300.0f)
                {
                    Messaging_Say(ObjectiveReachedLine(), false);
                    for (int j = i; j >= 0; j--)
                    {
                        Player_RemoveWaypoint(j);
                    }
                    break;
                }
            }
        }

        if (solar.get() != null)
        {
            angle += dt * 250.0f;
            Matrix3 orientation = new Matrix3();
            orientation.SetOrientation(0.0f, 0.0f, angle);
            CSimple? simple = CSimple.cast(solar.get()!.CBase_state.cobj);
            if (simple != null)
            {
                simple.set_orientation(orientation);
            }
        }
    }

    public bool get_waypoint(ref bool player, ref int index)
    {
        if (solar.get() != null && targeted)
        {
            player = this.player;
            index = this.index;
            return true;
        }
        return false;
    }

    public void set_waypoint(in Vector position, bool player, int index, int number)
    {
        if (solar.get() != null && player == this.player && index == this.index && number == this.number &&
            IsNear(solar.get()!.get_position(), position))
        {
            targeted = true;
            HUD_TargetObject(solar.get()!.get_id(), SUBOBJ_ID_NONE);
            return;
        }

        remove_object();
        this.player = player;
        this.index = index;
        this.number = number;

        Archetype.Solar? arch = Archetype.GetSolar(Archetype.GetSolarID(new ID_String("waypoint")));
        arch!.load();
        arch.cliObj!.load(false);

        CSolar.CreateParms parms = new CSolar.CreateParms();
        string nickname;
        parms.objectDB = clientObjDB;
        nickname = Text.Fit(CFormat.Sprintf("waypoint_target%d", solarCount++), 127);
        parms.nickname = new ID_String(nickname);
        parms.id = parms.nickname.get_id();
        parms.vibe = (int)parms.nickname.get_id();
        Reputation.Vibe.Alloc(parms.vibe);
        Reputation.Vibe.SetAffiliation(parms.vibe, uint.MaxValue, false);
        FmtStr name = new FmtStr();
        FmtStr none = new FmtStr();
        name.begin_mad_lib(IDS_WAYPOINT);
        name.end_mad_lib();
        Reputation.Vibe.SetName(parms.vibe, name, none, null);
        Reputation.Vibe.SetInfocard(parms.vibe, 0);
        parms.position = position;

        Solar @object = new Solar();
        @object.make_cobject(arch);
        CSolar? csolar = CSolar.cast(@object.CBase_state.cobj);
        csolar!.init(parms);
        @object.on_created();
        ObjDB_Add(@object, false);
        arch.Release();
        csolar.enable_collisions_r(false);

        HUD_TargetObject(@object.get_id(), SUBOBJ_ID_NONE);
        solar.CopyFrom(@object);
        targeted = true;
        reached = false;
        GameObject? ship = Space_GetPlayer();
        if (ship != null && (ship.get_position() - solar.get()!.get_position()).Magnitude() <= 100.0f)
        {
            reached = true;
        }
    }

    public bool is_at(in Vector position)
    {
        return solar.get() != null && targeted && IsNear(solar.get()!.get_position(), position);
    }

    public override void update()
    {
        if (Mouse_IsEnabled() && GetConfigOption((int)CONFIG_INTERFACE) != 0 && GetConfigOption((int)CONFIG_HUD) != 0 &&
            Space_GetPlayer() != null)
        {
            set_hidden(false);
            base.update();
        }
        else
        {
            set_hidden(true);
        }
    }

    public override void update_disabled()
    {
        if (Mouse_IsEnabled() && Space_GetPlayer() != null)
        {
            set_hidden(false);
        }
        base.update_disabled();
    }

    public float get_fade()
    {
        return fade;
    }

    public GameObject? get_object()
    {
        return solar.get();
    }

    public bool is_targeted()
    {
        return targeted;
    }
}

public static partial class Globals
{
    public static void HUDWaypoint_OnWaypointsCleared()
    {
        if (hudWaypoint != null)
        {
            GameObject? ship = Space_GetPlayer();
            if (ship != null && hudWaypoint.solar.get() != null && hudWaypoint.targeted)
            {
                ship.set_target(null, SUBOBJ_ID_NONE, (int)clientID);
            }
        }
    }
}

internal static partial class HUD_Waypoint_cpp
{
    internal static HUDFACTORY<HUD_Waypoint> factory;

    internal static uint ObjectiveReachedLine_id;
    internal static bool ObjectiveReachedLine_id_guard;

    internal static uint ObjectiveReachedLine()
    {
        if (!ObjectiveReachedLine_id_guard)
        {
            ObjectiveReachedLine_id = CreateID("objective_reached");
            ObjectiveReachedLine_id_guard = true;
        }
        return ObjectiveReachedLine_id;
    }

    internal static bool IsNear(in Vector a, in Vector b)
    {
        Vector offset = a - b;
        return global::System.MathF.Abs(offset.X) < 2.0 && global::System.MathF.Abs(offset.Y) < 2.0 && global::System.MathF.Abs(offset.Z) < 2.0;
    }
}
