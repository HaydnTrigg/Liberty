
namespace Liberty.Client;
using static Liberty.Client.ObjectShip_cpp;

public partial class EngineEffect
{
    protected virtual void Destruct()
    {
        effect.stop();
    }

    public void Delete() => Destruct();

    public void set_sparam(float sparam)
    {
        if (effect.effect != null)
        {
            effect.effect.SetSParam(sparam);
        }
    }

    public void finish()
    {
        if (effect.effect != null)
        {
            effect.effect.RemoveNodes(global::Liberty.Rendering.Alchemy.FxNodeKinds.Emitter);
        }
        finishing = true;
        lifetime = 0.0f;
    }

    public AlchemyEffect effect = new();
    public int instance = -1;
    public Csys frame = new();
    public bool finishing = false;
    public float lifetime = 0.0f;
}

public partial class EngineSound
{
    protected virtual void Destruct()
    {
        stop();
    }

    public void Delete() => Destruct();

    public void play(in ID_String id)
    {
        SoundParams @params = new SoundParams();
        @params.position = DALib.Engine.GetPosition(instance);
        @params.loop = 1;
        @params.is_3d = 1;
        Sound_Play(SoundArch_Find(id), @params, ref sound, false);
    }

    public void stop()
    {
        if (sound != null)
        {
            sound.set_loop(false);
        }
    }

    public void set_volume(float volume)
    {
        if (sound != null)
        {
            sound.set_volume(volume);
        }
    }

    public void update()
    {
        if (instance != -1 && sound != null)
        {
            sound.set_position(DALib.Engine.GetPosition(instance));
        }
    }

    public int instance = -1;
    public Sound.Source? sound;
}

public partial class ShipDesc
{
    public ShipDesc()
    {
        ship = null;
        position = new Vector(0.0f, 0.0f, 0.0f);
        orientation = Matrix3.Identity;
        launch_script = null;
        casts_shadow = false;
        floor_height = 0.0f;
        equipment = null;
    }

    protected virtual void Destruct()
    {
        malloc_strfree(ref launch_script);
    }

    public void Delete() => Destruct();
}

public partial class EngineEffect
{
    public void start(uint engine, float time, int part, in Vector position, in Matrix3 orientation)
    {
        effect.stop();
        instance = part;
        finishing = false;
        lifetime = 0.0f;
        frame.orient = orientation;
        frame.pos = position;

        Archetype.Equipment? equipment = Archetype.GetEquipment(engine);
        if (equipment.get_class_type() == Archetype.AClassType.ENGINE)
        {
            ID_String flame = ((Archetype_Client.CliEQEngine)equipment.cliObj).flameEffect;
            if (!flame.IsEmpty())
            {
                EffectArch? arch = EffectArch_Find(flame.id);
                if (arch != null)
                {
                    if (effect.start(arch.vis_effect))
                    {
                        finishing = false;
                        lifetime = time;
                    }
                }
                else
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Cannot load engine flame effect ID=%u, name=%s\n", "Lancer/gf/ObjectShip.cpp", 235,
                        flame.id, flame.get_string());
                }
            }
        }
        update(0.0f);
    }

    public void update(float dt)
    {
        global::Liberty.Rendering.Alchemy.FxEffect? fx = effect.get_effect();
        if (fx == null)
        {
            return;
        }

        Transform transform = DALib.Engine.GetTransform(instance) * frame.get_transform();
        fx.SetTransform(global::Liberty.Rendering.Alchemy.FxTransformSelector.World, transform);
        fx.UpdateTransforms(dt);
        fx.Update(dt);
        if (!finishing)
        {
            if (lifetime >= 0.0f)
            {
                lifetime -= dt;
                if (lifetime <= 0.0f)
                {
                    finish();
                }
            }
        }
        else if (fx.LacksNodes(global::Liberty.Rendering.Alchemy.FxNodeKinds.Appearance))
        {
            effect.stop();
        }
    }
}

public partial class ShipObject
{
    public ShipObject(RoomObject? room, ShipDesc desc) : base(room)
    {
        ship = null;
        launch_script = null;
        casts_shadow = false;
        equipment_list = null;
        instance = -1;
        equipment.init();
        engines = null;
        engine_sounds = null;
        rumble_sounds = null;
        script_state = (int)ScriptState.SCRIPT_NONE;
        init(desc);
    }

