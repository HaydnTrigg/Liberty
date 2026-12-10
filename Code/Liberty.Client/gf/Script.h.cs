
namespace Liberty.Client;

public partial class ScriptSoundInfo
{
    public Archetype_Client.ISound? arch;
    public Thorn_Sound? entity;
    public uint start;
    public uint end;
    public bool loop = false;
    public bool spatial = false;

    public ScriptSoundInfo Clone()
    {
        ScriptSoundInfo copy = new ScriptSoundInfo();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ScriptSoundInfo other)
    {
        arch = other.arch;
        entity = other.entity;
        start = other.start;
        end = other.end;
        loop = other.loop;
        spatial = other.spatial;
    }
}

public partial class ScriptSound : IClone<ScriptSound>
{
    public ScriptSoundInfo info = new();
    public int event_id;
    public Sound.Source? instance;
    public bool loaded;

    public ScriptSound Clone()
    {
        ScriptSound copy = new ScriptSound();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ScriptSound other)
    {
        info.CopyFrom(other.info);
        event_id = other.event_id;
        instance = other.instance;
        loaded = other.loaded;
    }
}

public partial class ThornScript
{
    public float get_player_floor_height()
    {
        return player_floor_height;
    }

    public Thorn_Component? find(global::Liberty.Engine.Thorn.ThornEntityType type, string? label)
    {
        for (int i = 0; i < component_count; i++)
        {
            Thorn_Component? component = components[i];
            if (component != null && component.matches(type, label))
            {
                return component;
            }
        }
        return null;
    }

    public Csys csys = new();
    public RoomObject? room;
    public ScriptSequence? sequence;
    public CharacterBindings? bindings;
    public global::Liberty.Engine.Thorn.ThornPlayer? engine;
    public uint duration;
    public bool finished;
    public bool stopped;
    public Thorn_Component?[]? components;
    public int component_count;
    public int binding_method;
    public bool looping;
    public bool keep_script;
    public bool place_entities;
    public int camera_priority;
    public bool room_props;
    public bool fade_out;
    public bool faded;
    public bool done;
    public bool sequence_volume;
    public bool player_bound;
    public Csys player_csys = new();
    public float player_floor_height;
    public global::Liberty.Rendering.Characters.DeformableObject? deformable;
    public SupportObject? player;
    public string? trigger;
    public string? name;
    public StdList<ScriptSound> sounds = new(() => new ScriptSound());
}

public static partial class Globals
{
    public const string BackgroundAmbient = "BackgroundAmbient";
    public const string BackgroundMusic = "BackgroundMusic";
    public const string PlayerShip = "PlayerShip";
    public const string PlayerShipSound = "PlayerShipSound";
    public const string PlayerShipEngines = "PlayerShipEngines";
    public const string PlayerShipHover = "PlayerShipHover";
    public const string VoiceProfileName = "VoiceProfile";
    public const string CharacterLine1 = "$BGCS_My_Faction_ML";
    public const string CharacterLine2 = "$BGCS_My_Faction_FM";
    public const string CharacterLine3 = "$BGCS_Faction_Rebuff_ML";
    public const string CharacterLine4 = "$BGCS_Faction_Rebuff_FM";
    public const string CharacterLine5 = "$BGCS_Base_Name";
    public const string CharacterLine6 = "$BGCS_Base_Run_By";
    public const string ShipSml01 = "$ship_sml_01";
    public const string ShipSml02 = "$ship_sml_02";
    public const string ShipSml03 = "$ship_sml_03";
    public const string ShipMdm01 = "$ship_mdm_01";
    public const string ShipMdm02 = "$ship_mdm_02";
    public const string ShipMdm03 = "$ship_mdm_03";
    public const string ShipLrg01 = "$ship_lrg_01";
    public const string ShipLrg02 = "$ship_lrg_02";
    public const string ShipLrg03 = "$ship_lrg_03";
    public const string TerrainTiny = "$terrain_tiny";
    public const string TerrainSml = "$terrain_sml";
    public const string TerrainMdm = "$terrain_mdm";
    public const string TerrainLrg = "$terrain_lrg";
    public const string TerrainDyna01 = "$terrain_dyna_01";
    public const string TerrainDyna02 = "$terrain_dyna_02";
}
