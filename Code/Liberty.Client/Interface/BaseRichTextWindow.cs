using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class BaseRichTextWindow : WindowControl
{
    public virtual void LayoutLines()
    {
    }

    public float GetWidth()
    {
        return Width;
    }

    public void SetOrigin(int vertical, int horizontal)
    {
        TextContext.SetOriginY(vertical);
        TextContext.SetOriginX(horizontal);
    }

    public float Width;

    public float Height;

    public float Left;

    public float Top;

    public float Right;

    public float Bottom;

    public global::Liberty.Platform.Interop.Rect ScreenRectangle;

    public int PixelWidth;

    public int PixelHeight;

    public int ScrollX;

    public int ScrollY;

    public RenderDisplayList Lines = new();

    public int TextHeight;

    public GdiTextContext TextContext = new();

    public RichTextDeviceContext TextBitmap = new();

    public int Pitch;

    public global::Liberty.Client.Images.UpdatableBigImageBase? Image;

    public UIScroll? VerticalScrollBar;

    public float ScrollSize;

    public float Margin;

    public bool DirtyLayout;

    public bool DirtyImage;

    public bool Outline;

    public byte[] OutlineColor = new byte[4];

    public bool AutoScrollBar;

    public int VerticalAlign;

    public ToolTipInfo Tip = new();

    public bool HasTip;

    public bool NoHit;

    public bool Frozen;

    public bool FollowEnd;

    public Vector TextOffset;

    public const int AlignScroll = 0;

    public const int AlignTop = 1;

    public const int AlignCenter = 2;

    public const int AlignBottom = 3;

    public BaseRichTextWindow()
    {
        Outline = false;
        Frozen = false;
        s_defaultOutlineColor.CopyTo(OutlineColor, 0);
        ScrollX = ScrollY = 0;
        SetOrigin(0, 0);
        VerticalScrollBar = null;
        AutoScrollBar = false;
        ScrollSize = 0.02f;
        Margin = 0.002f;
        TextHeight = 0;
        Pitch = 0;
        VerticalAlign = AlignScroll;
        NoHit = false;
        HasTip = false;
        Tip.Clear();
        Tip.Id = ToolTipObjectId(this);
        Tip.TextId = 0;
        SetFollowEnd(false);
        Width = Height = 0.0f;
        Left = Top = Right = Bottom = 0.0f;
        ScreenRectangle.Left = ScreenRectangle.Right = ScreenRectangle.Top = ScreenRectangle.Bottom = PixelWidth = PixelHeight = 0;
        TextOffset = default;
        DirtyLayout = DirtyImage = false;
        Invalidate(true, true);
    }

    protected override void Destruct()
    {
        Tip.Delete();
        Image = null;
        TextBitmap.Delete();
        TextContext.Delete();
        Lines.Delete();
        base.Destruct();
    }

    public void SetOutline(bool value)
    {
        Outline = value;
    }

    public void SetOutlineColor(in Rgba color)
    {
        OutlineColor[0] = color.R;
        OutlineColor[1] = color.G;
        OutlineColor[2] = color.B;
        OutlineColor[3] = color.A;
    }

    public void SetNoHit(bool value)
    {
        NoHit = value;
    }

    public void SetHasTip(bool value)
    {
        HasTip = value;
    }

    public virtual ToolTipInfo? GetToolTip()
    {
        return Tip;
    }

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
            if (VerticalScrollBar != null)
            {
                VerticalScrollBar.SetScrollValue((float)ScrollY);
            }
        }
    }

    public void GetScroll(ref int scrollX, ref int scrollY)
    {
        scrollX = ScrollX;
        switch (VerticalAlign)
        {
            case AlignScroll:
                scrollY = ScrollY;
                break;
            case AlignTop:
                scrollY = 0;
                break;
            case AlignCenter:
                scrollY = -((PixelHeight - TextHeight) / 2);
                break;
            case AlignBottom:
                scrollY = TextHeight - PixelHeight;
                break;
            default:
                scrollY = 0;
                break;
        }
    }

    public void SetAutoScrollBar(bool value)
    {
        AutoScrollBar = value;
        Invalidate(true, true);
    }

    public void ScrollToEnd()
    {
        SetScroll(ScrollX, TextHeight > PixelHeight ? TextHeight - PixelHeight : 0);
    }

    public void ScrollToStart()
    {
        SetScroll(ScrollX, 0);
    }

    public void SetFollowEnd(bool value)
    {
        FollowEnd = value;
    }

    public void SetVerticalAlign(int value)
    {
        VerticalAlign = value;
        Invalidate(true, false);
    }

    public void SetFrozen(bool value)
    {
        Frozen = value;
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
                if (VerticalScrollBar != null)
                {
                    VerticalScrollBar.SetScrollValue((float)ScrollY);
                }
            }
        }
        else if (VerticalScrollBar != null)
        {
            VerticalScrollBar.Delete();
            VerticalScrollBar = null;
        }
    }

    public float GetMargin()
    {
        return Margin;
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
        global::Liberty.Rendering.PipelineExtensions.GetProjection(RenderHost.Pipeline, out Matrix4 projection);

        Vector corner = Transform.RotateTranslate(new Vector(0.0f, 0.0f, 0.0f));
        Vector4 projectedCorner = projection * new Vector4(corner.X, corner.Y, corner.Z, 1.0f);
        if (projectedCorner.W == 0.0f)
        {
            return;
        }
        projectedCorner *= 1.0f / projectedCorner.W;

        Vector oppositeCorner = Transform.RotateTranslate(new Vector(Width, -Height, 0.0f));
        Vector4 projectedOppositeCorner = projection * new Vector4(oppositeCorner.X, oppositeCorner.Y, oppositeCorner.Z, 1.0f);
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
        if (bitmapHeight > 0 && bitmapWidth > 0 && (TextBitmap.GetHeight() != bitmapHeight || TextBitmap.GetWidth() != bitmapWidth))
        {
            TextBitmap.Release();
            TextBitmap.Create(bitmapWidth, bitmapHeight);
            DirtyImage = true;
            Pitch = TextBitmap.GetWidth() * sizeof(ushort);
            if ((Pitch & 3) != 0)
            {
                Pitch = Pitch - (Pitch & 3) + 4;
            }

            byte[] pixels = new byte[Pitch * TextBitmap.GetHeight()];
            PixelFormatId sourceFormat = new(16, 5, 5, 5, 1);
            PixelFormatId textureFormat = new(16, 5, 5, 5, 1);
            global::Liberty.Client.Images.BigImageDescription imageDescription = new(RenderHost.Pipeline, RenderHost.Textures, ref textureFormat.Format, pixels, ref sourceFormat.Format, TextBitmap.GetWidth(),
                TextBitmap.GetHeight(), Pitch, QuadCache.DrawImage);
            global::Liberty.Client.Images.BigImage? instance = global::Liberty.Client.Images.BigImage.Create(imageDescription);
            if (instance != null)
            {
                if ((Image = instance) == null)
                {
                    GameLog.Error("Failed to use the BigImage instance.");
                }
            }
            else
            {
                GameLog.Error("Failed to create BigImage instance.");
            }
        }
        if (oldWidth != PixelWidth || oldHeight != PixelHeight)
        {
            Invalidate(true, true);
        }
        TextContext.BindToDc(TextBitmap.GetDeviceContext());
    }

    public GdiTextContext GetContext()
    {
        return TextContext;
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
        if (TextBitmap.GetDeviceContext() == 0 || !DirtyLayout)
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
        if (VerticalScrollBar != null)
        {
            VerticalScrollBar.SetRange(0.0f, (float)(TextHeight > PixelHeight ? TextHeight : PixelHeight));
        }
        if (FollowEnd && (float)(TextHeight - PixelHeight) - ScrollY <= 60.0f)
        {
            ScrollToEnd();
        }
        DirtyLayout = false;
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        bool result = base.Setup(parent, 0);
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
            global::Liberty.Platform.Interop.Gdi.SelectClipRgn(TextBitmap.GetDeviceContext(), 0);
            global::Liberty.Platform.Interop.Rect all = default;
            all.Top = 0;
            all.Bottom = TextBitmap.GetHeight();
            all.Left = 0;
            all.Right = TextBitmap.GetWidth();
            nint brush = global::Liberty.Platform.Interop.Gdi.CreateSolidBrush(0x000000);
            global::Liberty.Platform.Interop.Gdi.FillRect(TextBitmap.GetDeviceContext(), in all, brush);
            if (brush != 0)
            {
                global::Liberty.Platform.Interop.Gdi.DeleteObject(brush);
            }

            if (VerticalScrollBar != null)
            {
                VerticalScrollBar.SetPage((float)PixelHeight);
                VerticalScrollBar.SetStep((float)(PixelHeight / 10));
            }
            Layout();
            switch (VerticalAlign)
            {
                case AlignBottom:
                    SetOrigin(PixelHeight - TextHeight, -ScrollX);
                    break;
                case AlignCenter:
                    SetOrigin((PixelHeight - TextHeight) / 2, -ScrollX);
                    break;
                case AlignTop:
                    SetOrigin(0, -ScrollX);
                    break;
            }
            TextContext.ResetToDefault();
            TextContext.SetPositionY(0);
            TextContext.SetPositionX(0);
            Lines.Execute(TextContext, true);

            int rows = TextBitmap.GetHeight();
            int size = rows * Pitch;
            byte[] pixels = new byte[size];
            global::Liberty.Platform.Interop.Gdi.BitmapInfo bitmapInfo = default;
            bitmapInfo.bmiHeader.biSize = (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<global::Liberty.Platform.Interop.Gdi.BitmapInfoHeader>();
            bitmapInfo.bmiHeader.biWidth = TextBitmap.GetWidth();
            bitmapInfo.bmiHeader.biHeight = -rows;
            bitmapInfo.bmiHeader.biPlanes = 1;
            bitmapInfo.bmiHeader.biBitCount = 16;
            bitmapInfo.bmiHeader.biCompression = 0;
            bitmapInfo.bmiHeader.biSizeImage = (uint)size;
            global::Liberty.Platform.Interop.Gdi.SelectObject(TextBitmap.DeviceContext, TextBitmap.PreviousObject);
            int copied = global::Liberty.Platform.Interop.Gdi.GetDibBits(TextBitmap.DeviceContext, TextBitmap.Bitmap, 0, (uint)rows, pixels, ref bitmapInfo, 0);
            global::Liberty.Platform.Interop.Gdi.SelectObject(TextBitmap.DeviceContext, TextBitmap.Bitmap);
            if (copied != 0)
            {
                for (int rowIndex = 0; rowIndex < rows; rowIndex++)
                {
                    global::System.Span<ushort> row = global::System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(global::System.MemoryExtensions.AsSpan(pixels, rowIndex * Pitch));
                    for (int columnIndex = 0; columnIndex < TextBitmap.GetWidth(); columnIndex++)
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
                PixelFormatId format = new(16, 5, 5, 5, 1);
                if (Image.UpdateTextures(pixels, format.Format, (uint)TextBitmap.GetWidth(), (uint)TextBitmap.GetHeight(), Pitch) == global::Liberty.Files.FileSystems.GeneralResult.Ok)
                {
                    DirtyImage = false;
                }
                else
                {
                    GameLog.Error("Failed to set BigImage from a buffer.");
                }
            }
        }

        DrawModel();
        if (Image != null)
        {
            Vector white = new(1.0f, 1.0f, 1.0f);
            Image.SetAlpha(1.0f);
            Image.SetColor(ref white);

            global::Liberty.Platform.Interop.Rect destination = default;
            destination.Top = ScreenRectangle.Top;
            destination.Left = ScreenRectangle.Left;
            destination.Bottom = ScreenRectangle.Bottom + 1;
            destination.Right = ScreenRectangle.Right + 1;
            global::Liberty.Platform.Interop.Rect source = default;
            source.Top = 0;
            source.Left = 0;
            source.Bottom = ScreenRectangle.Bottom - ScreenRectangle.Top + 1;
            source.Right = ScreenRectangle.Right - ScreenRectangle.Left + 1;
            Image.RenderRects(source, destination);

            if (Outline)
            {
                OpenGl.Disable(OpenGl.DepthTest);
                OpenGl.Disable(OpenGl.CullFace);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 0u);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
                OpenGl.WorldTransform(null, Transform);
                OpenGl.Color4ubv(OutlineColor);
                OpenGl.Disable(OpenGl.Texture2D);
                OpenGl.Begin(OpenGl.LineLoop);
                OpenGl.Vertex3f(0.0f, 0.0f, 0.0f);
                OpenGl.Vertex3f(GetWidth(), 0.0f, 0.0f);
                OpenGl.Vertex3f(GetWidth(), -Height, 0.0f);
                OpenGl.Vertex3f(0.0f, -Height, 0.0f);
                OpenGl.End();
                OpenGl.Enable(OpenGl.DepthTest);
                OpenGl.DepthMask(1);
            }
        }
        DrawOwn();
    }

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command == ControlNotification.ScrollMoved)
        {
            UIScroll? scroll = sender as UIScroll;
            if (scroll == VerticalScrollBar)
            {
                int scrollX = 0;
                int scrollY = 0;
                GetScroll(ref scrollX, ref scrollY);
                scrollY = FloatToInt(scroll.GetScrollValue());
                SetScroll(scrollX, scrollY);
                return true;
            }
        }
        return base.HandleCommand(command, sender, value);
    }

    public override void MoveTo(in Vector position)
    {
        base.MoveTo(TextOffset + position);
    }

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

    public override void SetModelOffset(Vector offset)
    {
        SetPosition(offset);
    }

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

    internal static void RequestToolTip(BaseRichTextWindow? window)
    {
        if (window.HasTip)
        {
            ToolTipInfo? toolTip = window.GetToolTip();
            if (toolTip != null && window.HitTest(WindowManager.GetMousePosition()))
            {
                Liberty.Client.Screens.ToolTip.RequestTip(toolTip);
            }
        }
    }
}