    protected override void Destruct()
    {
        equipment_list?.Delete();
        malloc_strfree(ref launch_script);
        unload();
        if (instance != -1)
        {
            DALib.Engine.DestroyInstance(instance);
        }
        player = null;

        equipment.Delete();
        base.Destruct();
    }

    public void init(ShipDesc desc)
    {
        ship = desc.ship;
        position = desc.position;
        orientation = desc.orientation;
        malloc_strcpy(ref launch_script, desc.launch_script);
        casts_shadow = desc.casts_shadow;
        set_floor_height(desc.floor_height);
        equipment_list = new EquipDescList();
        equipment_list.CopyFrom(desc.equipment);
        script_state = (int)ScriptState.SCRIPT_NONE;
        load();
        set_render_type(0);
        set_light_group(3);
        set_sort_group(0);
        set_running_lights(false);
    }

    public void unload()
    {
        for (int i = 0; i < equipment.count; i++)
        {
            equipment.unmount(i);
        }
        if (engines != null)
        {
            for (int i = engines.Length - 1; i >= 0; i--)
            {
                engines[i].Delete();
            }
        }
        if (engine_sounds != null)
        {
            for (int i = engine_sounds.Length - 1; i >= 0; i--)
            {
                engine_sounds[i].Delete();
            }
        }
        if (rumble_sounds != null)
        {
            for (int i = rumble_sounds.Length - 1; i >= 0; i--)
            {
                rumble_sounds[i].Delete();
            }
        }
        engines = null;
        engine_sounds = null;
        rumble_sounds = null;
        equipment.release();
    }

    public void load()
    {
        player = this;
        unload();
        if (instance != -1)
        {
            DALib.Engine.DestroyInstance(instance);
            instance = -1;
        }

        Archetype_Client.CliRoot? root = (Archetype_Client.CliRoot?)ship.cliObj;
        int arch = -1;
        instance = LoadModelInstance(ship.archName, DALib.Data, null, 0, root.materialLibs, materials, ref arch);
        if (instance != -1)
        {
            ShipObject_ApplyDamage(instance);
            Csys csys = new Csys();
            csys.init(position, orientation);
            MountInstance(instance, csys);
            set_envmap(root.envmapMaterial.value.Length != 0);
            equipment.load(instance);
            if (RtcSlider.is_enabled("ship_loadouts"))
            {
                equipment.attach(equipment_list);
                equipment.attach_lights(equipment_list);
            }
            create_engines();
        }
        apply_lods(root, arch);
    }

