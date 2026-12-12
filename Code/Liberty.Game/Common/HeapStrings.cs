namespace Liberty.Game.Common;

public static class HeapStrings
{
    public static void Copy(ref string? target, string? text)
    {
        if (text != null)
        {
            target = text;
        }
        else
        {
            target = null;
        }
    }

    public static void Free(ref string? target)
    {
        if (target != null)
        {
            target = null;
        }
    }

    public static string? CopyWide(ref string? target, string? text)
    {
        if (text != null)
        {
            target = text;
        }
        else
        {
            target = null;
        }
        return target;
    }

    public static void FreeWide(ref string? target)
    {
        if (target != null)
        {
            target = null;
        }
    }
}
