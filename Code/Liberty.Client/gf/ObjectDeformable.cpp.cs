
using System.Collections.Generic;
using System;
namespace Liberty.Client;
using static Liberty.Client.ObjectDeformable_cpp;

public partial class DeformableModel
{
    public void load(bodypart?[] parts)
    {
        int dynamic_lods = 2;
        global::Liberty.Rendering.Characters.DeformPartFlags flags = 0;
        if (RtcSlider.is_enabled("low_character_lod"))
        {
            flags = global::Liberty.Rendering.Characters.DeformPartFlags.SkipFirstLod;
            dynamic_lods = 3;
        }

        global::Liberty.Rendering.Characters.DeformPartDesc[] part_descs = Arrays.New<global::Liberty.Rendering.Characters.DeformPartDesc>(CHARACTER_PARTS);
        foreach (global::Liberty.Rendering.Characters.DeformPartDesc desc in part_descs)
        {
            desc.NumMeshes = 0;
            desc.Meshes = [];
            desc.FileName = null;
            desc.Flags = 0;
            desc.NumDynamicLods = uint.MaxValue;
        }

        global::Liberty.Rendering.Characters.DeformPartMeshDesc[][] meshes = Arrays.Jagged<global::Liberty.Rendering.Characters.DeformPartMeshDesc>(CHARACTER_PARTS, CHARACTER_PART_LODS);
        for (int i = 0; i < CHARACTER_PARTS; i++)
        {
            for (int j = 0; j < CHARACTER_PART_LODS; j++)
            {
                meshes[i][j] = new global::Liberty.Rendering.Characters.DeformPartMeshDesc();
            }
        }
        string?[] files = new string?[CHARACTER_PARTS];
        int count = 0;
        for (int i = 0; i < CHARACTER_PARTS; i++)
        {
            if (parts[i] == null || parts[i].mesh.Length == 0)
            {
                continue;
            }

            files[count] = GetFullFilename(parts[i].get_mesh());
            foreach (global::Liberty.Rendering.Characters.DeformPartMeshDesc mesh in meshes[count])
            {
                mesh.MeshParent = null;
                mesh.MeshName = null;
            }
            global::Liberty.Rendering.Characters.DeformPartDesc desc = part_descs[count];
            desc.NumMeshes = CHARACTER_PART_LODS;
            desc.Meshes = meshes[count];
            desc.FileName = files[count];
            desc.Flags = flags;
            desc.NumDynamicLods = i == 0 ? uint.MaxValue : (uint)dynamic_lods;
            count++;
        }

        global::Liberty.Rendering.Characters.DeformDesc desc2 = new global::Liberty.Rendering.Characters.DeformDesc();
        desc2.Parts = part_descs;
        desc2.NumParts = count;
        RefreshLoadingProgress();

        MaterialLibEntry?[] libs = new MaterialLibEntry?[CHARACTER_PARTS];
        for (int i = 0; i < CHARACTER_PARTS; i++)
        {
            if (parts[i] != null && parts[i].mesh.Length != 0)
            {
                libs[i] = MaterialLib_Load(parts[i].get_mesh(), true, -1);
            }
        }
        RefreshLoadingProgress();

        deformable = RenderHost.Deformables.Create(desc2.Parts[..desc2.NumParts]);
        RefreshLoadingProgress();

        for (int i = 0; i < CHARACTER_PARTS; i++)
        {
            if (parts[i] != null && parts[i].mesh.Length != 0)
            {
                MaterialLib_Release(ref libs[i]);
            }
        }
        RefreshLoadingProgress();

        int index = 0;
        for (int i = 0; i < CHARACTER_PARTS; i++)
        {
            if (parts[i] == null || parts[i].mesh.Length == 0)
            {
                lods[i] = 0;
                tables[i] = null;
                continue;
            }

            DetailSwitchTable? table = parts[i].get_switch_table();
            lods[i] = desc2.Parts[index].NumMeshes;
            for (int j = 0; j < lods[i]; j++)
            {
                distances[i][j] = table.get_switch_distance(desc2.Parts[index].Meshes[j].LodFraction * 100.0f);
                tables[i] = table;
            }
            if (lods[i] > 0)
            {
                distances[i][lods[i] - 1] = table.get_switch_distance(0.0f);
            }
            index++;
        }
    }