    public override void update(double dt)
    {
        if (!IsShipDrawn())
        {
            return;
        }

        for (int i = 0; i < equipment.count; i++)
        {
            engine_sounds[i].update();
            rumble_sounds[i].update();
            engines[i].update((float)dt);
        }
        DALib.Anim.UpdateInstance(instance, (float)dt);
        DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, (float)dt);
        if (running_lights)
        {
            equipment.update_lights((float)dt);
        }
    }

    public override void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (IsShipDrawn() && GetConfigOption((int)CONFIG_LIKE_PETAL) == 0 && instance != -1 && camera != null)
        {
            if (casts_shadow)
            {
                room.draw_shadow(instance, get_floor_height(), false);
            }
            room.draw_object(this);
        }
    }

    public override void draw_lights(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (IsShipDrawn() && running_lights)
        {
            equipment.draw_lights(camera);
        }
    }

    public override void draw_effects(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (IsShipDrawn() && GetConfigOption((int)CONFIG_EFFECTS) != 0 && GetConfigOption((int)CONFIG_PARTICLES) != 0)
        {
            for (int i = 0; i < equipment.count; i++)
            {
                engines[i].effect.draw(camera);
            }
        }
    }

    public void create_engines()
    {
        int count = equipment.count;
        engines = Arrays.New<EngineEffect>(count);
        engine_sounds = Arrays.New<EngineSound>(count);
        rumble_sounds = Arrays.New<EngineSound>(count);
        for (int i = 0; i < count; i++)
        {
            engine_sounds[i].instance = equipment.hardpoints.get_instance(i);
            rumble_sounds[i].instance = equipment.hardpoints.get_instance(i);
        }
    }

    public void add_item(int result, uint arch, ushort id, in CacheString hardpoint, int count, float status)
    {
        if (hardpoint.value == EquipDesc.CARGO_BAY_HP_NAME.value)
        {
            return;
        }

        int index = equipment.hardpoints.find_name(hardpoint);
        if (index == -1)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: missing hardpoint (%s)", "Lancer/gf/ObjectShip.cpp", 440, hardpoint.value);
            return;
        }
        if (result == 0)
        {
            equipment.mount(index, Archetype.GetEquipment(arch));
        }
    }

    public void remove_item(int result, uint arch, ushort id, in CacheString hardpoint, int count)
    {
        if (hardpoint.value == EquipDesc.CARGO_BAY_HP_NAME.value)
        {
            return;
        }

        int index = equipment.hardpoints.find_name(hardpoint);
        if (index == -1)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: missing hardpoint (%s)", "Lancer/gf/ObjectShip.cpp", 459, hardpoint.value);
            return;
        }
        if (result == 0)
        {
            equipment.unmount(index);
        }
    }

    public void play_landing_script(string? script)
    {
        FadeToBlack_SetAlpha(1.0f);
        FadeToBlack_Fade(0.0f, (float)(1.0 / fadeTime));

        ScriptSequence? sequence = scriptSequences.create(room, false);
        sequence.add_script(script);
        sequence.set_binding_method(0);
        sequence.set_letterbox(true);
        sequence.set_place_entities(true);
        sequence.set_restore_camera(true);
        sequence.set_camera_priority(1);
        sequence.set_callback(ScriptDone, MsgArg.Of(this), 0);
        sequence.set_room_props(true);
        sequence.start();
        script_state = (int)ScriptState.SCRIPT_LANDING;
    }

    public void launch()
    {
        if (launch_script == null)
        {
            Support_EndInSpaceflight();
            return;
        }

        ScriptSequence? sequence = scriptSequences.create(room, false);
        sequence.add_script(launch_script);
        sequence.set_binding_method(0);
        sequence.set_letterbox(true);
        sequence.fade_out = true;
        sequence.set_place_entities(true);
        sequence.set_restore_camera(false);
        sequence.set_camera_priority(1);
        sequence.set_transition(true);
        sequence.set_callback(ScriptDone, MsgArg.Of(this), 0);
        sequence.start();

        script_state = (int)ScriptState.SCRIPT_LAUNCH;
        Support_LaunchShip();
    }

    public void start_engines()
    {
        EquipDesc? engine = FindEngine(Player_GetEquipment());
        if (engine == null)
        {
            return;
        }

        HardpointSummary? hardpoints = equipment.hardpoints;
        for (int i = 1; i <= ship.numExhaustNozzles; i++)
        {
            string name = Text.Fit(CFormat.Sprintf("HpEngine%02d", i), 31);
            int index = hardpoints.find_name(name);
            if (index != -1)
            {
                global::Liberty.Engine.Scene.HardpointInfo info = hardpoints.get_info(index);
                engines[index].start(engine.archID, -1.0f, hardpoints.get_instance(index), info.Point, info.Orientation);
            }
        }
    }

    public void stop_engines()
    {
        for (int i = 0; i < equipment.count; i++)
        {
            engines[i].finish();
        }
    }

    public void set_engine_sparam(float sparam)
    {
        for (int i = 0; i < equipment.count; i++)
        {
            engines[i].set_sparam(sparam);
        }
    }

    public void start_engine_sounds()
    {
        EquipDesc? item = FindEngine(Player_GetEquipment());
        if (item == null)
        {
            return;
        }

        Archetype_Client.CliEQEngine? engine =
            (Archetype_Client.CliEQEngine?)Archetype.GetEquipment(item.get_arch_id()).cliObj;
        for (int i = 1; i <= ship.numExhaustNozzles; i++)
        {
            string name = Text.Fit(CFormat.Sprintf("HpEngine%02d", i), 31);
            int index = equipment.hardpoints.find_name(name);
            if (index != -1)
            {
                engine_sounds[index].play(engine.characterLoopSound);
                rumble_sounds[index].play(engine.rumbleSound);
            }
        }
    }

    public void stop_engine_sounds()
    {
        for (int i = 0; i < equipment.count; i++)
        {
            engine_sounds[i].stop();
            rumble_sounds[i].stop();
        }
    }

    public void set_engine_sound_volume(float volume)
    {
        for (int i = 0; i < equipment.count; i++)
        {
            engine_sounds[i].set_volume(volume);
            rumble_sounds[i].set_volume(volume);
        }
    }

    public void reload()
    {
        load();
    }

    public void set_equipment(EquipDescList? list)
    {
        equipment_list?.Delete();
        equipment_list = new EquipDescList();
        equipment_list.CopyFrom(list);
    }

    public void set_ship(uint id)
    {
        ship = Archetype.GetShip(id);
    }

    public HardpointSummary? get_hardpoints()
    {
        return equipment.hardpoints;
    }
}

