using System;

namespace Liberty.Game.Common;

public class GdiTextContext : TextRenderContext
{
    private const int FontStyleCount = 8;

    public class BitmapImage : TextRenderContext.Image
    {
        public nint DeviceContext;
        public nint Bitmap;
        public nint ReplacedObject;
        public static string ImageRoot = "";

        public BitmapImage(string? name)
        {
            Width = 0.0f;
            Height = 0.0f;
            if (name == null)
            {
                return;
            }

            string path;
            string file = name;
            if (!name.StartsWith("\\\\", global::System.StringComparison.Ordinal) && !(name.Length > 1 && name[1] == ':'))
            {
                path = ImageRoot + name;
                file = path;
            }

            Bitmap = global::Liberty.Platform.Interop.Gdi.LoadImage(0, file, ImageBitmap, 0, 0, LoadFromFile | CreateDibSection);
            if (Bitmap == 0)
            {
                GameLog.Notice($"Failed to load image from \"{file}\"");
                return;
            }

            nint screen = global::Liberty.Platform.Interop.Gdi.GetDC(0);
            DeviceContext = global::Liberty.Platform.Interop.Gdi.CreateCompatibleDC(screen);
            if (DeviceContext != 0)
            {
                global::Liberty.Platform.Interop.Gdi.DibSection section;
                global::Liberty.Platform.Interop.Gdi.GetObject(Bitmap, out section);
                Width = (float)section.dsBm.bmWidth;
                Height = (float)section.dsBm.bmHeight;
                ReplacedObject = global::Liberty.Platform.Interop.Gdi.SelectObject(DeviceContext, Bitmap);
            }
            global::Liberty.Platform.Interop.Gdi.ReleaseDC(0, screen);
        }

        protected override void Destruct()
        {
            if (DeviceContext != 0)
            {
                global::Liberty.Platform.Interop.Gdi.SelectObject(DeviceContext, ReplacedObject);
                global::Liberty.Platform.Interop.Gdi.DeleteDC(DeviceContext);
                DeviceContext = 0;
                ReplacedObject = 0;
            }
            if (Bitmap != 0)
            {
                global::Liberty.Platform.Interop.Gdi.DeleteObject(Bitmap);
                Bitmap = 0;
            }
            base.Destruct();
        }
    }

    public class GdiFont
    {
        public global::Liberty.Platform.Interop.Gdi.Logfont Logfont;
        public int Height;
        public nint Font;
        public global::Liberty.Platform.Interop.Gdi.TextMetric Metrics;

        public GdiFont()
        {
            Font = 0;
            Logfont = default;
        }

        public void Set(TextRenderContext.FontDescription description)
        {
            Height = description.Height;
            Logfont = default;
            Logfont.lfHeight = Height;
            Logfont.lfWeight = description.Bold ? FontWeightBold : FontWeightNormal;
            Logfont.lfCharSet = DefaultCharacterSet;
            Logfont.lfOutPrecision = TrueTypePrecision;
            Logfont.lfClipPrecision = DefaultClipPrecision;
            Logfont.lfQuality = AntialiasedQuality;
            Logfont.lfPitchAndFamily = DefaultPitch | AnyFontFamily;
            Logfont.LfFaceName = description.Name ?? throw new InvalidOperationException("The font has no face name.");
            Logfont.lfItalic = (byte)(description.Italic ? 1 : 0);
            Logfont.lfUnderline = (byte)(description.Underline ? 1 : 0);
            Logfont.lfStrikeOut = 0;
        }
    }

    private const int ImageBitmap = 0;
    private const int LoadFromFile = 0x0010;
    private const int CreateDibSection = 0x2000;
    private const int FontWeightNormal = 400;
    private const int FontWeightBold = 700;
    private const int DefaultCharacterSet = 1;
    private const int TrueTypePrecision = 4;
    private const int DefaultClipPrecision = 0;
    private const int AntialiasedQuality = 4;
    private const int DefaultPitch = 0;
    private const int AnyFontFamily = 0;
    private const int AlignLeft = 0;
    private const int AlignTop = 0;
    private const int TransparentBackground = 1;
    private const int DropShadowColor = 0x0A0A0A;
    private const int OpaqueText = 2;
    private const int SourceCopy = 0x00CC0020;
    private const int RegionError = 0;
    private static int s_dropShadowX = 2;
    private static int s_dropShadowY = 2;
    private static GdiTextContext.GdiFont[] s_fonts = Arrays.New<GdiTextContext.GdiFont>(256);
    private nint _deviceContext;
    private global::Liberty.Platform.Interop.Rect _clip;

