using System.Collections.Generic;
using System.IO;

namespace Liberty.Client.Common;

public class VoiceProfile : ArchetypeClient.VoiceArchetype
{
    public void Add(uint id, VoiceMessage line)
    {
        if (!Lines.ContainsKey(id))
        {
            VoiceMessage copy = new(line.Voice);
            copy.CopyFrom(line);
            Lines.Add(id, copy);
        }
    }

    public IdString Nickname = new();

    public CacheString Name = new();

    public SortedDictionary<uint, VoiceMessage> Lines = [];

    public List<string> Scripts = [];

    public string UtfPath = "";

    public SortedDictionary<uint, string> Files = [];

    public void FindUtf()
    {
        string folder = "";
        string path;
        GamePaths.GetFileSystemPath(ref folder, "audio", global::Liberty.Files.FileSystems.DataFolder.Files);
        path = Path.Join(folder, Name.Value + ".utf");
        if (Path.Exists(path))
        {
            UtfPath = path;
        }
    }

    public override string GetName()
    {
        return Nickname.GetString();
    }

    public override void SetFile(uint lineId, string file)
    {
        if (UtfPath.Length == 0)
        {
            Files[lineId] = file;
        }
    }

    public override string GetFile(uint lineId)
    {
        if (UtfPath.Length == 0)
        {
            if (Files.TryGetValue(lineId, out string? file))
            {
                return file;
            }
        }
        else if (FindLine(lineId) is ArchetypeClient.SoundArchetype line)
        {
            return $"0x{line.Nickname.Id:X}";
        }

        return "";
    }

    public override global::Liberty.Files.FileSystems.FileSystem? Open()
    {
        if (UtfPath.Length != 0)
        {
            global::Liberty.Files.FileSystems.OpenDescription description = new(UtfPath, "UTF");
            global::Liberty.Files.FileSystems.FileSystem? utfFile;
            if (global::Liberty.Files.FileSystems.DataFolder.RequiredFiles.CreateInstance(description, out utfFile) == global::Liberty.Files.FileSystems.GeneralResult.Ok)
            {
                return utfFile;
            }
        }

        return null;
    }

    public override ArchetypeClient.SoundArchetype? FindLine(uint lineId)
    {
        return Lines.GetValueOrDefault(lineId);
    }

    public override List<string> GetScripts()
    {
        return Scripts;
    }

    public static VoiceProfile? Find(uint id)
    {
        if (s_voices.TryGetValue(id, out VoiceProfile? voice))
        {
            return voice;
        }

        return null;
    }

    public static void LoadFile(string file)
    {
        IniFileReader ini = new();
        if (!ini.Open(file))
        {
            return;
        }

        VoiceProfile? voice = null;
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Voice"))
            {
                VoiceProfile profile = new();
                string extend = "";
                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        string value = ini.GetValueString();
                        profile.Nickname.Id = NicknameId.Create(value);
                        profile.Name = new CacheString(value);
                    }
                    else if (ini.IsValue("extend"))
                    {
                        extend = ini.GetValueString();
                    }
                    else if (ini.IsValue("script"))
                    {
                        profile.Scripts.Add(ini.GetValueString());
                    }
                    else
                    {
                        string valueName = ini.GetValueName();
                        string profileName = profile.GetName();
                        GameLog.Warning($"Voice ({profileName}) has invalid parameter {valueName}");
                    }
                }

                voice = extend.Length == 0 ? Register(profile) : Find(NicknameId.Create(extend));
            }
            else if (ini.IsHeader("Sound") || ini.IsHeader("VoiceSound"))
            {
                if (voice == null)
                {
                    GameLog.Warning("Voice [Sound] listed outside [Voice] block");
                    continue;
                }

                VoiceMessage line = new(voice);
                while (ini.ReadValue())
                {
                    if (ini.IsValue("file"))
                    {
                        line.Voice.SetFile(line.Nickname.Id, ini.GetValueString());
                    }
                    else if (ini.IsValue("priority"))
                    {
                        line.Priority = (sbyte)ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("attenuation"))
                    {
                        line.Attenuation = (sbyte)ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("duration"))
                    {
                    }
                    else if (ini.IsValue("msg"))
                    {
                        line.Nickname.Id = NicknameId.Create(ini.GetValueString(0));
                    }
                    else
                    {
                        string valueName = ini.GetValueName();
                        string voiceName = voice.GetName();
                        GameLog.Warning($"Voice ({voiceName}) has invalid [Sound] parameter {valueName}");
                    }
                }

                if (line.Nickname.IsEmpty())
                {
                    GameLog.Error($"Voice ({voice.GetName()}) missing [Sound] msg parameter");
                }
                else
                {
                    voice.Add(line.Nickname.Id, line);
                }
            }
        }
    }

    public static void Shutdown()
    {
        s_voices.Clear();
    }

    public static void WriteCensus(CensusWriter census)
    {
        census.Section("client.voice");
        foreach ((uint id, VoiceProfile voice) in s_voices)
        {
            using CensusScope scope = new(census, $"voice 0x{id:x8}");
            census.Text("nickname", voice.Name.Value);

            string utf = voice.UtfPath;
            int slash = utf.LastIndexOf('\\');
            census.Text("utf", slash != -1 ? utf.Substring(slash + 1) : utf);

            census.Integer("script.count", voice.Scripts.Count);
            int index = 0;
            foreach (string script in voice.Scripts)
            {
                string key = $"script[{index++}]";
                census.Text(key, script);
            }

            census.Integer("msg.count", voice.Lines.Count);
            foreach ((uint lineId, VoiceMessage line) in voice.Lines)
            {
                using CensusScope element = new(census, $"msg 0x{lineId:x8}");
                census.Integer("priority", line.Priority);
                census.Integer("attenuation", line.Attenuation);
            }

            census.Integer("file.count", voice.Files.Count);
            foreach ((uint lineId, string file) in voice.Files)
            {
                using CensusScope element = new(census, $"file 0x{lineId:x8}");
                census.Text("", file);
            }
        }
        using CensusScope countScope = new(census, "voice");
        census.Integer("count", s_voices.Count);
    }

    internal static SortedDictionary<uint, VoiceProfile> s_voices = [];

    internal static VoiceProfile? Register(VoiceProfile profile)
    {
        if (!s_voices.TryAdd(profile.Nickname.Id, profile))
        {
            return null;
        }

        profile.FindUtf();
        return profile;
    }
}