public static partial class Globals
{
    public static ShipObject? ShipObject_GetPlayer()
    {
        return player;
    }

    public static Csys ShipObject_GetHardpointCsys(HardpointSummary? hardpoints, string? name, int instance)
    {
        Csys csys = new Csys();
        int index = hardpoints.find_name(name);
        if (index == -1)
        {
            csys.set_identity();
            return csys;
        }

        int part = hardpoints.get_instance(index);
        global::Liberty.Engine.Scene.HardpointInfo info = hardpoints.get_info(index);
        Transform local = new Transform(info.Orientation, info.Point);
        Transform part_transform = DALib.Engine.GetTransform(part);
        Transform transform = DALib.Engine.GetTransform(instance);
        csys.set_transform(local.Inverse() * (part_transform.Inverse() * transform));
        return csys;
    }

    public static void ShipObject_ApplyDamage(int instance)
    {
        Archetype.Ship? ship = Archetype.GetShip(Player_GetShipArch());
        StdList<CollisionGroupDesc>? groups = Player_GetCollisionGroups();

        int count = 0;
        int[]? instances = null;
        CompoundInstanceList(instance, ref count, ref instances);
        foreach (CollisionGroupDesc desc in groups)
        {
            if (desc.health != 0.0f)
            {
                continue;
            }
            for (int i = 0; i < count; i++)
            {
                string? name = DALib.Engine.GetInstancePartName(instances[i]).Name;
                if (name == null)
                {
                    name = "";
                }
                Archetype.CollisionGroup? group = ship.get_group_by_id(desc.id);
                if (group != null && CRuntime.StrICmp(name, group.obj) == 0)
                {
                    DALib.Engine.DestroyInstance(instances[i]);
                    instances[i] = -1;
                }
            }
        }

        HardpointSummary hardpoints = new HardpointSummary();
        hardpoints.analyze_instance(instance);
        foreach (CollisionGroupDesc desc in groups)
        {
            if (desc.health != 0.0f)
            {
                continue;
            }
            Archetype.CollisionGroup? group = ship.get_group_by_id(desc.id);
            if (group == null)
            {
                continue;
            }
            foreach (Archetype.DamageObjInfo damage in group.parentDmgObjs)
            {
                string? hardpoint = damage.dmgHp;
                Archetype.Root? root = Archetype.GetSimple(damage.dmgObj.id);
                if (root == null || root.cliObj == null)
                {
                    continue;
                }
                Archetype_Client.CliRoot? cli = (Archetype_Client.CliRoot?)root.cliObj;
                int child = LoadModelInstance(root.archName, DALib.Data, null, 0, cli.materialLibs, null, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<int>());
                DALib.Hardpoint.Connect(hardpoints.find_name_instance(hardpoint), global::Liberty.Engine.Scene.PartName.Of(hardpoint), child, global::Liberty.Engine.Scene.PartName.Of("DpConnect"));
            }
        }
        hardpoints.destroy();
        hardpoints.Delete();
    }
}

internal static partial class ObjectShip_cpp
{
    internal static ShipObject? player;

    public enum ScriptState
    {
        SCRIPT_NONE = 0,
        SCRIPT_LAUNCH = 1,
        SCRIPT_LANDING = 2,
    }

    internal static void ScriptDone(MsgArg user1, MsgArg user2, bool aborted)
    {
        ShipObject? ship = user1.AsObject<ShipObject>();
        if (ship.script_state == (int)ScriptState.SCRIPT_LAUNCH)
        {
            Support_EndInSpaceflight();
        }
        else if (ship.script_state == (int)ScriptState.SCRIPT_LANDING)
        {
            ship.script_state = (int)ScriptState.SCRIPT_NONE;
        }
    }

    internal static bool IsShipDrawn()
    {
        return GetConfigOption((int)CONFIG_OBJECTS) != 0 && GetConfigOption((int)CONFIG_SHIPS) != 0;
    }

    internal static EquipDesc? FindEngine(EquipDescList? list)
    {
        foreach (EquipDesc item in list.equip)
        {
            Archetype.Equipment? equipment = Archetype.GetEquipment(item.get_arch_id());
            if (equipment != null && equipment.get_class_type() == Archetype.AClassType.ENGINE)
            {
                return item;
            }
        }
        return null;
    }
}
