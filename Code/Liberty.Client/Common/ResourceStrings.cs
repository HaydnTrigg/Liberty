using Liberty.Client.Interface;

namespace Liberty.Client.Common;

public static class ResourceStrings
{
    public static void Append(char[] chars, ref int position, int end, StringId id)
    {
        string text = "";
        int length = Load(id, ref text, end - position);
        if (length == 0)
        {
            GameLog.Warning($"Failed to load ids: {id:d}");
        }

        if (end - position >= 1)
        {
            global::System.MemoryExtensions.AsSpan(chars, position, length + 1).Clear();
            text.CopyTo(global::System.MemoryExtensions.AsSpan(chars, position));
        }

        position += length;

        if (end == position)
        {
            --position;
            chars[position] = '\0';
            ++position;
        }
    }

    public static void LoadCopy(ref string? copy, StringId id)
    {
        string buffer = "";
        if (Load(id, ref buffer, 1024) == 0)
        {
            GameLog.Error($"Failed to find string resource {id:d}");
        }

        HeapStrings.CopyWide(ref copy, buffer);
    }

    public static int Load(StringId id, ref string buffer, int count)
    {
        if (count < 1)
        {
            return 0;
        }

        int length = LoadTableEntry(id, ref buffer, count);
        if (length == 0)
        {
            uint size = 0;
            string? text = null;
            if (RichText.FindInfocard(id, ref text, ref size))
            {
                uint copyLength = size - 1;
                if (copyLength >= (uint)(count - 1))
                {
                    copyLength = (uint)(count - 1);
                }
                uint available = text.Length > 0 ? (uint)(text.Length - 1) : 0;
                if (copyLength > available)
                {
                    copyLength = available;
                }
                buffer = copyLength == 0 ? "" : text.Substring(1, (int)copyLength);
                return (int)copyLength;
            }
        }
        return length;
    }

    public const StringId IdsLoadGame = (StringId)1269;

    public const StringId IdsVersionFormat = (StringId)1271;

    public const StringId IdsCharacterDestroyFailed = (StringId)1851;

    public const StringId IdsCharacterListFailed = (StringId)1852;

    public const StringId IdsServerDescription = (StringId)1860;

    public const StringId IdsNoNewAccounts = (StringId)1871;

    public const StringId IdsPasswordRequired = (StringId)1872;

    public const StringId IdsBackToMainMenuTip = (StringId)2758;

    public const StringId IdsServerDescriptionTip = (StringId)2760;

    public const StringId IdsOtherInformation = (StringId)0x6007C;

    public const StringId IdsClose = (StringId)0x409;

    public const StringId IdsOk = (StringId)0x411;

    public const StringId IdsWaypoint = (StringId)0x442;

    public const StringId IdsCreditsPrefix = (StringId)0x476;

    public const StringId IdsCloseButton = (StringId)0x3A1;

    public const StringId IdsAcceptButton = (StringId)0x4AD;

    public const StringId IdsYes = (StringId)0x4DC;

    public const StringId IdsNo = (StringId)0x4DD;

    public const StringId IdsShipLabel = (StringId)0x591;

    public const StringId IdsLocationLabel = (StringId)0x593;

    public const StringId IdsCreditsLabel = (StringId)0x594;

    public const StringId IdsLevelLabel = (StringId)0x5EC;

    public const StringId IdsYesAnswer = (StringId)0x727;

    public const StringId IdsNoAnswer = (StringId)0x728;

    public const StringId IdsReturnToGame = (StringId)0x58B;

    public const StringId IdsYouAreDead = (StringId)0x723;

    public const StringId IdsQuitToMainMenu = (StringId)0x75B;

    public const StringId IdsCancel = (StringId)0x2148;

    internal static int LoadTableEntry(StringId id, ref string buffer, int count)
    {
        string? text = null;
        uint length = 0;
        if (!RichText.FindString(id, ref text, ref length))
        {
            buffer = "";
            return 0;
        }

        uint copyLength = (uint)(count - 1);
        if (copyLength >= length)
        {
            copyLength = length;
        }
        buffer = text.Substring(0, (int)copyLength);
        return (int)copyLength;
    }
}
