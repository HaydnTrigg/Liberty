using Liberty.Files.Ini;

namespace Liberty.Game.Common;

public interface ICommReferrable
{
    CommReferrableState CommReferrableState { get; }

    ref string MessageIdPrefix => ref CommReferrableState.MessageIdPrefix;

    bool HasVoiceInfo() => HasVoiceInfo(this);

    static bool HasVoiceInfo(ICommReferrable self)
    {
        return self.MessageIdPrefix.Length != 0;
    }

    string GetMessageIdPrefix() => GetMessageIdPrefix(this);

    static string GetMessageIdPrefix(ICommReferrable self)
    {
        return self.MessageIdPrefix;
    }

    bool ReadCommIniData(IniReader ini) => ReadCommIniData(this, ini);

    static bool ReadCommIniData(ICommReferrable self, IniReader ini)
    {
        if (ini.IsValue("msg_id_prefix"))
        {
            self.MessageIdPrefix = ini.Value ?? "";
            return true;
        }
        return false;
    }
}
