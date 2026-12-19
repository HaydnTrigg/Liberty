using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Client.Common;
using Liberty.Client.Images;
using Liberty.Client.Screens;
using Liberty.Files.FileSystems;
using Liberty.Graphics;
using Liberty.Platform.Interop;
using Liberty.Rendering;

namespace Liberty.Client.Interface;

public class BaseRichTextWindow : WindowControl
{
    public virtual void LayoutLines()
    {
    }

    public void SetOrigin(int vertical, int horizontal)
    {
        TextContext.OriginY = vertical;
        TextContext.OriginX = horizontal;
    }

    public float Width;

    public float Height;

    public float Left;

    public float Top;

    public float Right;

    public float Bottom;

    public Rect ScreenRectangle;

    public int PixelWidth;

    public int PixelHeight;

    public int ScrollX;

    public int ScrollY;

    public readonly RenderDisplayList Lines = new();

    public int TextHeight;

    public readonly GdiTextContext TextContext = new();

    public readonly RichTextDeviceContext TextBitmap = new();

    public int Pitch;

    public UpdatableBigImageBase? Image;

    public UIScroll? VerticalScrollBar;

    public float ScrollSize;

    public float Margin;

    public bool DirtyLayout;

    public bool DirtyImage;

    public bool Outline;

    public readonly byte[] OutlineColor = new byte[4];

    public bool AutoScrollBar;

    public RichTextAlignment VerticalAlign;

    public readonly ToolTipInfo Tip = new();

    public bool HasTip;

    public bool NoHit;

    public bool Frozen;

    public bool FollowEnd;

    public Vector TextOffset;

    public BaseRichTextWindow()
    {
        s_defaultOutlineColor.CopyTo(OutlineColor, 0);
        ScrollX = ScrollY = 0;
        SetOrigin(0, 0);
        VerticalScrollBar = null;
        AutoScrollBar = false;
        ScrollSize = 0.02f;
        Margin = 0.002f;
        TextHeight = 0;
        Pitch = 0;
        VerticalAlign = RichTextAlignment.Scroll;
        NoHit = false;
        HasTip = false;
        Tip.Clear();
        Tip.Id = ToolTipObjectId(this);
        Tip.TextId = StringId.None;
        FollowEnd = false;
        Width = Height = 0.0f;
        Left = Top = Right = Bottom = 0.0f;
        ScreenRectangle.Left = ScreenRectangle.Right = ScreenRectangle.Top = ScreenRectangle.Bottom = PixelWidth = PixelHeight = 0;
        TextOffset = default;
        DirtyLayout = DirtyImage = false;
        Invalidate(true, true);
    }

    public override void Delete()
    {
        Tip.Delete();
        Image = null;
        TextBitmap.Delete();
        TextContext.Delete();
        Lines.Delete();
        base.Delete();
    }

    public void SetOutlineColor(in Rgba color)
    {
        OutlineColor[0] = color.R;
        OutlineColor[1] = color.G;
        OutlineColor[2] = color.B;
        OutlineColor[3] = color.A;
    }

    public virtual ToolTipInfo? GetToolTip() => Tip;

    public void SetScroll(int scrollX, int scrollY)
    {
        bool changed = false;
        if (scrollX != ScrollX && scrollX >= 0)
        {
            ScrollX = scrollX;
            changed = true;
        }
        if (scrollY != ScrollY && scrollY >= 0)
        {
            ScrollY = scrollY;
            changed = true;
        }
        if (changed)
        {
            SetOrigin(-ScrollY, -ScrollX);
            Invalidate(true, false);
            VerticalScrollBar?.SetScrollValue((float)ScrollY);
        }
    }

    public void GetScroll(ref int scrollX, ref int scrollY)
    {
        scrollX = ScrollX;
        scrollY = VerticalAlign switch
        {
            RichTextAlignment.Scroll => ScrollY,
            RichTextAlignment.Top => 0,
            RichTextAlignment.Center => -((PixelHeight - TextHeight) / 2),
            RichTextAlignment.Bottom => TextHeight - PixelHeight,
            _ => 0,
        };
    }

    public void SetAutoScrollBar(bool value)
    {
        AutoScrollBar = value;
        Invalidate(true, true);
    }

    public void ScrollToEnd() => SetScroll(ScrollX, TextHeight > PixelHeight ? TextHeight - PixelHeight : 0);

    public void ScrollToStart() => SetScroll(ScrollX, 0);

    public void SetVerticalAlign(RichTextAlignment value)
    {
        VerticalAlign = value;
        Invalidate(true, false);
    }

