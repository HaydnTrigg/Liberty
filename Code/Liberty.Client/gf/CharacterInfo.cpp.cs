
using System.Collections.Generic;
using System;
namespace Liberty.Client;
using static Liberty.Client.CharacterInfo_cpp;

public partial class CharacterInfoManager
{
    public CharacterInfoManager()
    {
        clear_set();
    }

    public void clear_set()
    {
        handle = null;
    }

    public void shutdown()
    {
        paths.Clear();
        scripts.Clear();
        requests.Clear();
        handle = null;
    }

    public CharacterScript? find(uint id)
    {
        return scripts.GetValueOrDefault(id);
    }

    public Liberty.Engine.Scene.Animation.ScriptSet? load_scripts(uint id)
    {
        CharacterScript? script = find(id);
        if (script == null)
        {
            return null;
        }

        if (script.refs == 0)
        {
            global::Liberty.Files.FileSystems.FileSystem? fs = null;
            string path = script.path;
            DAEngine_create_filesystem(path, ref fs, null);
            if (fs != null)
            {
                string name = script.name;
                EngineHost.Anim.LoadScripts(handle, fs, new[] { name });
                DAEngine_release_filesystem(ref fs);
            }
            else
            {
                GameLog.Warning($"Lancer/gf/CharacterInfo.cpp(137) : *** WARNING: Failed to open {path}\n");
            }
        }
        script.refs++;
        return handle;
    }

    public void release_scripts(uint id)
    {
        CharacterScript? script = find(id);
        if (script != null && --script.refs == 0)
        {
            string name = script.name;
            EngineHost.Anim.RemoveScripts(handle, new[] { name });
        }
    }

    public Liberty.Engine.Scene.Animation.ScriptSet? load_scripts(string? name)
    {
        return load_scripts(CreateID(name));
    }

    public void release_scripts(string? name)
    {
        release_scripts(CreateID(name));
    }

    public void add_script(string? name, string path)
    {
        CharacterScript script = new();
        script.name = name!;
        script.id = CreateID(name);
        script.refs = 0;
        script.path = path;
        scripts.TryAdd(script.id, script);
    }

    public string? find_path(string? path)
    {
        foreach (string entry in paths)
        {
            if (string.CompareOrdinal(path, entry) == 0)
            {
                return entry;
            }
        }
        return null;
    }

    public void init(CostumeDescriptions? costumes)
    {
        handle = EngineHost.Anim.CreateEmptyScriptSetArchetype();
        foreach (var directory in costumes!.animations)
        {
            string dir = directory;
            if (find_path(dir) != null)
            {
                continue;
            }

            paths.Add(dir);
            global::Liberty.Files.FileSystems.FileSystem? fs = null;
            DAEngine_create_filesystem(dir, ref fs, null);
            if (fs != null)
            {
                ScriptEnumContext context = new() { manager = this, path = dir };
                EngineHost.Anim.EnumerateScriptsInFile(name => AddScriptCallback(name, context), fs);
                DAEngine_release_filesystem(ref fs);
            }
            else
            {
                GameLog.Warning($"Lancer/gf/CharacterInfo.cpp(208) : *** WARNING: Failed to open {dir}\n");
            }
        }
    }

    public void request_scripts(string? name)
    {
        CharacterScript? script = find(CreateID(name));
        if (script != null)
        {
            requests.Add(script);
        }
    }