    public void release()
    {
        if (deformable != null)
        {
            RenderHost.Deformables.Destroy(deformable);
        }
        deformable = null;
        for (int i = 0; i < CHARACTER_PARTS; i++)
        {
            lods[i] = 0;
            tables[i] = null;
        }
    }
}

public partial class CharacterDesc
{
    public CharacterDesc()
    {
        place = null;
        unplaced = false;
        index = -1;
        csys.set_identity();
    }
}

public partial class CharacterObject
{
    public CharacterObject(RoomObject? room, CharacterDesc desc) : base(room)
    {
        hotspot = null;
        type = VENDOR_NONE;
        place = null;
        for (int i = 0; i < mesh_index.Length; i++)
        {
            mesh_index[i] = -1;
        }
        for (int i = 0; i < CHARACTER_ACCESSORIES; i++)
        {
            accessories[i] = -1;
            accessory_hardpoints[i].clear();
        }
        accessory_count = 0;
        hover = false;
        name = null;
        hardpoints.clear();
        sequence = null;
        script_name = null;
        started = false;
        scripted_state = 0;
        motions = 0;
        aims = 0;
        dirty = false;
        has_last = false;
        init(desc);
    }

    protected override void Destruct()
    {
        if (scripted_state == 1)
        {
            GameLog.Error("Lancer/gf/ObjectDeformable.cpp(266) : *** ERROR: Character is being destroyed while still scripted, GAME IS ABOUT TO CRASH!!!\n");
        }
        if (sequence != null)
        {
            sequence = null;
            started = false;
            malloc_strfree(ref script_name);
        }
        for (int i = 0; i < accessory_count; i++)
        {
            if (accessories[i] != -1)
            {
                EngineHost.Engine.DestroyInstance(accessories[i]);
                accessories[i] = -1;
            }
            accessory_hardpoints[i].destroy();
        }
        accessory_count = 0;
        malloc_wstrfree(ref name);
        hardpoints.destroy();
        if (!low_detail)
        {
            model.release();
        }
        hotspot?.Delete();
        hotspot = null;

        for (int i = parts.Length - 1; i >= 0; i--)
        {
            parts[i].Delete();
        }
        hardpoints.Delete();
        for (int i = accessory_hardpoints.Length - 1; i >= 0; i--)
        {
            accessory_hardpoints[i].Delete();
        }
        base.Destruct();
    }

    public void stop_script()
    {
        if (sequence != null)
        {
            scriptSequences.destroy(sequence);
            sequence = null;
            started = false;
            malloc_strfree(ref script_name);
        }
    }

