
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
            ClientDALib.Sound!.DestroyArchetype(handle);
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
        GetFileSysPath(ref dir, "audio", DALib.Data);
        path = CRuntime._makepath(null, dir, name.value, "utf");
        if (CRuntime._access(path, 0) != -1)
        {
            utf = path;
        }
    }

    public override uint get_id()
    {
        return nickname.id;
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

    private static string get_file_node = "";

    public override string? get_file(uint msg)
    {
        if (utf.Length == 0)
        {
            var it = files.find(msg);
            if (it != files.end())
            {
                return it.Value.second;
            }
        }
        else if (find_line(msg) is Archetype_Client.ISound line)
        {
            get_file_node = Text.Fit(CFormat.Sprintf("0x%X", line.nickname.id), 15);
            return get_file_node;
        }

        return "";
    }

    public override string? unknown1C(uint msg)
    {
        return "";
    }

    public override global::Liberty.Files.FileSystems.FileSystem? open()
    {
        if (utf.Length != 0)
        {
            global::Liberty.Files.FileSystems.OpenDescription desc = new(utf, "UTF");
            global::Liberty.Files.FileSystems.FileSystem? fs;
            if (DALib.Data!.CreateInstance(desc, out fs) == global::Liberty.Files.FileSystems.GenResult.Ok)
            {
                return fs;
            }
        }

        return null;
    }

    public override Archetype_Client.ISound? find_line(uint msg)
    {
        var it = msgs.find(msg);
        if (it != msgs.end())
        {
            return it.Value.second;
        }

        return null;
    }

    public override StdList<string>? get_scripts()
    {
        return scripts;
    }
}

public static partial class Globals
{
    public static VoiceProfile? Voice_Find(uint id)
    {
        var it = voices.find(id);
        if (it != voices.end())
        {
            return it.Value.second;
        }

        return null;
    }

    public static int Voice_Load(string? file)
    {
        int count = voices.size();
        using INI_Reader ini = new();
        if (!ini.open(file, false))
        {
            return 0;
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
                        extend = Text.Fit(ini.get_value_string(), 127);
                    }
                    else if (ini.is_value("script"))
                    {
                        profile.scripts.push_back(ini.get_value_string()!);
                    }
                    else
                    {
                        string? name_ptr = ini.get_name_ptr();
                        string? profile_name = profile.get_name();
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Voice (%s) has invalid parameter %s", "Lancer/cmn/Voice.cpp", 292, profile_name, name_ptr);
                        ini.log_link("");
                    }
                }

                voice = extend.Length == 0 ? AddVoice(profile) : Voice_Find(CreateID(extend));
            }
            else if (ini.is_header("Sound") || ini.is_header("VoiceSound"))
            {
                if (voice == null)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Lancer/cmn/Voice.cpp", 303, "Voice [Sound] listed outside [Voice] block\n");
                    ini.log_link("");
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
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Voice (%s) has invalid [Sound] parameter %s", "Lancer/cmn/Voice.cpp", 334, voice_name, name_ptr);
                        ini.log_link("");
                    }
                }

                if (msg.nickname.IsEmpty())
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Voice (%s) missing [Sound] msg parameter", "Lancer/cmn/Voice.cpp", 341, voice.get_name());
                    ini.log_link("");
                }
                else
                {
                    voice.add(msg.nickname.id, msg);
                }
            }
        }

        return voices.size() - count;
    }

    public static void Voice_Shutdown()
    {
        voices.clear();
    }

    public static void CensusVoices(CensusWriter census)
    {
        census.section("client.voice");
        foreach (ref var e in voices)
        {
            uint id = e.first;
            VoiceProfile voice = e.second;
            using CensusScope scope = new(census, "voice 0x%08x", id);
            census.text("nickname", voice.name.value);

            string utf = voice.utf;
            int slash = utf.LastIndexOf('\\');
            census.text("utf", slash != -1 ? utf.Substring(slash + 1) : utf);

            census.integer("script.count", (long)voice.scripts.size());
            int index = 0;
            foreach (string script in voice.scripts)
            {
                string key = Text.Fit(CFormat.Sprintf("script[%d]", index++), 31);
                census.text(key, script);
            }

            census.integer("msg.count", (long)voice.msgs.size());
            foreach (ref var m in voice.msgs)
            {
                uint msg = m.first;
                VoiceMsg line = m.second;
                using CensusScope element = new(census, "msg 0x%08x", msg);
                census.integer("priority", line.priority);
                census.integer("attenuation", line.attenuation);
            }

            census.integer("file.count", (long)voice.files.size());
            foreach (ref var f in voice.files)
            {
                uint msg = f.first;
                string file = f.second;
                using CensusScope element = new(census, "file 0x%08x", msg);
                census.text("", file);
            }
        }
        using CensusScope scope2 = new(census, "voice");
        census.integer("count", (long)voices.size());
    }
}

internal static partial class Voice_cpp
{
    internal const int VOICE_SOUND_TYPE = 2;
    internal static StdMap<uint, VoiceProfile> voices = new(() => new VoiceProfile());

    internal static VoiceProfile? AddVoice(VoiceProfile profile)
    {
        var result = voices.emplace(profile.nickname.id, profile);
        if (!result.second)
        {
            return null;
        }

        VoiceProfile voice = result.first.Value.second;
        voice.find_utf();
        return voice;
    }
}
