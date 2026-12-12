using Liberty.Client.Interface;

namespace Liberty.Client.Common;

public static class ResourceStrings
{
    public static void Append(char[] chars, ref int position, int end, uint id)
    {
        string text = "";
        int length = Load(id, ref text, end - position);
        if (length == 0)
        {
            GameLog.Warning($"Failed to load ids: {id}");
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

    public static void LoadCopy(ref string? copy, uint id)
    {
        string buffer = "";
        if (Load(id, ref buffer, 1024) == 0)
        {
            GameLog.Error($"Failed to find string resource {id}");
        }

        HeapStrings.CopyWide(ref copy, buffer);
    }

    public static int Load(uint id, ref string buffer, int count)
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
                uint available = text != null && text.Length > 0 ? (uint)(text.Length - 1) : 0;
                if (copyLength > available)
                {
                    copyLength = available;
                }
                buffer = copyLength == 0 ? "" : text!.Substring(1, (int)copyLength);
                return (int)copyLength;
            }
        }
        return length;
    }

    public const uint IdsClose = 0x409;

    public const uint IdsOk = 0x411;

    public const uint IdsWaypoint = 0x442;

    public const uint IdsCreditsPrefix = 0x476;

    public const uint IdsYes = 0x4DC;

    public const uint IdsNo = 0x4DD;

    public const uint IdsReturnToGame = 0x58B;

    public const uint IdsYouAreDead = 0x723;

    public const uint IdsQuitToMainMenu = 0x75B;

    public const uint IdsCancel = 0x2148;

    internal static int LoadTableEntry(uint id, ref string buffer, int count)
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
        buffer = text!.Substring(0, (int)copyLength);
        return (int)copyLength;
    }
}
