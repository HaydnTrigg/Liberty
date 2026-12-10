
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

        public abstract uint get_id();

        public abstract string? get_name();

        public abstract Archetype_Client.ISound? find_line(uint msg);

        public abstract StdList<string>? get_scripts();

        public abstract string? unknown1C(uint msg);
    }
}

public partial class VoiceMsg : Archetype_Client.IVoiceMsg, IClone<VoiceMsg>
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

    public VoiceMsg Clone()
    {
        VoiceMsg copy = new();
        copy.CopyFrom(this);
        return copy;
    }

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
        if (msgs.find(id) == msgs.end())
        {
            msgs[id].CopyFrom(msg);
        }
    }

    public ID_String nickname = new();
    public CacheString name = new();
    public StdMap<uint, VoiceMsg> msgs = new(() => new VoiceMsg());
    public StdList<string> scripts = new();
    public string utf = "";
    public StdMap<uint, string> files = new();
}
