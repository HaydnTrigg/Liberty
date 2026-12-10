
namespace Liberty.Client;
using static Liberty.Client.SoundArch_cpp;

public static partial class Archetype_Client
{
    public partial class SoundImpl : Archetype_Client.ISound, IClone<SoundImpl>
    {
        public override string? get_file()
        {
            return file.value;
        }

        public override int get_type()
        {
            return (int)type;
        }

        public override int get_attenuation()
        {
            return attenuation;
        }

        public override float get_min_distance()
        {
            return min_distance;
        }

        public override float get_max_distance()
        {
            return max_distance;
        }

        public override bool is_streamed()
        {
            return streamer;
        }

        public override bool is_2d_sound()
        {
            return is_2d;
        }

        public override bool is_pitch_bendable()
        {
            return pitch_bendable;
        }

        public UniqueCacheString file = new();
        public int handle = -1;
        public float min_distance = 50.0f;
        public float max_distance = 300.0f;
        public int attenuation = 0;
        public int crv_pitch = 0;
        public uint type = 0;
        public uint classes = 0;
        public bool pitch_bendable = false;
        public bool random_pitch = false;
        public bool streamer = false;
        public bool is_2d = false;
        public bool lod_set = false;
        public ID_String[] lods = new ID_String[2];
        public Archetype_Client.ISound? lod;
        public short lod_refs = 0;
        public short refs = 0;

        public SoundImpl Clone()
        {
            SoundImpl copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(SoundImpl other)
        {
            nickname = other.nickname;
            file = other.file;
            handle = other.handle;
            min_distance = other.min_distance;
            max_distance = other.max_distance;
            attenuation = other.attenuation;
            crv_pitch = other.crv_pitch;
            type = other.type;
            classes = other.classes;
            pitch_bendable = other.pitch_bendable;
            random_pitch = other.random_pitch;
            streamer = other.streamer;
            is_2d = other.is_2d;
            lod_set = other.lod_set;
            lods[0] = other.lods[0];
            lods[1] = other.lods[1];
            lod = other.lod;
            lod_refs = other.lod_refs;
            refs = other.refs;
        }
    }
}

public static partial class Archetype_Client
{
    public partial class SoundImpl
    {
        public override bool AddRef()
        {
            if (get_lod_sound() == this)
            {
                if (handle == -1 && ClientDALib.Sound != null)
                {
                    handle = SoundArch_CreateArchetype(this, null);
                }

                refs++;
                return handle != -1;
            }

            if (lod != null)
            {
                return lod.AddRef();
            }

            lod_refs++;
            return true;
        }

        public override int Release()
        {
            if (get_lod_sound() == this)
            {
                if (refs != 0)
                {
                    refs--;
                }

                if (refs <= 0 && handle != -1)
                {
                    ClientDALib.Sound!.DestroyArchetype(handle);
                    handle = -1;
                }

                return refs;
            }

            if (lod != null)
            {
                return lod.Release();
            }

            if (lod_refs != 0)
            {
                lod_refs--;
            }

            return lod_refs;
        }

        public override int get_ref_count()
        {
            if (get_lod_sound() == this)
            {
                return refs;
            }

            if (lod != null)
            {
                return lod.get_ref_count();
            }

            return lod_refs;
        }

        public override int get_handle()
        {
            if (get_lod_sound() == this)
            {
                return handle;
            }

            if (lod != null)
            {
                return lod.get_handle();
            }

            return -1;
        }

        public override float get_pitch()
        {
            if (get_lod_sound() == this)
            {
                float pitch = 0.0f;
                if (random_pitch && crv_pitch > 0)
                {
                    pitch = (float)(CRuntime.rand() % (crv_pitch * 2 + 1) - crv_pitch);
                }

                return pitch;
            }

            if (lod != null)
            {
                return lod.get_pitch();
            }

            return 0.0f;
        }

        public override Archetype_Client.ISound? get_lod_sound()
        {
            if (!lod_set)
            {
                set_lod(lodLevel);
            }

            return lod;
        }