    public UIScroll? CreateScrollBar()
    {
        UIPage.ScrollParameters scrollParameters = new();
        scrollParameters.Height = Height;
        scrollParameters.Width = ScrollSize;
        scrollParameters.First = 0.0f;
        scrollParameters.Last = (float)(TextHeight < PixelHeight ? PixelHeight : TextHeight);
        scrollParameters.Step = (float)(PixelHeight / 10);
        scrollParameters.Page = (float)PixelHeight;
        scrollParameters.Horizontal = false;

        UIScroll? scroll = (UIScroll?)WindowManager.CreateWindow($"ScrollV_{(s_scrollBarCount++)}", "UIScroll",
            this, scrollParameters);
        if (scroll != null)
        {
            scroll.SetOffset(Transform.Orientation * new Vector(Margin + Width, 0.0f, 0.0f));
            scroll.Place(Transform);
        }
        return scroll;
    }

    public void ShowScrollBar(bool value)
    {
        if (value)
        {
            if (VerticalScrollBar == null)
            {
                VerticalScrollBar = CreateScrollBar();
                VerticalScrollBar?.SetScrollValue((float)ScrollY);
            }
        }
        else if (VerticalScrollBar != null)
        {
            VerticalScrollBar.Delete();
            VerticalScrollBar = null;
        }
    }

    public void SetPosition(in Vector position)
    {
        Vector old = TextOffset;
        TextOffset = position;
        base.MoveTo(Transform.Translation - old + TextOffset);
    }

    public void SetSize(float width, float height)
    {
        this.Width = width;
        this.Height = height;
        if (VerticalScrollBar != null)
        {
            VerticalScrollBar.SetSize(ScrollSize, height);
            Transform rightEdge = Transform.Identity;
            rightEdge.Translation = new Vector(this.Width, 0.0f, 0.0f);
            VerticalScrollBar.Place(Transform * rightEdge);
        }
    }

    public void UpdateScreenRectangle()
    {
        RenderHost.Pipeline.GetViewport(out int viewportX, out int viewportY, out int viewportWidth, out int viewportHeight);

        Vector corner = Transform.RotateTranslate(new Vector(0.0f, 0.0f, 0.0f));
        global::System.Numerics.Vector4 projectedCorner = PipelineExtensions.Project(RenderHost.Pipeline, corner);
        if (projectedCorner.W == 0.0f)
        {
            return;
        }
        projectedCorner *= 1.0f / projectedCorner.W;

        Vector oppositeCorner = Transform.RotateTranslate(new Vector(Width, -Height, 0.0f));
        global::System.Numerics.Vector4 projectedOppositeCorner = PipelineExtensions.Project(RenderHost.Pipeline, oppositeCorner);
        if (projectedOppositeCorner.W == 0.0f)
        {
            return;
        }
        Left = corner.X;
        Right = oppositeCorner.X;
        Top = corner.Y;
        Bottom = oppositeCorner.Y;
        projectedOppositeCorner *= 1.0f / projectedOppositeCorner.W;

        ScreenRectangle.Left = FloatToInt((1.0f - projectedCorner.X) * viewportWidth * 0.5f + viewportX);
        ScreenRectangle.Top = FloatToInt((projectedCorner.Y + 1.0f) * viewportHeight * 0.5f + viewportY);
        ScreenRectangle.Right = FloatToInt((1.0f - projectedOppositeCorner.X) * viewportWidth * 0.5f + viewportX);
        ScreenRectangle.Bottom = FloatToInt((projectedOppositeCorner.Y + 1.0f) * viewportHeight * 0.5f + viewportY);

        int oldWidth = PixelWidth;
        int oldHeight = PixelHeight;
        PixelWidth = ScreenRectangle.Right - ScreenRectangle.Left;
        PixelHeight = ScreenRectangle.Bottom - ScreenRectangle.Top;
        int bitmapWidth = PowerOfTwo(PixelWidth);
        int bitmapHeight = PowerOfTwo(PixelHeight);
        if (bitmapHeight > 0 && bitmapWidth > 0 && (TextBitmap.Height != bitmapHeight || TextBitmap.Width != bitmapWidth))
        {
            TextBitmap.Release();
            TextBitmap.Create(bitmapWidth, bitmapHeight);
            DirtyImage = true;
            Pitch = TextBitmap.Width * sizeof(ushort);
            if ((Pitch & 3) != 0)
            {
                Pitch = Pitch - (Pitch & 3) + 4;
            }

            byte[] pixels = new byte[Pitch * TextBitmap.Height];
            PixelFormat sourceFormat = PixelFormat.A1R5G5B5;
            PixelFormat textureFormat = PixelFormat.A1R5G5B5;
            BigImageDescription imageDescription = new(RenderHost.Pipeline, RenderHost.Textures, ref textureFormat, pixels, ref sourceFormat, TextBitmap.Width,
                TextBitmap.Height, Pitch, QuadCache.DrawImage);
            if (BigImage.Create(imageDescription) is { } instance)
            {
                if ((Image = instance) == null)
                {
                    Log.Error("Failed to use the BigImage instance.");
                }
            }
            else
            {
                Log.Error("Failed to create BigImage instance.");
            }
        }
        if (oldWidth != PixelWidth || oldHeight != PixelHeight)
        {
            Invalidate(true, true);
        }
        TextContext.BindToDc(TextBitmap.DeviceContext);
    }

