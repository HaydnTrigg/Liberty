global using static Liberty.Client.ScriptSequence_h;

namespace Liberty.Client;

public delegate void ScriptSequenceCallback(MsgArg user1, MsgArg user2, bool aborted);

public partial class SequenceScript
{
    public void stop()
    {
        if (script != null)
        {
            script.stop();
        }
    }

    public ThornScript? script;
    public global::Liberty.Engine.Thorn.ThornPlayer? engine;
    public string? name;
    public Csys csys = new();
    public int type;
}

public partial class SequenceObject
{
    public SupportObject? @object;
    public string name = "";
}

public partial class ScriptSequence
{
    public void add_script(string? name, int type = 0)
    {
        Csys csys = new Csys();
        csys.set_identity();
        add_script(name, type, csys, null);
    }

    public void set_binding_method(int value)
    {
        binding_method = value;
    }

    public void set_looping(bool value)
    {
        looping = value;
    }

    public void set_keep_script(bool value)
    {
        keep_script = value;
    }

    public void set_letterbox(bool value)
    {
        letterbox = value;
    }

    public void set_place_entities(bool value)
    {
        place_entities = value;
    }

    public void set_restore_camera(bool value)
    {
        restore_camera = value;
    }

    public void set_fade_ambience(bool value)
    {
        fade_ambience = value;
    }

    public void set_fade_music(bool value)
    {
        fade_music = value;
    }

    public void set_sequence_volume(bool value)
    {
        sequence_volume = value;
    }

    public void set_restore_player(bool value)
    {
        restore_player = value;
    }

    public void set_freeze_time(bool value)
    {
        freeze_time = value;
    }

    public void set_camera_priority(int value)
    {
        camera_priority = value;
    }

    public void set_room_props(bool value)
    {
        room_props = value;
    }

    public void set_transition(bool value)
    {
        transition = value;
    }

    public void set_callback(ScriptSequenceCallback? function, MsgArg user1, MsgArg user2)
    {
        callback = function;
        this.user1 = user1;
        this.user2 = user2;
    }

    public int binding_method;
    public bool looping;
    public bool keep_script;
    public bool letterbox;
    public bool fade_out;
    public bool place_entities;
    public bool restore_camera;
    public bool fade_ambience;
    public bool fade_music;
    public bool fixed_fade;
    public bool sequence_volume;
    public bool restore_player;
    public bool freeze_time;
    public int camera_priority;
    public bool room_props;
    public bool skippable;
    public bool transition;
    public ScriptSequenceCallback? callback;
    public MsgArg user1;
    public MsgArg user2;
    public uint rtc;
    public uint location;
    public bool ended;
    public bool started;
    public bool skipping;
    public bool referable;
    public bool player_bound;
    public Csys player_csys = new();
    public float player_floor_height;
    public global::Liberty.Rendering.Characters.DeformableObject? deformable;
    public SupportObject? player;
    public Csys camera_csys = new();
    public float camera_fov;
    public float camera_znear;
    public float camera_zfar;
    public bool plays_ambient;
    public bool plays_music;
    public RoomObject? room;
    public SequenceScript[]? scripts;
    public int capacity;
    public int count;
    public int current;
    public bool running;
    public int offer_type;
    public uint mission;
    public uint response_type;
    public FmtStr offer_text = new();
    public FmtStr offer_info = new();
    public bool offer_open;
    public bool offer_answered;
    public bool offer_accepted;
    public NN_OfferDialog? offer_dialog;
    public bool info_open;
    public bool info_closed;
    public NN_OfferDialog? info_dialog;
    public CharacterBindings bindings = new();
    public string? name;
    public StdList<SequenceObject> characters = new(() => new SequenceObject());
    public StdList<SequenceObject> objects = new(() => new SequenceObject());
}

public partial class ScriptSequenceController : Event.Handler
{
    public float get_volume()
    {
        return volume;
    }

    public void set_fade(float target, float rate)
    {
        target_volume = target;
        fade_rate = rate;
    }

    public StdList<ScriptSequence?> sequences = new();
    public float volume = 0.0f;
    public float last_volume = 0.0f;
    public float target_volume = 0.0f;
    public float fade_rate = 0.0f;
    public bool volume_changed = false;
}

public static partial class Globals
{
    public static ScriptSequenceController scriptSequences = new ScriptSequenceController();
}

public static partial class ScriptSequence_h
{
    public const int SCRIPT_NEXT = 0;
    public const int SCRIPT_OFFER = 1;
    public const int SCRIPT_ACCEPTED = 2;
    public const int SCRIPT_DECLINED = 3;
    public const int SCRIPT_INFO = 4;
    public const int SCRIPT_END = 5;
    public const int SCRIPT_GROUP = 6;
}
