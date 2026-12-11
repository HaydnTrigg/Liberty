
namespace Liberty.Client;

[global::System.Flags]
public enum SoundClasses : uint
{
    None = 0,
    Space = 1,
    Gameflow = 2,
}

public static partial class Archetype_Client
{
    public abstract partial class ISound
    {
        public abstract int get_handle();

        public abstract string? get_file();

        public abstract int get_type();

        public abstract bool AddRef();

        public abstract int Release();

        public abstract int get_ref_count();

        public abstract int get_attenuation();

        public abstract float get_min_distance();

        public abstract float get_max_distance();

        public abstract bool is_streamed();

        public abstract bool is_2d_sound();

        public abstract float get_pitch();

        public virtual Archetype_Client.ISound? get_lod_sound()
        {
            return null;
        }

        public virtual bool is_pitch_bendable()
        {
            return false;
        }

        public virtual int get_priority()
        {
            return 0;
        }

        public ID_String nickname = new();
    }
}