    public void Invalidate(bool image, bool layout)
    {
        DirtyLayout = DirtyLayout || layout;
        if (DirtyLayout)
        {
            DirtyImage = true;
        }
        else
        {
            DirtyImage = DirtyImage || image;
        }
    }

    public void Layout()
    {
        if (TextBitmap.DeviceContext == 0 || !DirtyLayout)
        {
            return;
        }

        TextContext.ResetToDefault();
        TextContext.SetPositionY(0);
        TextContext.SetPositionX(0);
        Lines.Nodes.Clear();
        TextHeight = PixelHeight;
        LayoutLines();
        if (AutoScrollBar)
        {
            if (VerticalScrollBar != null)
            {
                if (TextHeight <= PixelHeight)
                {
                    ShowScrollBar(false);
                }
            }
            else if (TextHeight > PixelHeight)
            {
                ShowScrollBar(true);
            }
        }
        VerticalScrollBar?.SetRange(0.0f, (float)(TextHeight > PixelHeight ? TextHeight : PixelHeight));
        if (FollowEnd && (float)(TextHeight - PixelHeight) - ScrollY <= 60.0f)
        {
            ScrollToEnd();
        }
        DirtyLayout = false;
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        bool result = base.Setup(parent, null);
        Left = Top = Right = Bottom = 0.0f;
        ScreenRectangle.Left = ScreenRectangle.Right = ScreenRectangle.Top = ScreenRectangle.Bottom = PixelWidth = PixelHeight = 0;
        TextOffset = default;
        Invalidate(true, true);
        Width = 0.4f;
        Height = 0.3f;
        UpdateScreenRectangle();
        return result;
    }

    public override bool HitTest(in Vector mouse)
    {
        if (NoHit)
        {
            return false;
        }

        Vector planePoint = mouse * (Transform.Translation.Z / mouse.Z);
        float distanceFromLeft = planePoint.X - Transform.Translation.X;
        if (distanceFromLeft < 0.0f || distanceFromLeft > Right - Left)
        {
            return false;
        }
        float distanceFromTop = Transform.Translation.Y - planePoint.Y;
        return distanceFromTop >= 0.0f && distanceFromTop <= Top - Bottom;
    }

