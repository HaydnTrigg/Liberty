
namespace Liberty.Game.Common;

public static partial class Globals
{
    public static uint TStringCopy(ref string buffer, uint size, string? text)
    {
        uint length = 0;
        if (text != null)
        {
            length = (uint)text.Length;
            if (length >= size)
            {
                length = size - 1;
            }
            buffer = text.Substring(0, (int)length);
        }
        return length;
    }
}

