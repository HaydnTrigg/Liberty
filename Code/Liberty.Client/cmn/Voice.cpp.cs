
using System.Collections.Generic;
using System.IO;
namespace Liberty.Client;
using static Liberty.Client.Voice_cpp;

public partial class VoiceMsg
{
    public VoiceMsg()
    {
        handle = -1;
        voice = null;
        priority = 0;
        attenuation = 0;
        refs = 0;
    }

    public override int get_handle()
    {
        return handle;
    }

    public override string? get_file()
    {
        return voice!.get_file(nickname.id);
    }

    public override int get_type()
    {
        return VOICE_SOUND_TYPE;
    }

    public override bool AddRef()
    {
        if (handle == -1)
        {
            global::Liberty.Files.FileSystems.FileSystem? fs = voice!.open();
            handle = SoundArch_CreateArchetype(this, fs);
            if (fs != null)
            {
                fs.Release();
            }
        }

        refs++;
        return handle != -1;
    }

    public override int Release()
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

    public override int get_ref_count()
    {
        return refs;
    }

    public override int get_attenuation()
    {
        return attenuation;
    }

    public override float get_min_distance()
    {
        return -1.0f;
    }

    public override float get_max_distance()
    {
        return -1.0f;
    }

    public override bool is_streamed()
    {
        return false;
    }

    public override bool is_2d_sound()
    {
        return true;
    }

    public override float get_pitch()
    {
        return 0.0f;
    }

    public override Archetype_Client.ISound? get_lod_sound()
    {
        return this;
    }

    public override int get_priority()
    {
        return priority;
    }
}

public partial class VoiceProfile
{
    public void find_utf()
    {
        string dir = "";
        string path;
        GetFileSysPath(ref dir, "audio", global::Liberty.Files.FileSystems.DataFolder.Files);
        path = Path.Join(dir, name.value + ".utf");
        if (Path.Exists(path))
        {
            utf = path;
        }
    }

    public override string? get_name()
    {
        return nickname.get_string();
    }

    public override void set_file(uint msg, string? file)
    {
        if (utf.Length == 0)
        {
            files[msg] = file!;
        }
    }

    public override string? get_file(uint msg)
    {
        if (utf.Length == 0)
        {
            if (files.TryGetValue(msg, out string? file))
            {
                return file;
            }
        }
        else if (find_line(msg) is Archetype_Client.ISound line)
        {
            return $"0x{line.nickname.id:X}";
        }

        return "";
    }

    public override global::Liberty.Files.FileSystems.FileSystem? open()
    {
        if (utf.Length != 0)
        {
            global::Liberty.Files.FileSystems.OpenDescription desc = new(utf, "UTF");
            global::Liberty.Files.FileSystems.FileSystem? fs;
            if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(desc, out fs) == global::Liberty.Files.FileSystems.GenResult.Ok)
            {
                return fs;
            }
        }

        return null;
    }

    public override Archetype_Client.ISound? find_line(uint msg)
    {
        return msgs.GetValueOrDefault(msg);
    }

    public override List<string>? get_scripts()
    {
        return scripts;
    }
}

public static partial class Globals
{
    public static VoiceProfile? Voice_Find(uint id)
    {
        if (voices.TryGetValue(id, out VoiceProfile? voice))
        {
            return voice;
        }

        return null;
    }

