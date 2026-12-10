
namespace Liberty.Client;
using static Liberty.Client.Solar_cpp;

public partial class Solar
{
    public Solar() : base((uint)OBJDB_SOLAR)
    {
        star = null;
        ringActive = true;
        burnColor = new Vector(1.0f, 1.0f, 1.0f);
        jumpGateEffect = null;
    }

    protected override void Destruct()
    {
        jumpGateEffect?.Delete();

        if (CBase_state.cobj != null)
        {
            CEqObj.cast(CBase_state.cobj)!.disconnect(clientObjDB);
            CEqObj.cast(CBase_state.cobj)!.disconnect((INotify)this);
        }

        base.Destruct();
    }

    public override bool find_cobject(uint id)
    {
        CBase_state.cobj = CObject.Find(id, CObject.Class.CSOLAR_OBJECT);
        ((CBase)this).advise(true);
        GetCSolar(this)?.connect((INotify)this);
        return CBase_state.cobj != null;
    }

    public override void make_cobject(Archetype.Root? arch)
    {
        create_cobject(CObject.Class.CSOLAR_OBJECT, arch);
        GetCSolar(this)!.open(arch);
        GetCSolar(this)!.connect((INotify)this);
    }

    public override void on_created()
    {
        base.on_created();
        zone = StarSys_FindZone(get_position(), ref zoneImmersion, null);
    }

    public override void update(float dt)
    {
        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            GetCSolar(this)!.update(dt, CObject.UPDATE_DUMB);
        }
        base.update(dt);
        if (jumpGateEffect != null)
        {
            jumpGateEffect.update(dt);
        }
        if (star != null)
        {
            star.update(dt);
        }
    }

    public override void notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.DOCK_ANIMATION:
                if (GetCSolar(this)!.eqobjarch()!.dockingCamera)
                {
                    PlayDockSound(this, (bool)data!);
                }
                break;

            case INotify.Event.SYSTEM_GATE:
                switch ((int)data!)
                {
                    case (int)GateState.GATE_OPENING:
                        PlayDockSound(this, true);
                        if ((get_object_type() & GATE_TYPES) != 0 && jumpGateEffect == null)
                        {
                            jumpGateEffect = new JumpGateEffect(this);
                        }
                        break;

                    case (int)GateState.GATE_CLOSING:
                        PlayDockSound(this, false);
                        if ((get_object_type() & GATE_TYPES) != 0 && jumpGateEffect != null)
                        {
                            jumpGateEffect.close();
                        }
                        break;

                    case (int)GateState.GATE_CLOSED:
                        if ((get_object_type() & GATE_TYPES) != 0)
                        {
                            jumpGateEffect?.Delete();
                            jumpGateEffect = null;
                        }
                        break;
                }
                break;

            case INotify.Event.SET_SHIELD_INTERNAL:
                if (GetCSolar(this)!.is_lane_ring())
                {
                    ringActive = Tradelane_SetRingState(this, (byte)((bool)data! ? 1 : 0));
                }
                break;

            default:
                break;
        }

        base.notify(@event, data);
    }

    public override float get_radius(ref Vector center)
    {
        if (star != null)
        {
            center = star.get_center();
            return star.get_radius();
        }

        if (GetCSolar(this)!.is_planetary())
        {
            float radius = 0.0f;
            DALib.Engine.GetInstanceBoundingSphere(get_index(), global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
            center = get_transform().RotateTranslate(center);
            return radius;
        }

        return base.get_radius(ref center);
    }

    public override ObjectLod draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod lod, in Transform modifier, global::Liberty.Rendering.Materials.IMaterial? appearance)
    {
        ObjectLod result = new ObjectLod(0, -1);
        CSolar? solar = GetCSolar(this);

        if (star != null)
        {
            if (GetConfigOption((int)CONFIG_SUN) != 0)
            {
                star.draw(camera);
                return new ObjectLod(STAR_VISIBILITY, -1);
            }
        }
        else if ((solar!.type & PLANETARY_TYPES) != 0)
        {
            if (GetConfigOption((int)CONFIG_PLANETS) != 0)
            {
                result = base.draw(camera, lod, in modifier, appearance);
            }
        }
        else if ((solar.type & OBJ_BLACKHOLE) == 0)
        {
            if (!solar.is_waypoint())
            {
                result = base.draw(camera, lod, in modifier, appearance);
            }
            else if (Mouse_IsEnabled() && hudWaypoint != null)
            {
                bool shown = hudWaypoint.is_targeted();
                float alpha = hudWaypoint.get_fade();
                if (shown)
                {
                    RGBA color = waypointColor;
                    float scale = 1.0f;
                    GameObject? player = Space_GetPlayer();
                    if (player != null)
                    {
                        float distance = (get_position() - player.get_position()).Magnitude();
                        if (distance > WAYPOINT_SCALE_DISTANCE)
                        {
                            scale = distance * (1.0f / 2000.0f);
                            if (scale > MAX_WAYPOINT_SCALE)
                            {
                                scale = MAX_WAYPOINT_SCALE;
                            }
                        }
                    }

                    color.a = (byte)FloatToInt(color.a * alpha);
                    result = new ObjectLod((ushort)Wireframe_DrawSolid(camera, get_index(), true, color, false, scale,
                        false, 0), -1);
                    if (result.visibility >= OUTLINE_VISIBILITY && solar.is_waypoint())
                    {
                        color = WAYPOINT_OUTLINE;
                        color.a = (byte)FloatToInt(alpha * 255.0f);
                        Wireframe_Draw(camera, get_index(), true, color, false, scale, 0);
                    }
                }
            }
        }

        return result;
    }

    public void activate_object(bool activate, uint param)
    {
        CSolar? solar = CSolar.cast(CBase_state.cobj);
        if ((solar!.type & OBJ_TRADELANE_RING) != 0)
        {
            Tradelane_ActivateRing(this, param, (byte)(activate ? 1 : 0));
        }
        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            solar.activate(activate, param);
        }
    }

    public override void hit_by_object(CollisionInfo info, ushort sub_obj, GameObject? other, ushort other_sub_obj)
    {
        if ((GetCSolar(this)!.type & UNHIT_TYPES) == 0)
        {
            base.hit_by_object(info, sub_obj, other, other_sub_obj);
        }
    }

    public override void hit_by_munition(CollisionInfo info, ushort sub_obj, GameObject? munition)
    {
        if ((GetCSolar(this)!.type & UNHIT_TYPES) == 0)
        {
            base.hit_by_munition(info, sub_obj, munition);
        }
    }

    public override void explode(in Vector position)
    {
        base.explode(in position);
    }

    public void load(INI_Reader ini)
    {
        base.on_created();

        while (ini.read_value())
        {
            if (ini.is_value("ring"))
            {
                string ringZone = Text.Fit(ini.get_value_string(0) ?? "", 31);
                string file = Text.Fit(ini.get_value_string(1) ?? "", 259);
                PlanetRing_Create()!.load(file, ringZone);
            }
            else if (ini.is_value("burn_color"))
            {
                float z = (float)ini.value_num(2);
                float y = (float)ini.value_num(1);
                float x = (float)ini.value_num(0);
                Vector color = new Vector(x, y, z);
                burnColor = color * (1.0f / 255.0f);
            }
            else if (ini.is_value("dock_script"))
            {
                dockScript = ini.get_value_string() ?? "";
            }
            else if (ini.is_value("voice"))
            {
                GetCSolar(this)!.voiceID = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("jump_effect"))
            {
                jumpEffect.id = CreateID(ini.get_value_string());
            }
            else if (ini.is_value("star"))
            {
                star = StarEffects_Create(this);
                string file = "";
                GetFileSysPath(ref file, "solar\\stararch.ini", DALib.Data);
                star!.load(file, ini.get_value_string());
            }
        }

        zone = StarSys_FindZone(get_position(), ref zoneImmersion, null);
    }

    public JumpGateEffect? get_jump_gate_effect()
    {
        return jumpGateEffect;
    }
}

