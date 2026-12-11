
using System.Collections.Generic;
namespace Liberty.Client;

public static partial class Archetype_Client
{
    public abstract partial class IVoiceMsg : Archetype_Client.ISound
    {
    }

    public abstract partial class IVoice
    {
        public abstract void set_file(uint msg, string? file);

        public abstract string? get_file(uint msg);

        public abstract global::Liberty.Files.FileSystems.FileSystem? open();

        public abstract string? get_name();

        public abstract Archetype_Client.ISound? find_line(uint msg);

        public abstract List<string>? get_scripts();
    }
}

public partial class VoiceMsg : Archetype_Client.IVoiceMsg
{
    public VoiceMsg(Archetype_Client.IVoice? voice)
    {
        handle = -1;
        this.voice = voice;
        priority = 0;
        attenuation = 0;
        refs = 0;
    }

    public int handle;
    public Archetype_Client.IVoice? voice;
    public sbyte priority;
    public sbyte attenuation;
    public short refs;

    public void CopyFrom(VoiceMsg other)
    {
        nickname = other.nickname;
        handle = other.handle;
        voice = other.voice;
        priority = other.priority;
        attenuation = other.attenuation;
        refs = other.refs;
    }
}

public partial class VoiceProfile : Archetype_Client.IVoice
{
    public void add(uint id, VoiceMsg msg)
    {
        if (!msgs.ContainsKey(id))
        {
            VoiceMsg line = new();
            line.CopyFrom(msg);
            msgs.Add(id, line);
        }
    }

    public ID_String nickname = new();
    public CacheString name = new();
    public SortedDictionary<uint, VoiceMsg> msgs = [];
    public List<string> scripts = [];
    public string utf = "";
    public SortedDictionary<uint, string> files = [];
}
