
namespace Liberty.Game.Common;

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 512)]
public partial struct CHARACTER_ID
{
    public CHARACTER_ID()
    {
        charFilename[0] = 0;
    }

    public readonly bool is_valid()
    {
        return charFilename[0] != 0;
    }

    public void invalidate()
    {
        charFilename[0] = 0;
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public Array512<sbyte> charFilename;

}