        public void set_lod(int level)
        {
            lod_set = true;
            if (lod == null)
            {
                lod = this;
            }

            Archetype_Client.ISound? sound;
            if (level > 0 && !lods[level - 1].IsEmpty() && lods[level - 1].id != nickname.id)
            {
                if (lods[level - 1].id == noneID)
                {
                    sound = null;
                }
                else
                {
                    sound = SoundArch_Find(lods[level - 1]);
                    if (sound == null)
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: [Sound] %s. Specified 'lod%d = %s' not found.  Sound won't play.", "Lancer/cmn/SoundArch.cpp", 331, nickname.get_string(), level, lods[level - 1].get_string());
                    }
                }
            }
            else
            {
                sound = this;
            }

            if (sound != lod)
            {
                int count = get_ref_count();
                for (int i = count; i > 0; i--)
                {
                    Release();
                    if (sound != null)
                    {
                        sound.AddRef();
                    }
                }

                lod = sound;
            }
        }

        public bool read(INI_Reader ini)
        {
            if (ini.is_value("file"))
            {
                file = new UniqueCacheString(ini.get_value_string());
                return true;
            }

            if (ini.is_value("attenuation"))
            {
                attenuation = FloatToInt(ini.get_value_float(0));
                return true;
            }

            if (ini.is_value("range"))
            {
                min_distance = ini.get_value_float(0);
                if (ini.is_value_empty(1))
                {
                    max_distance = RANGE_SCALE * min_distance;
                }
                else
                {
                    max_distance = ini.get_value_float(1);
                }

                return true;
            }

            if (ini.is_value("persistent"))
            {
                string? value = ini.get_value_string();
                if (CRuntime.StrICmp("space", value) == 0)
                {
                    classes = CLASS_SPACE;
                }
                else if (CRuntime.StrICmp("gameflow", value) == 0)
                {
                    classes = CLASS_GAMEFLOW;
                }
                else
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: unknown 'persistent' value %s.\n", "Lancer/cmn/SoundArch.cpp", 399, value);
                }

                return true;
            }

            if (ini.is_value("type"))
            {
                string? value = ini.get_value_string();
                foreach (var entry in SOUND_TYPES)
                {
                    if (CRuntime.StrICmp(value, entry.name) == 0)
                    {
                        type = entry.type;
                        return true;
                    }
                }

                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: unknown 'type' value %s.\n", "Lancer/cmn/SoundArch.cpp", 417, value);
                return true;
            }

            if (ini.is_value("streamer"))
            {
                streamer = ini.get_bool(0);
                return true;
            }

            if (ini.is_value("is_2d"))
            {
                is_2d = ini.get_value_bool(0);
                return true;
            }

            if (ini.is_value("pitch_bendable"))
            {
                pitch_bendable = ini.get_bool(0);
                return true;
            }

            if (ini.is_value("crv_pitch"))
            {
                random_pitch = true;
                pitch_bendable = true;
                crv_pitch = FloatToInt(ini.get_value_float(0));
                return true;
            }

            int level;
            if (ini.is_value("lod1"))
            {
                level = 0;
            }
            else if (ini.is_value("lod2"))
            {
                level = 1;
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: unknown [Sound] parameter %s.\n", "Lancer/cmn/SoundArch.cpp", 459, ini.get_name_ptr());
                ini.log_link("");
                return false;
            }

            ID_String name = new();
            name = ini.get_value_string();
            for (; level < 2; level++)
            {
                lods[level] = name;
            }

            return true;
        }

        public void assign(Archetype_Client.SoundImpl other, bool reload)
        {
            if (!reload && string.CompareOrdinal(file.value, other.file.value) == 0)
            {
                int keptHandle = handle;
                short keptRefs = refs;
                short keptLodRefs = lod_refs;
                Archetype_Client.ISound? keptLod = lod;
                bool keptLodSet = lod_set;
                CopyFrom(other);
                handle = keptHandle;
                refs = keptRefs;
                lod_refs = keptLodRefs;
                lod = keptLod;
                lod_set = keptLodSet;
                return;
            }

            int count = get_ref_count();
            for (int i = count; i > 0; i--)
            {
                Release();
            }

            CopyFrom(other);
            for (int i = count; i > 0; i--)
            {
                AddRef();
            }
        }
    }
}

