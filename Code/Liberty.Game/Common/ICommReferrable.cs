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

    bool ReadCommIniData(IniFileReader ini) => ReadCommIniData(this, ini);

    static bool ReadCommIniData(ICommReferrable self, IniFileReader ini)
    {
        if (ini.IsValue("msg_id_prefix"))
        {
            self.MessageIdPrefix = ini.GetValueString() ?? "";
            return true;
        }
        return false;
    }
}
