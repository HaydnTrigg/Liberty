using System;
using Liberty.Platform.Interop;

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
            if (!name.StartsWith("\\\\", StringComparison.Ordinal) && !(name.Length > 1 && name[1] == ':'))
            {
                path = ImageRoot + name;
                file = path;
            }

            Bitmap = Gdi.LoadBitmapFile(file);
            if (Bitmap == 0)
            {
                Log.Notice($"Failed to load image from \"{file}\"");
                return;
            }

            nint screen = Gdi.GetDC(0);
            DeviceContext = Gdi.CreateCompatibleDC(screen);
            if (DeviceContext != 0)
            {
                Gdi.DibSection section;
                Gdi.GetObject(Bitmap, out section);
                Width = (float)section.dsBm.bmWidth;
                Height = (float)section.dsBm.bmHeight;
                ReplacedObject = Gdi.SelectObject(DeviceContext, Bitmap);
            }
            Gdi.ReleaseDC(0, screen);
        }

        protected override void Destruct()
        {
            if (DeviceContext != 0)
            {
                Gdi.SelectObject(DeviceContext, ReplacedObject);
                Gdi.DeleteDC(DeviceContext);
                DeviceContext = 0;
                ReplacedObject = 0;
            }
            if (Bitmap != 0)
            {
                Gdi.DeleteObject(Bitmap);
                Bitmap = 0;
            }
            base.Destruct();
        }
    }

    public class GdiFont
    {
        public Gdi.Logfont Logfont;
        public int Height;
        public nint Font;
        public Gdi.TextMetric Metrics;

        public void Set(TextRenderContext.FontDescription description)
        {
            Height = description.Height;
            Logfont = Gdi.Logfont.Antialiased(description.Name ?? throw new InvalidOperationException("The font has no face name."), Height,
                description.Bold, description.Italic, description.Underline);
        }
    }

    private const int DropShadowColor = 0x0A0A0A;
    private const int RegionError = 0;
    private static int s_dropShadowX = 2;
    private static int s_dropShadowY = 2;
    private static GdiTextContext.GdiFont[] s_fonts = Arrays.New<GdiTextContext.GdiFont>(256);
    private nint _deviceContext;
    private Rect _clip;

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
            _old = Gdi.SelectObject(deviceContext, font);
        }

        protected virtual void Destruct()
        {
            Gdi.SelectObject(_deviceContext, _old);
        }

        public void Delete() => Destruct();

        private nint _deviceContext;
        private nint _old;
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
                Gdi.DeleteObject(font.Font);
                font.Font = 0;
            }
            font.Logfont.lfHeight = FloatToInt(font.Height * scale);
            font.Font = Gdi.CreateFontIndirect(in font.Logfont);
            if (font.Font != 0)
            {
                nint measure = Gdi.CreateCompatibleDC(0);
                nint old = Gdi.SelectObject(measure, font.Font);
                Gdi.GetTextMetrics(measure, out font.Metrics);
                Gdi.SelectObject(measure, old);
                Gdi.DeleteDC(measure);
            }
            else
            {
                Log.Notice("Failed to create font.");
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
                Gdi.DeleteObject(font.Font);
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
            Gdi.Size extent;
            if (Gdi.GetTextExtentPoint32(_deviceContext, text, length, out extent))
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
            if (!Gdi.GetTextExtentExPoint(_deviceContext, text, length, width, out fit))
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
                Gdi.SetTextAlign(_deviceContext, Gdi.TextAlign.TopLeft);
                Gdi.SetBkColor(_deviceContext, 0);
                Gdi.SetBkMode(_deviceContext, Gdi.BackgroundMode.Transparent);
                Gdi.SetTextColor(_deviceContext, DropShadowColor);
                Gdi.ExtTextOut(_deviceContext, PositionX + OriginX + s_dropShadowX, PositionY + OriginY + s_dropShadowY, Gdi.TextOutOptions.Opaque, text, length);
                Gdi.SetTextColor(_deviceContext, CurrentAttributes.Color);
                Gdi.ExtTextOut(_deviceContext, PositionX + OriginX, PositionY + OriginY, Gdi.TextOutOptions.Opaque, text, length);
            }

            Gdi.Size extent;
            Gdi.GetTextExtentPoint32(_deviceContext, text, length, out extent);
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
            Gdi.StretchBlt(_deviceContext, OriginX + PositionX, OriginY + PositionY, FloatToInt(RichTextLayout.s_imageScale * image.Width),
                FloatToInt(RichTextLayout.s_imageScale * image.Height), ((BitmapImage)image).DeviceContext, 0, 0,
                FloatToInt(image.Width), FloatToInt(image.Height), Gdi.RasterOperation.SourceCopy);
        }
        PositionX = FloatToInt(PositionX + RichTextLayout.s_imageScale * image.Width);
    }

    public override void SetClipRectangle(in Rect rectangle)
    {
        if (_deviceContext != 0)
        {
            if (rectangle.Bottom != rectangle.Top && rectangle.Left != rectangle.Right)
            {
                Rect box = rectangle;
                box.Left += OriginX;
                box.Right += OriginX;
                box.Top += OriginY;
                box.Bottom += OriginY;
                nint region = Gdi.CreateRectRgnIndirect(in box);
                if (region != 0)
                {
                    if (Gdi.SelectClipRgn(_deviceContext, region) == RegionError)
                    {
                        Log.Notice("Failed to select clipping region into DC");
                    }
                    Gdi.DeleteObject(region);
                }
            }
            else
            {
                Gdi.SelectClipRgn(_deviceContext, 0);
            }
        }
        _clip = rectangle;
    }

    public override void GetClipRectangle(ref Rect rectangle)
    {
        if (_deviceContext != 0)
        {
            nint region = Gdi.CreateRectRgn(0, 0, 10, 10);
            int result = Gdi.GetClipRgn(_deviceContext, region);
            if (result == 0)
            {
                _clip = default;
            }
            else if (result != -1)
            {
                Rect box;
                Gdi.GetRgnBox(region, out box);
                box.Left += -OriginX;
                box.Right += -OriginX;
                box.Top += -OriginY;
                box.Bottom += -OriginY;
                _clip = box;
            }
            Gdi.DeleteObject(region);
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