public static partial class Globals
{
    public static void SoundArch_SetLodLevel(int level)
    {
        if (level != lodLevel)
        {
            lodLevel = level;
            foreach (ref var entry in sounds)
            {
                entry.second.set_lod(lodLevel);
            }
        }
    }

    public static void SoundArch_LoadClasses(int mask)
    {
        foreach (ref var entry in sounds)
        {
            Archetype_Client.SoundImpl sound = entry.second;
            if ((sound.classes & (uint)mask) != 0)
            {
                sound.AddRef();
            }
        }
    }

    public static void SoundArch_ReleaseClasses(int mask)
    {
        foreach (ref var entry in sounds)
        {
            Archetype_Client.SoundImpl sound = entry.second;
            if ((sound.classes & (uint)mask) != 0)
            {
                sound.Release();
            }
        }
    }

    public static Archetype_Client.ISound? SoundArch_Find(in ID_String nickname)
    {
        Archetype_Client.SoundImpl? sound = null;
        if (!nickname.IsEmpty())
        {
            sound = Lookup(nickname);
        }

        if (sound == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: unknown Sound archetype '%s'", "Lancer/cmn/SoundArch.cpp", 544, nickname.get_string());
        }

        return sound;
    }

    public static int SoundArch_Load(string? file, bool reload)
    {
        int count = sounds.size();
        using INI_Reader ini = new();
        if (!ini.open(file, false))
        {
            return 0;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("Sound"))
            {
                continue;
            }

            Archetype_Client.SoundImpl sound = new();
            sound.min_distance = sound.max_distance = -1.0f;
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    sound.nickname = ini.get_value_string();
                }
                else
                {
                    sound.read(ini);
                }
            }

            if (sound.nickname.IsEmpty())
            {
                ini.log_link("Sound has no nickname!");
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Sound has no nickname.  Skipping. Filename(%s) IniFile(%s).", "Lancer/cmn/SoundArch.cpp", 583, sound.file.value, file);
                continue;
            }

            float attenuation = (float)sound.attenuation;
            float clamped = attenuation > 0.0f ? 0.0f : (attenuation < MIN_ATTENUATION ? MIN_ATTENUATION : attenuation);
            if (clamped != attenuation)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: sound \"%s\" has attenuation out of valid range (0, -96)\n", "Lancer/cmn/SoundArch.cpp", 592, sound.file.value);
            }

            sound.attenuation = FloatToInt(clamped);

            if (sound.min_distance < 0.0f)
            {
                sound.min_distance = sound.max_distance = -1.0f;
            }
            else if (sound.min_distance >= sound.max_distance)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Sound archetype '%s' has invalid range.\n", "Lancer/cmn/SoundArch.cpp", 604, sound.nickname.get_string());
            }

            Add(sound.nickname, sound, reload);
        }

        return sounds.size() - count;
    }

    public static void SoundArch_Shutdown()
    {
        foreach (ref var entry in sounds)
        {
            while (entry.second.Release() != 0)
            {
            }
        }

        sounds.clear();
    }

    public static int SoundArch_CreateArchetype(Archetype_Client.ISound? sound, global::Liberty.Files.FileSystems.FileSystem? parent)
    {
        int handle = -1;
        if (ClientDALib.Sound == null || DALib.Data == null)
        {
            return handle;
        }

        string? file = sound!.get_file();
        using ComPtr<global::Liberty.Files.FileSystems.FileSystem> fs = new();
        string implementation;
        if (parent == null)
        {
            implementation = "DOS";
            parent = DALib.Data;
        }
        else
        {
            implementation = "UTF";
        }

        global::Liberty.Files.FileSystems.OpenDescription desc = new(file, implementation);
        if (parent.CreateInstance(desc, out fs.Out()) == global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            bool flat = PerfOptions.GetEnumOption(PerfOptions.EnumOptionType.USE_3D_SOUNDS) < 1.0f;
            uint options;
            if (sound.is_2d_sound() || flat)
            {
                options = (uint)(global::Liberty.Audio.ArchetypeOptions.MuteAtMaxDistance | global::Liberty.Audio.ArchetypeOptions.Pan);
            }
            else
            {
                options = (uint)(global::Liberty.Audio.ArchetypeOptions.MuteAtMaxDistance | global::Liberty.Audio.ArchetypeOptions.ThreeD);
            }

            bool bend = GetConfigOption((int)CONFIG_AUDIO) != 0 && GetConfigOption((int)CONFIG_PITCH_BEND_SOUNDS) != 0;
            if (sound.is_pitch_bendable() && bend)
            {
                options |= (uint)global::Liberty.Audio.ArchetypeOptions.FrequencyControl;
            }

            handle = ClientDALib.Sound.CreateArchetype(fs.ptr, (global::Liberty.Audio.ArchetypeOptions)options);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Sound filename \"%s\" not found.\n", "Lancer/cmn/SoundArch.cpp", 670, file);
        }

        if (handle == -1)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Failed to create archetype for sound filename \"%s\"\n", "Lancer/cmn/SoundArch.cpp", 675, file);
        }

        return handle;
    }

    public static void CensusSounds(CensusWriter census)
    {
        census.section("client.sound");
        foreach (ref var e in sounds)
        {
            uint id = e.first;
            Archetype_Client.SoundImpl sound = e.second;
            using CensusScope scope = new(census, "sound 0x%08x", id);
            census.text("nickname", sound.nickname.get_string());
            census.text("file", sound.file.value);
            census.real("min_distance", sound.min_distance);
            census.real("max_distance", sound.max_distance);
            census.integer("attenuation", sound.attenuation);
            census.integer("crv_pitch", sound.crv_pitch);
            census.integer("type", sound.type);
            census.hex("persistent", sound.classes);
            census.flag("pitch_bendable", sound.pitch_bendable);
            census.flag("random_pitch", sound.random_pitch);
            census.flag("streamer", sound.streamer);
            census.flag("is_2d", sound.is_2d);
            census.hex("lod1", sound.lods[0].id);
            census.hex("lod2", sound.lods[1].id);
        }
        using CensusScope scope2 = new(census, "sound");
        census.integer("count", (long)sounds.size());
    }
}