    internal static readonly TextRenderContext.FontDescription[] s_fontStyles =
    [
        new() { Name = "", Height = 0, Bold = false, Italic = false, Underline = false },
        new() { Name = "", Height = 0, Bold = true, Italic = false, Underline = false },
        new() { Name = "", Height = 0, Bold = false, Italic = true, Underline = false },
        new() { Name = "", Height = 0, Bold = true, Italic = true, Underline = false },
        new() { Name = "", Height = 0, Bold = false, Italic = false, Underline = true },
        new() { Name = "", Height = 0, Bold = true, Italic = false, Underline = true },
        new() { Name = "", Height = 0, Bold = false, Italic = true, Underline = true },
        new() { Name = "", Height = 0, Bold = true, Italic = true, Underline = true },
    ];

    internal class SelectedFont
    {
        public SelectedFont(nint deviceContext, nint font)
        {
            _deviceContext = deviceContext;
            _old = global::Liberty.Platform.Interop.Gdi.SelectObject(deviceContext, font);
        }

        protected virtual void Destruct()
        {
            global::Liberty.Platform.Interop.Gdi.SelectObject(_deviceContext, _old);
        }

        public void Delete() => Destruct();

        private nint _deviceContext;
        private nint _old;
    }

    public GdiTextContext()
    {
        _deviceContext = 0;
        _clip = default;
    }

    protected override void Destruct()
    {
    }

    public void BindToDc(nint newDc)
    {
        _deviceContext = newDc;
    }

    public static void SetFont(int index, TextRenderContext.FontDescription description, float scale)
    {
        for (int styleIndex = 0; styleIndex < FontStyleCount; styleIndex++)
        {
            GdiFont font = s_fonts[index * FontStyleCount + styleIndex];
            FontDescription style = s_fontStyles[styleIndex].Clone();
            style.Name = description.Name;
            style.Height = description.Height;
            font.Set(style);
            if (font.Font != 0)
            {
                global::Liberty.Platform.Interop.Gdi.DeleteObject(font.Font);
                font.Font = 0;
            }
            font.Logfont.lfHeight = FloatToInt(font.Height * scale);
            font.Font = global::Liberty.Platform.Interop.Gdi.CreateFontIndirect(in font.Logfont);
            if (font.Font != 0)
            {
                nint measure = global::Liberty.Platform.Interop.Gdi.CreateCompatibleDC(0);
                nint old = global::Liberty.Platform.Interop.Gdi.SelectObject(measure, font.Font);
                global::Liberty.Platform.Interop.Gdi.GetTextMetrics(measure, out font.Metrics);
                global::Liberty.Platform.Interop.Gdi.SelectObject(measure, old);
                global::Liberty.Platform.Interop.Gdi.DeleteDC(measure);
            }
            else
            {
                GameLog.Notice("Failed to create font.");
            }
        }
    }

    public static void ReleaseFont(int index)
    {
        for (int styleIndex = 0; styleIndex < FontStyleCount; styleIndex++)
        {
            GdiFont font = s_fonts[index * FontStyleCount + styleIndex];
            if (font.Font != 0)
            {
                global::Liberty.Platform.Interop.Gdi.DeleteObject(font.Font);
                font.Font = 0;
            }
        }
    }

    public static void SetImageRoot(string path)
    {
        BitmapImage.ImageRoot = path;
        if (BitmapImage.ImageRoot.Length == 0 || BitmapImage.ImageRoot[BitmapImage.ImageRoot.Length - 1] != '\\')
        {
            BitmapImage.ImageRoot += '\\';
        }
    }

    public static void SetDropShadowOffset(int x, int y)
    {
        s_dropShadowX = x;
        s_dropShadowY = y;
    }

    public override int GetCellHeight()
    {
        return s_fonts[CurrentAttributes.Flags].Metrics.tmHeight;
    }

    public override void GetFontMetrics(ref int ascent, ref int descent)
    {
        ascent = s_fonts[CurrentAttributes.Flags].Metrics.tmAscent;
        descent = s_fonts[CurrentAttributes.Flags].Metrics.tmDescent;
    }

    public override void GetTextVisualSize(string? text, VisualSize size, int length)
    {
        if (text == null)
        {
            size.Ascent = 0;
            size.Descent = 0;
            return;
        }
        if (length == -1)
        {
            length = text.Length;
        }

        GdiFont font = s_fonts[CurrentAttributes.Flags];
        SelectedFont selected = new SelectedFont(_deviceContext, font.Font);
        try
        {
            global::Liberty.Platform.Interop.Gdi.Size extent;
            if (global::Liberty.Platform.Interop.Gdi.GetTextExtentPoint32(_deviceContext, text, length, out extent))
            {
                size.Height = extent.cy;
                size.Width = extent.cx;
            }
            else
            {
                size.Width = 0;
                size.Height = 0;
            }
            size.Ascent = font.Metrics.tmAscent;
            size.Descent = font.Metrics.tmDescent;
        }
        finally
        {
            selected.Delete();
        }
    }