public static partial class Globals
{
    public static void Solar_SetLodScale(float scale)
    {
        float lod = scale + scale - 1.0f;
        if (lod > 1.0f)
        {
            lod = 1.0f;
        }
        else if (lod < 0.0f)
        {
            lod = 0.0f;
        }

        int level = FloatToInt(3.0f * lod + 7.0f);
        int pixelError = FloatToInt(3.5f - (lod + lod));

        for (GameObject? @object = ObjDB_First((int)OBJDB_SOLAR); @object != null; @object = @object.next)
        {
            if ((CSolar.cast(@object)!.type & PLANETARY_TYPES) == 0)
            {
                continue;
            }

            global::Liberty.Rendering.Meshes.SphereMeshInstance? mesh;
            if ((mesh = ClientDALib.Renderer!.QueryInstance(CSimple.cast(@object)!.get_index(), typeof(global::Liberty.Rendering.Meshes.SphereMeshInstance)) as global::Liberty.Rendering.Meshes.SphereMeshInstance) == null)
            {
                continue;
            }
            mesh.SetMaxTessellationLevel(level);
            mesh.SetPixelError((float)pixelError);
        }
    }

    public static bool Solar_Create(INI_Reader ini)
    {
        INI_Reader.State state = new();
        ini.get_state(state);

        Archetype.Solar? arch = null;
        CSolar.CreateParms parms = new();
        CSolar.ReadObj(ini, ref arch, parms);
        parms.objectDB = clientObjDB;
        if (arch == null)
        {
            return false;
        }

        arch.load();
        Solar solar = new Solar();
        solar.make_cobject(arch);
        CSolar.cast(solar)!.init(parms);
        arch.cliObj!.load(true);
        ShapeDB_LoadEquipment(parms.equipment, true);
        ShapeDB_HookUpInstanceMaterials(solar.get_index());

        ini.set_state(state);
        solar.load(ini);
        ObjDB_Add(solar, false);
        arch.Release();
        return true;
    }
}

internal static partial class Solar_cpp
{
    internal const float WAYPOINT_SCALE_DISTANCE = 2500.0f;
    internal const float MAX_WAYPOINT_SCALE = 99.0f;
    internal static readonly RGBA WAYPOINT_OUTLINE = new(255, 128, 255, 255);
    internal const int OUTLINE_VISIBILITY = 3;
    internal const ushort STAR_VISIBILITY = 4;
    internal const uint GATE_TYPES = 2112;
    internal const uint UNHIT_TYPES = 15;
    internal const uint PLANETARY_TYPES = 7;

    public enum GateState
    {
        GATE_OPENING = 0,
        GATE_OPEN = 1,
        GATE_CLOSING = 2,
        GATE_CLOSED = 3,
    }

    internal static CSolar? GetCSolar(Solar? solar)
    {
        return CSolar.cast(solar);
    }

    internal static void PlayDockSound(Solar? solar, bool open)
    {
        Archetype_Client.CliSolar? cli = (Archetype_Client.CliSolar?)GetCSolar(solar)!.solararch()!.cliObj;
        EffectArch arch = new EffectArch();
        arch.snd_effect = SoundArch_Find(open ? cli!.openSound : cli!.closeSound);
        Transform identity = Transform.Identity;
        basicEffectFactory.create(arch, solar, solar!.get_index(), identity, null);
        arch.Delete();
    }
}
