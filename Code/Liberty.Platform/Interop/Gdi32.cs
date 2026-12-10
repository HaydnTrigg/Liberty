using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

public static partial class Gdi32
{
    public const int BlackBrush = 4;

    [LibraryImport("gdi32.dll")]
    public static partial nint GetStockObject(int index);
}