    public void load_requested_scripts()
    {
        string?[] names = new string?[256];

        while (requests.Count != 0)
        {
            string? path = null;
            int count = 0;
            for (int i = 0; i < requests.Count;)
            {
                CharacterScript script = requests[i];
                if (path == null)
                {
                    path = script.path;
                }
                if (!ReferenceEquals(path, script.path))
                {
                    i++;
                    continue;
                }
                if (count >= 256)
                {
                    break;
                }
                if (script.refs == 0)
                {
                    names[count++] = script.name;
                }
                script.refs++;
                requests.RemoveAt(i);
            }

            if (count > 0)
            {
                global::Liberty.Files.FileSystems.FileSystem? fs = null;
                string dir = path!;
                DAEngine_create_filesystem(dir, ref fs, null);
                if (fs != null)
                {
                    EngineHost.Anim.LoadScripts(handle, fs, new global::System.ArraySegment<string?>(names, 0, count));
                    DAEngine_release_filesystem(ref fs);
                }
                else
                {
                    GameLog.Warning($"Lancer/gf/CharacterInfo.cpp(268) : *** WARNING: Failed to open {dir}\n");
                }
            }
        }
    }
}

public partial class CharacterPlacements
{
    public void init(OwnerVector<CharPlaceInfo> places)
    {
        for (int i = 0; i < places.count(); i++)
        {
            CharPlaceInfo? place = places[i];
            if (place!.posture != POSTURE_NONE)
            {
                placements.Add(new CharacterPlacement { place = place, character = null });
            }
        }
    }

    public CharacterObject? create(CharacterProperties properties, RoomObject? room)
    {
        int type = properties.occupancy;
        if (properties.client != 0 && properties.client != clientID)
        {
            type = CHARACTER_OTHER_PLAYER;
        }

        int index = -1;
        bool origin = false;
        if (properties.placement.Length != 0)
        {
            for (int i = 0; i < count(); i++)
            {
                if (placements[i].character == null && placements[i].place!.is_named(properties.placement))
                {
                    index = i;
                    break;
                }
            }
        }
        else if (type == CHARACTER_PLAYER || type == CHARACTER_OTHER_PLAYER)
        {
            for (int i = 0; i < count(); i++)
            {
                CharPlaceInfo? place = placements[i].place;
                if (placements[i].character == null && (uint)type == place!.occupancy && properties.posture == place.posture)
                {
                    index = i;
                    break;
                }
            }
        }
        else
        {
            origin = true;
        }

        if (index != -1)
        {
            CharacterObject? character = CharacterInfo_Create(properties, placements[index].place, index, room, false, placements[index].place!.csys);
            placements[index].character = character;
            return character;
        }
        if (origin)
        {
            Csys csys = new();
            csys.set_identity();
            return CharacterInfo_Create(properties, null, -1, room, true, csys);
        }
        return null;
    }

    public void release(int index)
    {
        placements[index].character = null;
    }
}

public static partial class Globals
{
    public static CharacterInfoManager? CharacterInfo_GetManager()
    {
        return Manager();
    }

    public static void CharacterInfo_LoadScriptPaths()
    {
        Manager().init(GetCostumeDescriptions());
    }

    public static void CharacterInfo_Shutdown()
    {
        Manager().shutdown();
    }

    public static void CharacterInfo_LoadDefaultScripts()
    {
        foreach (var name in GetCostumeDescriptions()!.preloads)
        {
            Manager().load_scripts(name);
        }
    }

    public static void CharacterInfo_ResetScripts()
    {
        CharacterInfoManager manager = Manager();
        foreach (CharacterScript script in manager.scripts.Values)
        {
            script.refs = 0;
        }
        if (EngineHost.Anim != null)
        {
            manager.handle = EngineHost.Anim.CreateEmptyScriptSetArchetype();
        }
    }

    public static bool CharacterInfo_HasCostume(in Costume costume)
    {
        return costume.head != 0 || costume.body != 0 || costume.leftHand != 0 || costume.rightHand != 0 || costume.accessories > 0;
    }

    public static CharacterObject? CharacterInfo_Create(CharacterProperties properties, CharPlaceInfo? place, int index, RoomObject? room, bool unplaced, Csys csys)
    {
        CharacterDesc desc = new();
        desc.properties.CopyFrom(properties);
        desc.place = place;
        desc.index = index;
        desc.unplaced = unplaced;
        desc.csys.init(csys.pos, csys.orient);
        return new CharacterObject(room, desc);
    }

