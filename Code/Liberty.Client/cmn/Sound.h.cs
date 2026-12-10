global using static Liberty.Client.Sound_h;

namespace Liberty.Client;

public static partial class Sound
{
    public partial class Source : global::Liberty.Client.ISoundSource
    {

        public virtual global::Liberty.Files.FileSystems.GenResult QueryInterface(string? name, ref object? instance)
        {
            return (global::Liberty.Files.FileSystems.GenResult)(-7);
        }

        public virtual bool Is3D()
        {
            return false;
        }

        public virtual bool GetPosition(out Vector position)
        {
            position = default;
            return false;
        }

        public virtual bool GetConeAngles(out uint inside, out uint outside)
        {
            inside = default;
            outside = default;
            return false;
        }

        public virtual bool GetConeOrientation(out Vector orientation)
        {
            orientation = default;
            return false;
        }

        public virtual bool GetConeOutsideAttenuation(out float attenuation)
        {
            attenuation = default;
            return false;
        }

        public virtual bool GetVelocity(out Vector velocity)
        {
            velocity = default;
            return false;
        }

        public virtual bool GetReverbMix(out float mix)
        {
            mix = default;
            return false;
        }

        public virtual bool GetSoundMode(out int mode)
        {
            mode = default;
            return false;
        }

        public virtual bool GetApplyMode(out int mode)
        {
            mode = default;
            return false;
        }

        public virtual bool preload(Archetype_Client.ISound? sound)
        {
            return false;
        }

        public virtual bool is_paused()
        {
            return paused != 0;
        }

        public virtual void set_loop(bool loop)
        {
            looping = (byte)(loop ? 1 : 0);
        }

        public virtual void set_position(in Vector position)
        {
        }

        public virtual void set_velocity(in Vector velocity)
        {
        }

        public virtual void attach(int instance, in Transform offset)
        {
        }

        public virtual int get_instance()
        {
            return global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        }

        public virtual bool is_faded_out()
        {
            return false;
        }

        public float get_priority()
        {
            return priority;
        }

        public int type;
        public uint paused;
        private byte bitfield0;
        public byte looping { get => (byte)((bitfield0 >> 0) & 0x1); set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 0)) | (((byte)value & 0x1) << 0)); }
        public byte inside { get => (byte)((bitfield0 >> 1) & 0x1); set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 1)) | (((byte)value & 0x1) << 1)); }
        public byte managed { get => (byte)((bitfield0 >> 2) & 0x1); set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 2)) | (((byte)value & 0x1) << 2)); }
        public byte started { get => (byte)((bitfield0 >> 3) & 0x1); set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 3)) | (((byte)value & 0x1) << 3)); }
        public byte timed { get => (byte)((bitfield0 >> 4) & 0x1); set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 4)) | (((byte)value & 0x1) << 4)); }
        public float pitch;
        public uint start_time;
        public Archetype_Client.ISound? arch;
        public float volume;
        public float pan;
        public uint refs;
        public float priority;
        public StdList<Sound.Source?>.Iterator? node;
    }

    public partial class Source3D : Sound.Source
    {
        public Source3D() : base(1)
        {
            position = new Vector(0.0f, 0.0f, 0.0f);
            cone_orientation = new Vector(0.0f, 0.0f, 1.0f);
            velocity = new Vector(0.0f, 0.0f, 0.0f);
            cone_inner = 0.0f;
            cone_outer = 360.0f;
            cone_outside_volume = 0.0f;
            instance = -1;
        }

        public override bool Is3D()
        {
            return true;
        }

        public override int get_instance()
        {
            return instance;
        }

        public bool has_cone()
        {
            return cone_inner > 0.0f || cone_outer < 360.0f;
        }

        public Vector position;
        public Vector cone_orientation;
        public Vector velocity;
        public float cone_inner;
        public float cone_outer;
        public float cone_outside_volume;
        public int instance;
    }

    public partial class StreamedSource : Sound.Source
    {
        public StreamedSource() : base(0)
        {
            stream = 0;
            target = 0.0f;
            fade_time = -1.0f;
            stop_when_faded = false;
        }

        public override void set_offset(int offset)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/cmn/Sound.h", 303, "Tried to restart streaming sound");
        }

        public void fade(float level, float time)
        {
            target = level;
            fade_time = time;
        }

        public int stream;
        public float target;
        public float fade_time;
        public bool stop_when_faded;
    }
}

public partial class SoundParams
{
    public SoundParams()
    {
        offset = 0;
        loop = 0;
        is_3d = 0;
        streamed = 0;
        inside = 0;
        position = new Vector(0.0f, 0.0f, 0.0f);
        volume = 0.0f;
    }

    public int offset;
    private byte bitfield0;
    public byte loop { get => (byte)((bitfield0 >> 0) & 0x1); set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 0)) | (((byte)value & 0x1) << 0)); }
    public byte is_3d { get => (byte)((bitfield0 >> 1) & 0x1); set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 1)) | (((byte)value & 0x1) << 1)); }
    public byte streamed { get => (byte)((bitfield0 >> 2) & 0x1); set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 2)) | (((byte)value & 0x1) << 2)); }
    public byte inside { get => (byte)((bitfield0 >> 3) & 0x1); set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 3)) | (((byte)value & 0x1) << 3)); }
    public Vector position;
    public float volume;
}

public static partial class Globals
{
    public static float duckingCommDownBy = -6.0f;
    public static float duckingCommDownTime = 0.25f;
    public static float duckingCommUpTime = 0.25f;
    public static float spaceflightDialoguePanRange = 90.0f;
    public static float spaceflightDialoguePanFactor = 20.0f;
}

public static partial class Sound_h
{
    public const int SOUND_SFX = 0;
    public const int SOUND_INTERFACE = 1;
    public const int SOUND_VOICE = 2;
    public const int SOUND_MUSIC = 3;
    public const int SOUND_AMBIENCE = 4;
    public const int SOUND_DUCKED_VOICE = 5;
}