internal static partial class SoundArch_cpp
{
    internal const float MIN_ATTENUATION = -96.0f;
    internal const float RANGE_SCALE = 30.0f;
    internal static readonly (string name, uint type)[] SOUND_TYPES =
    {
        ("normal", 0),
        ("interface", 1),
        ("voice", 2),
        ("music", 3),
        ("ambience", 4),
    };
    internal const uint CLASS_SPACE = 1;
    internal const uint CLASS_GAMEFLOW = 2;
    internal static readonly uint noneID = CreateID("NONE");
    internal static int lodLevel = 0;
    internal static StdMap<uint, Archetype_Client.SoundImpl> sounds = new(() => new Archetype_Client.SoundImpl());

    internal static Archetype_Client.SoundImpl? Lookup(in ID_String nickname)
    {
        var it = sounds.find(nickname.id);
        if (it != sounds.end())
        {
            return it.Value.second;
        }

        return null;
    }

    internal static Archetype_Client.SoundImpl? Add(in ID_String nickname, Archetype_Client.SoundImpl sound, bool reload)
    {
        Archetype_Client.SoundImpl? existing = null;
        if (!nickname.IsEmpty())
        {
            existing = Lookup(nickname);
        }

        if (existing != null)
        {
            if (CRuntime.StrICmp(existing.nickname.get_string(), nickname.get_string()) == 0)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Redefining sound '%s'.\n", "Lancer/cmn/SoundArch.cpp", 182, nickname.get_string());
                existing.assign(sound, reload);
                return existing;
            }

            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Sound nickname collision (%s) and (%s)\n", "Lancer/cmn/SoundArch.cpp", 187, existing.nickname.get_string(), nickname.get_string());
            return null;
        }

        return sounds.emplace(sound.nickname.id, sound.Clone()).first.Value.second;
    }
}
