
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CommReferrable_cpp;

public partial interface CommReferrable
{
    bool HasVoiceInfo() => HasVoiceInfo(this);

    static bool HasVoiceInfo(CommReferrable self)
    {
        return self.msgIdPrefix.Length != 0;
    }

    string GetMsgIdPrefix() => GetMsgIdPrefix(this);

    static string GetMsgIdPrefix(CommReferrable self)
    {
        return self.msgIdPrefix;
    }

    bool read_comm_ini_data(INI_Reader ini) => read_comm_ini_data(this, ini);

    static bool read_comm_ini_data(CommReferrable self, INI_Reader ini)
    {
        if (ini.is_value("msg_id_prefix"))
        {
            self.msgIdPrefix = Text.Fit(ini.get_value_string() ?? "", 64 - 1);
            return true;
        }
        return false;
    }
}

internal static partial class CommReferrable_cpp
{
}