    public static Csys CharacterInfo_RelativeCsys(Csys from, Csys to)
    {
        return Multiply(to, from.get_inverse());
    }

    public static void CharacterInfo_PlacePlayer(string? name)
    {
        RoomObject? room = locationController.get_current_room();
        OwnerVector<SetpointInfo> setpoints = locationController.get_room_data(locationController.room)!.setpoints;
        for (int i = 0; i < setpoints.count(); i++)
        {
            SetpointInfo? setpoint = setpoints[i];
            if (!string.Equals(setpoint!.name, name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            CharacterObject? player = room!.find_player_character();
            if (player != null)
            {
                var deformable = player.model.deformable;
                deformable?.SetPosition(setpoint.csys.pos);
                deformable?.SetOrientation(setpoint.csys.orient);
                player.set_floor_height(setpoint.csys.pos.Y);
            }
            break;
        }
    }

    public static void CharacterInfo_StartBehavior(CharacterObject? character, RoomObject? room, CharPlaceInfo? place, uint behavior_id, ScriptSequenceCallback? callback)
    {
        uint room_id = 0;
        if (room != null)
        {
            room_id = room.room;
        }
        string? name = null;
        if (place != null)
        {
            name = place.name;
        }

        MirrorDatabase<ScriptBehavior>? behaviors = locationController.get_script_behaviors(room_id);
        ScriptBehavior? behavior = behaviors != null ? behaviors.find(behavior_id) : null;
        if (behavior == null)
        {
            return;
        }
        ScriptSequence? sequence = scriptSequences.create(room, false);
        if (sequence == null)
        {
            return;
        }

        Csys csys = new();
        csys.set_identity();
        for (int i = 0; i < behavior.numStrings; i++)
        {
            if (behavior.strings[i].Length != 0)
            {
                sequence.add_script(behavior.strings[i], behavior.stringTypes[i], csys, null);
            }
        }
        sequence.set_offer(behavior.offerType, behavior.user, (uint)behavior.responseType, behavior.text1, behavior.text2);

        int binding;
        if (behavior.bindCharacter)
        {
            binding = BIND_CHARACTER;
            sequence.bindings.add(character, null);
        }
        else
        {
            binding = BIND_ACTORS;
            for (int i = 0; i < behavior.numCharacters; i++)
            {
                sequence.bindings.add(room!.find_character(behavior.characters[i]), behavior.fixtures[i]);
            }
        }

        sequence.set_binding_method(binding);
        sequence.set_letterbox(true);
        sequence.set_place_entities(behavior.placeEntities);
        sequence.set_name(name);
        sequence.set_camera_priority(0);
        sequence.set_fade_ambience(true);
        sequence.set_fade_music(true);
        sequence.set_callback(callback);
        sequence.location = behavior.relocateLocation;
        sequence.skippable = behavior.skippable;
        sequence.rtc = behavior.rtc;

        int vendor = character != null ? character.type : -1;
        sequence.set_transition(vendor == VENDOR_TRADER || vendor == VENDOR_SHIP_DEALER || vendor == VENDOR_EQUIPMENT_DEALER);
        sequence.start();
    }
}

internal static partial class CharacterInfo_cpp
{
    internal static CharacterInfoManager? Manager_manager;

    internal static CharacterInfoManager Manager()
    {
        Manager_manager ??= new CharacterInfoManager();
        return Manager_manager;
    }

    public partial class ScriptEnumContext
    {
        public CharacterInfoManager? manager;
        public string path;
    }

    internal static void AddScriptCallback(string? name, object? userData)
    {
        ScriptEnumContext context = (ScriptEnumContext)userData!;
        context.manager!.add_script(name, context.path);
    }

    internal const int POSTURE_NONE = 3;
    internal const int CHARACTER_PLAYER = 1;
    internal const int CHARACTER_OTHER_PLAYER = 2;
    internal const int BIND_CHARACTER = 1;
    internal const int BIND_ACTORS = 2;
}