    public void set_script(string? script, bool place_entities)
    {
        if (script != null && script_name != null && string.Equals(script, script_name, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        stop_script();
        malloc_strcpy(ref script_name, script);
        sequence = create_sequence(script, place_entities);
        if (scripted_state == 0 && sequence != null)
        {
            sequence.start();
            started = true;
        }
    }

    public void init(CharacterDesc desc)
    {
        RefreshLoadingProgress();
        properties.CopyFrom(desc.properties);
        place = desc.place;
        place_index = desc.index;
        low_detail = properties.occupancy == 1;

        type = VENDOR_NONE;
        if (place != null)
        {
            SetpointProperties setpoint = new SetpointProperties();
            setpoint.extract_from_name(place.name);
            string role = setpoint.role;
            if (string.Equals(role, "bartender", StringComparison.OrdinalIgnoreCase))
            {
                type = VENDOR_BARTENDER;
            }
            else if (string.Equals(role, "trader", StringComparison.OrdinalIgnoreCase))
            {
                type = VENDOR_TRADER;
            }
            else if (string.Equals(role, "shipdealer", StringComparison.OrdinalIgnoreCase))
            {
                type = VENDOR_SHIP_DEALER;
            }
            else if (string.Equals(role, "equipment", StringComparison.OrdinalIgnoreCase))
            {
                type = VENDOR_EQUIPMENT_DEALER;
            }
        }

        CostumeDescriptions? costumes = GetCostumeDescriptions();
        bodypart?[] parts = new bodypart?[CHARACTER_PARTS];
        parts[0] = costumes.find_bodypart(0, properties.costume.body);
        parts[1] = costumes.find_bodypart(1, properties.costume.head);
        parts[2] = costumes.find_bodypart(2, properties.costume.leftHand);
        parts[3] = costumes.find_bodypart(3, properties.costume.rightHand);
        accessory?[] accessory_list = new accessory?[CHARACTER_ACCESSORIES];
        for (int i = 0; i < properties.costume.accessories; i++)
        {
            accessory_list[i] = costumes.find_accessory(properties.costume.accessory[i]);
        }

        if (!low_detail)
        {
            model.load(parts);
        }
        else
        {
            DeformableModel shared = SharedModel();
            if (shared.deformable == null)
            {
                shared.load(parts);
            }
            model.CopyFrom(shared);
        }

        int root = -1;
        root = get_deformable()?.Root ?? global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        if (root != -1)
        {
            get_deformable()?.SetPosition(desc.csys.pos);
            set_floor_height(desc.csys.pos.Y);
            get_deformable()?.SetOrientation(desc.csys.orient);
        }
        hardpoints.analyze_instance(root);
        RefreshLoadingProgress();

        for (int i = 0; i < properties.costume.accessories; i++)
        {
            accessory? item = accessory_list[i];
            if (item == null || item.mesh.Length == 0)
            {
                continue;
            }

            List<Archetype_Client.MaterialLibRef> libs = [];
            foreach (string material in item.get_materials())
            {
                libs.Add(new Archetype_Client.MaterialLibRef(new UniqueCacheString(material), -1));
            }
            accessories[i] = LoadModelInstance(item.get_mesh(), null, libs, materials);
            accessory_hardpoints[i].analyze_instance(accessories[i]);
            if (accessories[i] != -1)
            {
                string? character_hardpoint = item.get_character_hardpoint();
                string? accessory_hardpoint = item.get_accessory_hardpoint();
                int parent = hardpoints.find_name(character_hardpoint);
                int child = accessory_hardpoints[i].find_name(accessory_hardpoint);
                if (parent != -1 && child != -1)
                {
                    EngineHost.Hardpoint.Connect(hardpoints.get_instance(parent), global::Liberty.Engine.Scene.PartName.Of(character_hardpoint),
                        accessory_hardpoints[i].get_instance(child), global::Liberty.Engine.Scene.PartName.Of(accessory_hardpoint));
                }
            }
        }
        accessory_count = properties.costume.accessories;
        RefreshLoadingProgress();

        hotspot = new CharacterHotspot();
        hotspot.target = this;
        hotspot.set_owner(this);
        update_hotspot();

        name = null;
        if (properties.individualName != 0)
        {
            LoadResourceStringCopy(ref name, properties.individualName);
        }
        else if (properties.name.Length != 0)
        {
            malloc_wstrcpy(ref name, properties.name);
        }

        skip_update = true;
        set_script(properties.script, desc.unplaced);
        if (sequence != null)
        {
            sequence.advance(1.0f);
        }
        float start = GameRandom.NextSingle();
        if (sequence != null && start > 0.0f)
        {
            sequence.advance(start);
        }
        set_render_type(0);
        set_light_group(0);
        set_sort_group(0);
    }

    public override int get_instance()
    {
        int root = -1;
        root = get_deformable()?.Root ?? global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        return root;
    }

    public override void set_floor_height(float height)
    {
        get_deformable()?.SetFloorHeight(height);
        floor_height = height;
        dirty = true;
    }

    public override void update(double dt)
    {
        if (!ConfigOptionOn(CONFIG_OBJECTS) || !ConfigOptionOn(CONFIG_CHARACTERS))
        {
            return;
        }

        if (scripted_state == 2)
        {
            scripted_state = 0;
            resume_script();
            skip_update = true;
        }

        Vector position = EngineHost.Engine.GetPosition(get_instance());
        Matrix3 orientation = EngineHost.Engine.GetOrientation(get_instance());
        if (!has_last || !SameBits(position, last_position) || !SameBits(orientation, last_orientation))
        {
            dirty = true;
        }
        last_position = position;
        last_orientation = orientation;
        has_last = true;

        if (motions != 0 || aims != 0 || dirty)
        {
            EngineHost.Anim.UpdateInstance(get_instance(), (float)dt);
            EngineHost.Engine.UpdateInstance(get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, (float)dt);
        }

        if (Win3D_GetMouseOver() != null)
        {
            Mouse_SetCursor("arrow", false);
            hover = false;
        }

        if (hover && name != null)
        {
            using ToolTipInfo tip = new();
            tip.id = ToolTip_ObjectId(this);
            tip.text.CopyFrom(name);
            Rect rect = hotspot.get_rect();
            Vector pos = ScreenToWorld(interfaceCamera, (float)rect.x, (float)(rect.y - 30));
            pos.Normalize();
            tip.pos = pos;
            tip.offset = new Vector(0.0f, 0.0f, 0.0f);
            tip.hasPos = true;
            ToolTip_Request(tip);
        }
    }

    public void update_lods(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        float distance = 1.0f;
        int root = get_instance();
        if (root != -1)
        {
            distance = (EngineHost.Engine.GetPosition(root) - camera.Position).Magnitude();
        }
        float fov = camera.FovX;

        int count = 0;
        for (int i = 0; i < CHARACTER_PARTS; i++)
        {
            if (model.lods[i] <= 0)
            {
                continue;
            }

            float d = model.tables[i].adjust_distance(distance, fov);
            int lod = -1;
            for (int j = 0; j < model.lods[i]; j++)
            {
                if (model.distances[i][j] >= d)
                {
                    lod = j;
                    break;
                }
            }

            if (lod != -1 && RtcSlider.is_enabled("low_character_lod") && model.tables[i].get_switch_distance(100.0f) < d)
            {
                if (lod + 1 < model.lods[i])
                {
                    lod++;
                }
                else if (i == 0)
                {
                    lod = model.lods[0] - 1;
                }
                else
                {
                    lod = -1;
                }
            }
            mesh_index[count++] = lod;
        }
        for (; count < CHARACTER_PARTS; count++)
        {
            mesh_index[count] = -1;
        }
    }

    public override void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (!ConfigOptionOn(CONFIG_OBJECTS) || !ConfigOptionOn(CONFIG_CHARACTERS) || ConfigOptionOn(CONFIG_LIKE_PETAL))
        {
            return;
        }

        global::Liberty.Engine.Cameras.IRenderCamera? room_camera = room.get_camera();
        hotspot.update_rect(room_camera);
        float radius = 0;
        Vector center = default;
        get_deformable()?.GetBoundingSphere(out radius, out center);
        if (!IsVisible(room_camera, center, radius) || camera == null)
        {
            return;
        }

        int root = get_instance();
        if (root != -1)
        {
            update_lods(camera);
            float dt = (float)Timing_GetDelta();
            get_deformable()?.Deform(mesh_index, dt);
            room.draw_shadow(root, get_floor_height(), true);
            room.light_object(this);
            get_deformable()?.Render(camera, null, 0);
        }
    }

    public void resume_script()
    {
        if (sequence != null)
        {
            if (started)
            {
                sequence.restart();
            }
            else
            {
                sequence.start();
                started = true;
            }
        }
        else
        {
            set_script(properties.script, false);
        }
    }

    public ScriptSequence? create_sequence(string? script, bool place_entities)
    {
        if (script == null || script.Length == 0)
        {
            return null;
        }

        ScriptSequence? created = scriptSequences.create(room, false);
        if (created == null)
        {
            GameLog.Warning("Lancer/gf/ObjectDeformable.cpp(643) : *** WARNING: Cannot allocate thorn script\n");
            return null;
        }

        global::Liberty.Engine.Thorn.ThornPlayer? engine = ThornScriptLoad(script);
        Csys script_csys = ThornScriptGetCsys(engine, null);
        Csys frame = new Csys();
        frame.set_identity();
        string? place_name = null;
        if (place != null)
        {
            place_name = place.name;
            frame.CopyFrom(CharacterInfo_RelativeCsys(script_csys, place.csys));
        }
        created.add_script(script, 0, frame, engine);
        created.bindings.add(this, null);
        created.set_binding_method(1);
        created.set_keep_script(true);
        created.set_looping(true);
        created.set_letterbox(false);
        created.set_place_entities(place_entities);
        created.set_restore_camera(false);
        created.set_freeze_time(false);
        created.set_camera_priority(0);
        created.set_callback(null);
        if (place_name != null)
        {
            created.set_name(place_name);
        }
        return created;
    }

    public void begin_scripted(bool keep_script)
    {
        if (!keep_script)
        {
            stop_script();
            scripted_state = 1;
        }
        skip_update = true;
    }

    public void end_scripted(bool keep_script)
    {
        skip_update = false;
        if (keep_script)
        {
            sequence = null;
            started = false;
            malloc_strfree(ref script_name);
        }
        else
        {
            scripted_state = 2;
        }
    }

    public void play_script(string? script, bool place_entities)
    {
        set_script(script, place_entities);
    }

    public int find_part(string? name)
    {
        int slot = -1;
        for (int i = 0; i < 5; i++)
        {
            if (parts[i].used && parts[i].name != null && string.Equals(parts[i].name, name, StringComparison.OrdinalIgnoreCase) && parts[i].instance != -1)
            {
                return parts[i].instance;
            }
            if (slot < 0 && !parts[i].used)
            {
                slot = i;
            }
        }
        if (slot < 0)
        {
            slot = 0;
        }

        int instance = CompoundInstanceFindFirstName(get_instance(), name);
        if (instance != -1)
        {
            CharacterPart part = parts[slot];
            part.instance = instance;
            part.name = name;
            part.used = true;
        }
        return instance;
    }

    public void add_motion(int motion)
    {
        if (motion != -1)
        {
            motions++;
        }
    }

    public void remove_motion(int motion)
    {
        if (motion != -1)
        {
            motions--;
        }
    }

    public void add_aim(global::Liberty.Rendering.Characters.ScriptLink? aim)
    {
        if (aim != null)
        {
            aims++;
        }
    }

    public void remove_aim(global::Liberty.Rendering.Characters.ScriptLink? aim)
    {
        if (aim != null)
        {
            aims--;
        }
    }

    public string? get_line(string? line)
    {
        int gender = GetCostumeDescriptions().get_costume_gender(properties.costume);
        if (gender == 1)
        {
            lineBuffer = "gcs_ml_";
        }
        else if (gender == 2)
        {
            lineBuffer = "gcs_fm_";
        }
        else
        {
            lineBuffer = "";
            GameLog.Error("Lancer/gf/ObjectDeformable.cpp(786) : *** ERROR: Invalid gender for character, cannot find GCS voice profile message name\n");
        }

        if (string.Equals(line, CharacterLine5, StringComparison.OrdinalIgnoreCase))
        {
            lineBuffer += "W02aF_";
            lineBuffer += Universe.get_base(room.@base).get_nickname();
            int length = lineBuffer.Length;
            int suffix = "_base".Length;
            if (length > suffix && string.Equals(lineBuffer.Substring(length - suffix), "_base", StringComparison.OrdinalIgnoreCase))
            {
                lineBuffer = lineBuffer.Substring(0, length - suffix);
            }
            return lineBuffer;
        }

        if (string.Equals(line, CharacterLine6, StringComparison.OrdinalIgnoreCase))
        {
            string? run_by = Universe.get_base(room.@base).get_base_run_by();
            lineBuffer += run_by;
            if (run_by.Length == 0)
            {
                GameLog.Error(
                    $"Lancer/gf/ObjectDeformable.cpp(812) : *** ERROR: No BGCS_base_run_by specified for base {Universe.get_base(room.@base).get_nickname()}, cannot resolve voice profile message {line}\n");
            }
            return lineBuffer;
        }

        string? prefix = null;
        if (string.Equals(line, CharacterLine1, StringComparison.OrdinalIgnoreCase) || string.Equals(line, CharacterLine2, StringComparison.OrdinalIgnoreCase))
        {
            prefix = "D06aG_";
        }
        else if (string.Equals(line, CharacterLine3, StringComparison.OrdinalIgnoreCase) || string.Equals(line, CharacterLine4, StringComparison.OrdinalIgnoreCase))
        {
            prefix = "A03aG_";
        }
        if (prefix != null)
        {
            lineBuffer += prefix;
            uint faction = (uint)properties.affiliation;
            string nickname = "";
            Reputation.get_nickname(ref nickname, faction);
            lineBuffer += nickname;
            return lineBuffer;
        }

        GameLog.Error($"Lancer/gf/ObjectDeformable.cpp(837) : *** ERROR: Unknown GCS generic voice profile message {line}\n");
        return lineBuffer;
    }

    public void update_hotspot()
    {
        hotspot.enabled = properties.behavior != -1 || type != VENDOR_NONE;
    }

    public override void on_hotspot_enter()
    {
        if (Win3D_HasCapture())
        {
            return;
        }

        hover = true;
        string cursor = "talk_blowoff";
        if (type == VENDOR_TRADER)
        {
            cursor = "talk_commodity_dealer";
        }
        else if (type == VENDOR_SHIP_DEALER)
        {
            cursor = "talk_ship_dealer";
        }
        else if (type == VENDOR_EQUIPMENT_DEALER)
        {
            cursor = "talk_equip_dealer";
        }

        if (properties.behavior != -1)
        {
            ScriptBehavior? behavior = locationController.get_script_behaviors(room.room).find((uint)properties.behavior);
            if (behavior != null)
            {
                if (!behavior.skippable)
                {
                    cursor = "talk_story";
                }
                else if (behavior.offerType >= 0 && behavior.offerType < behaviorCursors.Length)
                {
                    cursor = behaviorCursors[behavior.offerType];
                }
            }
        }
        Mouse_SetCursor(cursor, false);
    }

    public override void on_hotspot_leave()
    {
        if (!Win3D_HasCapture())
        {
            Mouse_SetCursor("arrow", false);
            hover = false;
            ToolTip_Hide();
        }
    }

    public void open_vendor()
    {
        switch (type)
        {
            case VENDOR_TRADER:
                NavBar_SelectEntry(5);
                break;
            case VENDOR_SHIP_DEALER:
                NavBar_SelectEntry(7);
                break;
            case VENDOR_EQUIPMENT_DEALER:
                NavBar_SelectEntry(8);
                break;
        }
    }

    public override void on_hotspot_click()
    {
        if (Win3D_HasCapture())
        {
            return;
        }

        on_hotspot_leave();

        uint faction = (uint)properties.affiliation;
        if (faction != uint.MaxValue)
        {
            VisitFlags state = VisitFlags.NONE;
            Player_GetVisitedState(faction, ref state);
            if ((state & VisitFlags.SEEN) == 0)
            {
                state |= VisitFlags.SEEN | VisitFlags.FACTION;
                Player_SetVisitedState(faction, state, true);
            }
        }

        if (NavBar_OpenDealer(this, type) || scripted_state != 0)
        {
            return;
        }

        if (properties.behavior != -1)
        {
            CharacterInfo_StartBehavior(this, room, place, (uint)properties.behavior, aborted => OpenVendor(this, aborted));
            Globals.g_pServer.GFObjSelect(properties.get_key(), clientID);
        }
        else
        {
            open_vendor();
        }
    }
}

public static partial class Globals
{
    public static void ObjectDeformable_ReleaseSharedModel()
    {
        SharedModel().release();
    }
}

internal static partial class ObjectDeformable_cpp
{
    internal static DeformableModel? SharedModel_model;

    internal static DeformableModel SharedModel()
    {
        SharedModel_model ??= new DeformableModel();
        return SharedModel_model;
    }

    internal static string lineBuffer = "";

    internal static bool SameBits(float a, float b) =>
        global::System.BitConverter.SingleToUInt32Bits(a) == global::System.BitConverter.SingleToUInt32Bits(b);

    internal static bool SameBits(in Vector a, in Vector b) => SameBits(a.X, b.X) && SameBits(a.Y, b.Y) && SameBits(a.Z, b.Z);

    internal static bool SameBits(in Matrix3 a, in Matrix3 b) =>
        SameBits(a.M00, b.M00) && SameBits(a.M01, b.M01) && SameBits(a.M02, b.M02) &&
        SameBits(a.M10, b.M10) && SameBits(a.M11, b.M11) && SameBits(a.M12, b.M12) &&
        SameBits(a.M20, b.M20) && SameBits(a.M21, b.M21) && SameBits(a.M22, b.M22);

    internal static void OpenVendor(CharacterObject character, bool aborted)
    {
        character.open_vendor();
    }

    internal static string?[] behaviorCursors = new string?[] { "talk_blowoff", "talk_bribe", "talk_rumor", "talk_mission", "talk_info", "talk_story" };
}
