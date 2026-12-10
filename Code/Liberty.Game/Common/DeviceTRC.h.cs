
namespace Liberty.Game.Common;

public partial class DeviceTRC : TextRenderContext
{
    public partial class BMPImage : TextRenderContext.Image
    {
        public nint dc;
        public nint bitmap;
        public nint old;
        public static string mImageRoot = "";
    }

    public partial class WinFont
    {
        public global::Liberty.Platform.Gdi.LOGFONT logfont;
        public int height;
        public nint font;
        public global::Liberty.Platform.Gdi.TEXTMETRIC metrics;
    }

    private static int mDropShadowX = 2;
    private static int mDropShadowY = 2;
    private static DeviceTRC.WinFont[] mFont = Arrays.New<DeviceTRC.WinFont>(256);
    private nint dc;
    private global::Liberty.Platform.Interop.Rect clip;
}