    public override void GetTextFit(string? text, int width, ref int fit, int length)
    {
        if (text == null || length == 0)
        {
            fit = 0;
            return;
        }

        SelectedFont selected = new SelectedFont(_deviceContext, s_fonts[CurrentAttributes.Flags].Font);
        try
        {
            if (length == -1)
            {
                length = text.Length;
            }
            if (!global::Liberty.Platform.Interop.Gdi.GetTextExtentExPoint(_deviceContext, text, length, width, out fit))
            {
                fit = 0;
            }
        }
        finally
        {
            selected.Delete();
        }
    }

    public override void ExecuteText(string? text, bool render, int length)
    {
        if (text == null)
        {
            return;
        }

        SelectedFont selected = new SelectedFont(_deviceContext, s_fonts[CurrentAttributes.Flags].Font);
        try
        {
            if (length == -1)
            {
                length = text.Length;
            }
            if (render)
            {
                global::Liberty.Platform.Interop.Gdi.SetTextAlign(_deviceContext, AlignLeft | AlignTop);
                global::Liberty.Platform.Interop.Gdi.SetBkColor(_deviceContext, 0);
                global::Liberty.Platform.Interop.Gdi.SetBkMode(_deviceContext, TransparentBackground);
                global::Liberty.Platform.Interop.Gdi.SetTextColor(_deviceContext, DropShadowColor);
                global::Liberty.Platform.Interop.Gdi.ExtTextOut(_deviceContext, PositionX + OriginX + s_dropShadowX, PositionY + OriginY + s_dropShadowY, OpaqueText, text, length);
                global::Liberty.Platform.Interop.Gdi.SetTextColor(_deviceContext, CurrentAttributes.Color);
                global::Liberty.Platform.Interop.Gdi.ExtTextOut(_deviceContext, PositionX + OriginX, PositionY + OriginY, OpaqueText, text, length);
            }

            global::Liberty.Platform.Interop.Gdi.Size extent;
            global::Liberty.Platform.Interop.Gdi.GetTextExtentPoint32(_deviceContext, text, length, out extent);
            PositionX += extent.cx;
        }
        finally
        {
            selected.Delete();
        }
    }

    public override void ExecuteImage(TextRenderContext.Image image, bool render)
    {
        if (render)
        {
            global::Liberty.Platform.Interop.Gdi.StretchBlt(_deviceContext, OriginX + PositionX, OriginY + PositionY, FloatToInt(RichTextLayout.s_imageScale * image.Width),
                FloatToInt(RichTextLayout.s_imageScale * image.Height), ((BitmapImage)image).DeviceContext, 0, 0,
                FloatToInt(image.Width), FloatToInt(image.Height), SourceCopy);
        }
        PositionX = FloatToInt(PositionX + RichTextLayout.s_imageScale * image.Width);
    }

    public override void SetClipRectangle(in global::Liberty.Platform.Interop.Rect rectangle)
    {
        if (_deviceContext != 0)
        {
            if (rectangle.Bottom != rectangle.Top && rectangle.Left != rectangle.Right)
            {
                global::Liberty.Platform.Interop.Rect box = rectangle;
                box.Left += OriginX;
                box.Right += OriginX;
                box.Top += OriginY;
                box.Bottom += OriginY;
                nint region = global::Liberty.Platform.Interop.Gdi.CreateRectRgnIndirect(in box);
                if (region != 0)
                {
                    if (global::Liberty.Platform.Interop.Gdi.SelectClipRgn(_deviceContext, region) == RegionError)
                    {
                        GameLog.Notice("Failed to select clipping region into DC");
                    }
                    global::Liberty.Platform.Interop.Gdi.DeleteObject(region);
                }
            }
            else
            {
                global::Liberty.Platform.Interop.Gdi.SelectClipRgn(_deviceContext, 0);
            }
        }
        _clip = rectangle;
    }

    public override void GetClipRectangle(ref global::Liberty.Platform.Interop.Rect rectangle)
    {
        if (_deviceContext != 0)
        {
            nint region = global::Liberty.Platform.Interop.Gdi.CreateRectRgn(0, 0, 10, 10);
            int result = global::Liberty.Platform.Interop.Gdi.GetClipRgn(_deviceContext, region);
            if (result == 0)
            {
                _clip = default;
            }
            else if (result != -1)
            {
                global::Liberty.Platform.Interop.Rect box;
                global::Liberty.Platform.Interop.Gdi.GetRgnBox(region, out box);
                box.Left += -OriginX;
                box.Right += -OriginX;
                box.Top += -OriginY;
                box.Bottom += -OriginY;
                _clip = box;
            }
            global::Liberty.Platform.Interop.Gdi.DeleteObject(region);
        }
        rectangle = _clip;
    }

    public override TextRenderContext.Image? CreateImage(string? fileName)
    {
        return new BitmapImage(fileName);
    }

    public override void DestroyImage(TextRenderContext.Image? image)
    {
        image?.Delete();
    }
}