    public static void Voice_Load(string? file)
    {
        INI_Reader ini = new();
        if (!ini.open(file))
        {
            return;
        }

        VoiceProfile? voice = null;
        while (ini.read_header())
        {
            if (ini.is_header("Voice"))
            {
                VoiceProfile profile = new();
                string extend = "";
                while (ini.read_value())
                {
                    if (ini.is_value("nickname"))
                    {
                        string? value = ini.get_value_string();
                        profile.nickname.id = CreateID(value);
                        profile.name = new CacheString(value);
                    }
                    else if (ini.is_value("extend"))
                    {
                        extend = ini.get_value_string();
                    }
                    else if (ini.is_value("script"))
                    {
                        profile.scripts.Add(ini.get_value_string()!);
                    }
                    else
                    {
                        string? name_ptr = ini.get_name_ptr();
                        string? profile_name = profile.get_name();
                        GameLog.Warning($"Lancer/cmn/Voice.cpp(292) : *** WARNING: Voice ({profile_name}) has invalid parameter {name_ptr}");
                    }
                }

                voice = extend.Length == 0 ? AddVoice(profile) : Voice_Find(CreateID(extend));
            }
            else if (ini.is_header("Sound") || ini.is_header("VoiceSound"))
            {
                if (voice == null)
                {
                    GameLog.Warning("Lancer/cmn/Voice.cpp(303) : *** WARNING: Voice [Sound] listed outside [Voice] block\n");
                    continue;
                }

                VoiceMsg msg = new(voice);
                while (ini.read_value())
                {
                    if (ini.is_value("file"))
                    {
                        msg.voice!.set_file(msg.nickname.id, ini.get_value_string());
                    }
                    else if (ini.is_value("priority"))
                    {
                        msg.priority = (sbyte)ini.get_value_int(0);
                    }
                    else if (ini.is_value("attenuation"))
                    {
                        msg.attenuation = (sbyte)ini.get_value_int(0);
                    }
                    else if (ini.is_value("duration"))
                    {
                    }
                    else if (ini.is_value("msg"))
                    {
                        msg.nickname.id = CreateID(ini.get_value_string(0));
                    }
                    else
                    {
                        string? name_ptr = ini.get_name_ptr();
                        string? voice_name = voice.get_name();
                        GameLog.Warning($"Lancer/cmn/Voice.cpp(334) : *** WARNING: Voice ({voice_name}) has invalid [Sound] parameter {name_ptr}");
                    }
                }

                if (msg.nickname.IsEmpty())
                {
                    GameLog.Error($"Lancer/cmn/Voice.cpp(341) : *** ERROR: Voice ({voice.get_name()}) missing [Sound] msg parameter");
                }
                else
                {
                    voice.add(msg.nickname.id, msg);
                }
            }
        }

    }

    public static void Voice_Shutdown()
    {
        voices.Clear();
    }

    public static void CensusVoices(CensusWriter census)
    {
        census.section("client.voice");
        foreach ((uint id, VoiceProfile voice) in voices)
        {
            using CensusScope scope = new(census, $"voice 0x{id:x8}");
            census.text("nickname", voice.name.value);

            string utf = voice.utf;
            int slash = utf.LastIndexOf('\\');
            census.text("utf", slash != -1 ? utf.Substring(slash + 1) : utf);

            census.integer("script.count", voice.scripts.Count);
            int index = 0;
            foreach (string script in voice.scripts)
            {
                string key = $"script[{index++}]";
                census.text(key, script);
            }

            census.integer("msg.count", voice.msgs.Count);
            foreach ((uint msg, VoiceMsg line) in voice.msgs)
            {
                using CensusScope element = new(census, $"msg 0x{msg:x8}");
                census.integer("priority", line.priority);
                census.integer("attenuation", line.attenuation);
            }

            census.integer("file.count", voice.files.Count);
            foreach ((uint msg, string file) in voice.files)
            {
                using CensusScope element = new(census, $"file 0x{msg:x8}");
                census.text("", file);
            }
        }
        using CensusScope scope2 = new(census, "voice");
        census.integer("count", voices.Count);
    }
}

internal static partial class Voice_cpp
{
    internal const int VOICE_SOUND_TYPE = 2;
    internal static SortedDictionary<uint, VoiceProfile> voices = [];

    internal static VoiceProfile? AddVoice(VoiceProfile profile)
    {
        if (!voices.TryAdd(profile.nickname.id, profile))
        {
            return null;
        }

        profile.find_utf();
        return profile;
    }
}
