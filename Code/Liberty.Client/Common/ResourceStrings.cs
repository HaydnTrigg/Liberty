using System;
using Liberty.Client.Interface;

namespace Liberty.Client.Common;

public static class ResourceStrings
{
    public static void Append(char[] chars, ref int position, int end, StringId id)
    {
        string text = Load(id, end - position);
        int length = text.Length;
        if (length == 0)
        {
            Log.Warning($"Failed to load ids: {id:d}");
        }

        if (end - position >= 1)
        {
            MemoryExtensions.AsSpan(chars, position, length + 1).Clear();
            text.CopyTo(MemoryExtensions.AsSpan(chars, position));
        }

        position += length;

        if (end == position)
        {
            --position;
            chars[position] = '\0';
            ++position;
        }
    }

    public static string LoadCopy(StringId id)
    {
        string text = Load(id, 1024);
        if (text.Length == 0)
        {
            Log.Error($"Failed to find string resource {id:d}");
        }
        return text;
    }

    public static string Load(StringId id, int count)
    {
        if (count < 1)
        {
            return "";
        }
        string text = RichText.TryFindString(id, out string found) ? found[..Math.Min(count - 1, found.Length)] : "";
        if (text.Length == 0 && RichText.TryFindInfocard(id, out string infocard) && infocard.Length > 1)
        {
            text = infocard.Substring(1, Math.Min(infocard.Length - 1, count - 1));
        }
        return text;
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
}
