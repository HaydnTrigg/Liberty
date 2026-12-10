
namespace Liberty.Client;

public static partial class PerfOptions
{
    public enum EnumOptionType
    {
        USE_ENVIRONMENT_MAPS = 0,
        HIGH_DETAIL_TEXTURES = 1,
        SOUND_MAX_DIST_SCALE = 2,
        SOUND_LEVEL_OF_DETAIL = 3,
        USE_3D_SOUNDS = 4,
        USE_DYNAMIC_COMM_HEAD = 5,
        DIFFICULTY_SCALE = 6,
        NUM_ENUM_OPTIONS = 7,
    }

    public delegate void Callback(float value);

    public partial class CallbackClass
    {
        public CallbackClass(string? name, PerfOptions.Callback? callback = null)
        {
            this.name = name;
            ids_name = 0;
            ids_info = 0;
            value = 0.0f;
            applied = -1.0f;
            this.callback = callback;
        }

        public virtual void set(float v)
        {
        }

        public virtual void apply(float v)
        {
            if (callback != null)
            {
                callback(v);
            }
        }

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public void set_value(float v)
        {
            value = v;
            set(v);
        }

        public void update()
        {
            if (applied != value)
            {
                applied = value;
                apply(applied);
            }
        }

        public string? name;
        public int ids_name;
        public int ids_info;
        public float value;
        public float applied;
        public PerfOptions.Callback? callback;
    }

    public partial struct Registrar
    {
        public Registrar(PerfOptions.CallbackClass? callback, int ids_name = 0, int ids_info = 0)
        {
            AddCallback(callback, ids_name, ids_info);
        }
    }
    public const int IDS_RUN_IN_BACKGROUND = 1695;
    public const int IDS_RUN_IN_BACKGROUND_INFO = 1696;
}