    public override void Draw()
    {
        if (!Visible)
        {
            return;
        }

        UpdateScreenRectangle();
        if ((DirtyImage || DirtyLayout) && PixelWidth > 0 && PixelHeight > 0)
        {
            Gdi.SelectClipRgn(TextBitmap.DeviceContext, 0);
            Rect all = default;
            all.Top = 0;
            all.Bottom = TextBitmap.Height;
            all.Left = 0;
            all.Right = TextBitmap.Width;
            nint brush = Gdi.CreateSolidBrush(0x000000);
            Gdi.FillRect(TextBitmap.DeviceContext, in all, brush);
            if (brush != 0)
            {
                Gdi.DeleteObject(brush);
            }

            if (VerticalScrollBar != null)
            {
                VerticalScrollBar.SetPage((float)PixelHeight);
                VerticalScrollBar.SetStep((float)(PixelHeight / 10));
            }
            Layout();
            switch (VerticalAlign)
            {
                case RichTextAlignment.Bottom:
                    SetOrigin(PixelHeight - TextHeight, -ScrollX);
                    break;
                case RichTextAlignment.Center:
                    SetOrigin((PixelHeight - TextHeight) / 2, -ScrollX);
                    break;
                case RichTextAlignment.Top:
                    SetOrigin(0, -ScrollX);
                    break;
            }
            TextContext.ResetToDefault();
            TextContext.SetPositionY(0);
            TextContext.SetPositionX(0);
            Lines.Execute(TextContext, true);

            int rows = TextBitmap.Height;
            int size = rows * Pitch;
            byte[] pixels = new byte[size];
            Gdi.BitmapInfo bitmapInfo = default;
            bitmapInfo.bmiHeader.biSize = (uint)Unsafe.SizeOf<Gdi.BitmapInfoHeader>();
            bitmapInfo.bmiHeader.biWidth = TextBitmap.Width;
            bitmapInfo.bmiHeader.biHeight = -rows;
            bitmapInfo.bmiHeader.biPlanes = 1;
            bitmapInfo.bmiHeader.biBitCount = 16;
            bitmapInfo.bmiHeader.biSizeImage = (uint)size;
            Gdi.SelectObject(TextBitmap.DeviceContext, TextBitmap.PreviousObject);
            int copied = Gdi.GetDibBits(TextBitmap.DeviceContext, TextBitmap.Bitmap, 0, (uint)rows, pixels, ref bitmapInfo);
            Gdi.SelectObject(TextBitmap.DeviceContext, TextBitmap.Bitmap);
            if (copied != 0)
            {
                for (int rowIndex = 0; rowIndex < rows; rowIndex++)
                {
                    Span<ushort> row = MemoryMarshal.Cast<byte, ushort>(MemoryExtensions.AsSpan(pixels, rowIndex * Pitch));
                    for (int columnIndex = 0; columnIndex < TextBitmap.Width; columnIndex++)
                    {
                        if (row[columnIndex] != 0)
                        {
                            row[columnIndex] |= 0x8000;
                        }
                    }
                }
            }

            if (!Frozen && Image != null)
            {
                if (Image.UpdateTextures(pixels, PixelFormat.A1R5G5B5, (uint)TextBitmap.Width, (uint)TextBitmap.Height, Pitch) == GeneralResult.Ok)
                {
                    DirtyImage = false;
                }
                else
                {
                    Log.Error("Failed to set BigImage from a buffer.");
                }
            }
        }

        DrawModel();
        if (Image != null)
        {
            Vector white = new(1.0f, 1.0f, 1.0f);
            Image.SetAlpha(1.0f);
            Image.SetColor(ref white);

            Rect destination = default;
            destination.Top = ScreenRectangle.Top;
            destination.Left = ScreenRectangle.Left;
            destination.Bottom = ScreenRectangle.Bottom + 1;
            destination.Right = ScreenRectangle.Right + 1;
            Rect source = default;
            source.Top = 0;
            source.Left = 0;
            source.Bottom = ScreenRectangle.Bottom - ScreenRectangle.Top + 1;
            source.Right = ScreenRectangle.Right - ScreenRectangle.Left + 1;
            Image.RenderRects(source, destination);

            if (Outline)
            {
                OpenGl.Disable(GlCapability.DepthTest);
                OpenGl.Disable(GlCapability.CullFace);
                RenderHost.Pipeline.States.ZEnable = false;
                RenderHost.Pipeline.States.ZWriteEnable = false;
                RenderHost.Pipeline.States.CullMode = CullMode.None;
                OpenGl.WorldTransform(null, Transform);
                OpenGl.Color4ubv(OutlineColor);
                OpenGl.Disable(GlCapability.Texture2D);
                OpenGl.Begin(PrimitiveMode.LineLoop);
                OpenGl.Vertex3f(0.0f, 0.0f, 0.0f);
                OpenGl.Vertex3f(Width, 0.0f, 0.0f);
                OpenGl.Vertex3f(Width, -Height, 0.0f);
                OpenGl.Vertex3f(0.0f, -Height, 0.0f);
                OpenGl.End();
                OpenGl.Enable(GlCapability.DepthTest);
                OpenGl.DepthMask(true);
            }
        }
        DrawOwn();
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.ScrollMoved)
        {
            if (sender as UIScroll == VerticalScrollBar)
            {
                int scrollX = 0;
                int scrollY = 0;
                GetScroll(ref scrollX, ref scrollY);
                scrollY = FloatToInt(Require(VerticalScrollBar).ScrollPosition);
                SetScroll(scrollX, scrollY);
                return true;
            }
        }
        return base.HandleCommand(command, sender, value);
    }

    public override void MoveTo(in Vector position) => base.MoveTo(TextOffset + position);

    public override void Update()
    {
        RequestToolTip(this);
        base.Update();
    }

    public override void UpdateDisabled()
    {
        RequestToolTip(this);
        base.UpdateDisabled();
    }

    public override void SetModelOffset(Vector offset) => SetPosition(offset);

    internal static readonly byte[] s_defaultOutlineColor = new byte[] { 0, 255, 0, 255 };

    internal static int s_scrollBarCount = 1;

    internal static int PowerOfTwo(int size)
    {
        int result = 1;
        if (size < 0)
        {
            return result;
        }
        bool exact = (size & (size - 1)) == 0;
        while (size != 0)
        {
            size >>= 1;
            result <<= 1;
        }
        return exact ? result >> 1 : result;
    }

    internal static void RequestToolTip(BaseRichTextWindow window)
    {
        if (window.HasTip)
        {
            ToolTipInfo? toolTip = window.GetToolTip();
            if (toolTip != null && window.HitTest(WindowManager.MousePosition))
            {
                Liberty.Client.Screens.ToolTip.RequestTip(toolTip);
            }
        }
    }
}
