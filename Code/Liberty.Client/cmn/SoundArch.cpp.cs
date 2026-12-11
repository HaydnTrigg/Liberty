
using System.Collections.Generic;
using System;
namespace Liberty.Client;
using static Liberty.Client.SoundArch_cpp;

public static partial class Archetype_Client
{
    public partial class SoundImpl : Archetype_Client.ISound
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
        public SoundClasses classes = SoundClasses.None;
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
                if (handle == -1 && ClientSoundManager.Current != null)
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
                    ClientSoundManager.Current!.DestroyArchetype(handle);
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
                    pitch = GameRandom.Next(-crv_pitch, crv_pitch + 1);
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
                        GameLog.Error($"Lancer/cmn/SoundArch.cpp(331) : *** ERROR: [Sound] {nickname.get_string()}. Specified 'lod{level} = {lods[level - 1].get_string()}' not found.  Sound won't play.");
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

        public void read(INI_Reader ini)
        {
            if (ini.is_value("file"))
            {
                file = new UniqueCacheString(ini.get_value_string());
                return;
            }

            if (ini.is_value("attenuation"))
            {
                attenuation = FloatToInt(ini.get_value_float(0));
                return;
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

                return;
            }

            if (ini.is_value("persistent"))
            {
                string? value = ini.get_value_string();
                if (string.Equals("space", value, StringComparison.OrdinalIgnoreCase))
                {
                    classes = SoundClasses.Space;
                }
                else if (string.Equals("gameflow", value, StringComparison.OrdinalIgnoreCase))
                {
                    classes = SoundClasses.Gameflow;
                }
                else
                {
                    GameLog.Warning($"Lancer/cmn/SoundArch.cpp(399) : *** WARNING: unknown 'persistent' value {value}.\n");
                }

                return;
            }

            if (ini.is_value("type"))
            {
                string? value = ini.get_value_string();
                foreach (var entry in SOUND_TYPES)
                {
                    if (string.Equals(value, entry.name, StringComparison.OrdinalIgnoreCase))
                    {
                        type = entry.type;
                        return;
                    }
                }

                GameLog.Warning($"Lancer/cmn/SoundArch.cpp(417) : *** WARNING: unknown 'type' value {value}.\n");
                return;
            }

            if (ini.is_value("streamer"))
            {
                streamer = ini.get_bool(0);
                return;
            }

            if (ini.is_value("is_2d"))
            {
                is_2d = ini.get_value_bool(0);
                return;
            }

            if (ini.is_value("pitch_bendable"))
            {
                pitch_bendable = ini.get_bool(0);
                return;
            }

            if (ini.is_value("crv_pitch"))
            {
                random_pitch = true;
                pitch_bendable = true;
                crv_pitch = FloatToInt(ini.get_value_float(0));
                return;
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
                GameLog.Warning($"Lancer/cmn/SoundArch.cpp(459) : *** WARNING: unknown [Sound] parameter {ini.get_name_ptr()}.\n");
                return;
            }

            ID_String name = new();
            name = ini.get_value_string();
            for (; level < 2; level++)
            {
                lods[level] = name;
            }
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
            foreach (Archetype_Client.SoundImpl sound in sounds.Values)
            {
                sound.set_lod(lodLevel);
            }
        }
    }

    public static void SoundArch_LoadClasses(SoundClasses mask)
    {
        foreach (Archetype_Client.SoundImpl sound in sounds.Values)
        {
            if ((sound.classes & mask) != 0)
            {
                sound.AddRef();
            }
        }
    }

    public static void SoundArch_ReleaseClasses(SoundClasses mask)
    {
        foreach (Archetype_Client.SoundImpl sound in sounds.Values)
        {
            if ((sound.classes & mask) != 0)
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
            GameLog.Warning($"Lancer/cmn/SoundArch.cpp(544) : *** WARNING: unknown Sound archetype '{nickname.get_string()}'");
        }

        return sound;
    }

    public static void SoundArch_Load(string? file, bool reload)
    {
        INI_Reader ini = new();
        if (!ini.open(file))
        {
            return;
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
                GameLog.Error($"Lancer/cmn/SoundArch.cpp(583) : *** ERROR: Sound has no nickname.  Skipping. Filename({sound.file.value}) IniFile({file}).");
                continue;
            }

            float attenuation = (float)sound.attenuation;
            float clamped = attenuation > 0.0f ? 0.0f : (attenuation < MIN_ATTENUATION ? MIN_ATTENUATION : attenuation);
            if (clamped != attenuation)
            {
                GameLog.Warning($"Lancer/cmn/SoundArch.cpp(592) : *** WARNING: sound \"{sound.file.value}\" has attenuation out of valid range (0, -96)\n");
            }

            sound.attenuation = FloatToInt(clamped);

            if (sound.min_distance < 0.0f)
            {
                sound.min_distance = sound.max_distance = -1.0f;
            }
            else if (sound.min_distance >= sound.max_distance)
            {
                GameLog.Warning($"Lancer/cmn/SoundArch.cpp(604) : *** WARNING: Sound archetype '{sound.nickname.get_string()}' has invalid range.\n");
            }

            Add(sound.nickname, sound, reload);
        }

    }

    public static void SoundArch_Shutdown()
    {
        foreach (Archetype_Client.SoundImpl sound in sounds.Values)
        {
            while (sound.Release() != 0)
            {
            }
        }

        sounds.Clear();
    }

    public static int SoundArch_CreateArchetype(Archetype_Client.ISound? sound, global::Liberty.Files.FileSystems.FileSystem? parent)
    {
        int handle = -1;
        if (ClientSoundManager.Current == null || global::Liberty.Files.FileSystems.DataFolder.Files == null)
        {
            return handle;
        }

        string? file = sound!.get_file();
        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        try
        {
            string implementation;
            if (parent == null)
            {
                implementation = "DOS";
                parent = global::Liberty.Files.FileSystems.DataFolder.Files;
            }
            else
            {
                implementation = "UTF";
            }

            global::Liberty.Files.FileSystems.OpenDescription desc = new(file, implementation);
            if (parent.CreateInstance(desc, out fs) == global::Liberty.Files.FileSystems.GenResult.Ok)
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

                bool bend = ConfigOptionOn(CONFIG_AUDIO) && ConfigOptionOn(CONFIG_PITCH_BEND_SOUNDS);
                if (sound.is_pitch_bendable() && bend)
                {
                    options |= (uint)global::Liberty.Audio.ArchetypeOptions.FrequencyControl;
                }

                handle = ClientSoundManager.Current.CreateArchetype(fs, (global::Liberty.Audio.ArchetypeOptions)options);
            }
            else
            {
                GameLog.Warning($"Lancer/cmn/SoundArch.cpp(670) : *** WARNING: Sound filename \"{file}\" not found.\n");
            }

            if (handle == -1)
            {
                GameLog.Warning($"Lancer/cmn/SoundArch.cpp(675) : *** WARNING: Failed to create archetype for sound filename \"{file}\"\n");
            }

            return handle;
        }
        finally
        {
            fs?.Release();
        }
    }

    public static void CensusSounds(CensusWriter census)
    {
        census.section("client.sound");
        foreach ((uint id, Archetype_Client.SoundImpl sound) in sounds)
        {
            using CensusScope scope = new(census, $"sound 0x{id:x8}");
            census.text("nickname", sound.nickname.get_string());
            census.text("file", sound.file.value);
            census.real("min_distance", sound.min_distance);
            census.real("max_distance", sound.max_distance);
            census.integer("attenuation", sound.attenuation);
            census.integer("crv_pitch", sound.crv_pitch);
            census.integer("type", sound.type);
            census.hex("persistent", (uint)sound.classes);
            census.flag("pitch_bendable", sound.pitch_bendable);
            census.flag("random_pitch", sound.random_pitch);
            census.flag("streamer", sound.streamer);
            census.flag("is_2d", sound.is_2d);
            census.hex("lod1", sound.lods[0].id);
            census.hex("lod2", sound.lods[1].id);
        }
        using CensusScope scope2 = new(census, "sound");
        census.integer("count", sounds.Count);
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
    internal static readonly uint noneID = CreateID("NONE");
    internal static int lodLevel = 0;
    internal static SortedDictionary<uint, Archetype_Client.SoundImpl> sounds = [];

    internal static Archetype_Client.SoundImpl? Lookup(in ID_String nickname)
    {
        return sounds.GetValueOrDefault(nickname.id);
    }

    internal static void Add(in ID_String nickname, Archetype_Client.SoundImpl sound, bool reload)
    {
        Archetype_Client.SoundImpl? existing = null;
        if (!nickname.IsEmpty())
        {
            existing = Lookup(nickname);
        }

        if (existing != null)
        {
            if (string.Equals(existing.nickname.get_string(), nickname.get_string(), StringComparison.OrdinalIgnoreCase))
            {
                GameLog.Warning($"Lancer/cmn/SoundArch.cpp(182) : *** WARNING: Redefining sound '{nickname.get_string()}'.\n");
                existing.assign(sound, reload);
                return;
            }

            GameLog.Error($"Lancer/cmn/SoundArch.cpp(187) : *** ERROR: Sound nickname collision ({existing.nickname.get_string()}) and ({nickname.get_string()})\n");
            return;
        }

        sounds.TryAdd(sound.nickname.id, sound.Clone());
    }
}
