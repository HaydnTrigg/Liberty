using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class UIScroll : WindowControl
{
    public Vector ToPlane(in Vector mouse)
    {
        Vector planePoint = mouse;
        planePoint *= Transform.Translation.Z / planePoint.Z;
        return Inverse.RotateTranslate(planePoint);
    }

    public bool OnBar(in Vector point)
    {
        return point.X >= 0.0f && point.X < Width && point.Y <= 0.0f && point.Y > -Height;
    }

    public void TellParent(ControlNotification message)
    {
        if (Parent != null)
        {
            WindowControl? control = Parent.AsControl();
            if (control != null)
                control.HandleMessage(message, AsControl(), 0);
        }
    }

    public void Notify()
    {
        if (Parent != null)
        {
            Parent.HandleCommand(WindowCommand.ScrollMoved, this, 0);
            WindowControl? control = Parent.AsControl();
            if (control != null)
            {
                control.HandleMessage(ControlNotification.ScrollChanged, this,
                    FloatToInt(ScrollPosition));
            }
        }
    }

    public bool Enabled;

    public bool UseColor;

    public Rgba Color = new();

    public float Width;

    public float Height;

    public ScrollRectangle UpArrow = new();

    public ScrollRectangle Down = new();

    public ScrollRectangle Before = new();

    public ScrollRectangle After = new();

    public ScrollRectangle Thumb = new();

    public ScrollRectangle[] Parts = [];

    public float Arrow;

    public bool Discrete;

    public ScrollArrow Repeat;

    public float RepeatDelay;

    public float Minimum;

    public float Maximum;

    public float ScrollPosition;

    public float Page;

    public float Step;

    public bool Dragging;

    public float DragOffset;

    public Transform Inverse = Transform.Identity;

    public byte[] FrameColor = new byte[4];

    public byte[] FillColor = new byte[4];

    public byte[] HotFrameColor = new byte[4];

    public byte[] HotFillColor = new byte[4];

    public Vector Origin;

    public float SavedPage;

    public bool Horizontal;

    public UIScroll()
    {
        Enabled = true;
        UseColor = false;
        Color = InterfaceColors.Gray;
        Page = 0.0f;
        Width = Height = 0.0f;
        Minimum = Maximum = ScrollPosition = Step = 0.0f;
        Arrow = 0.0f;
        Discrete = false;
        Dragging = false;
        DragOffset = 0.0f;
        Origin = new Vector(0.0f, 0.0f, 0.0f);
        SavedPage = Page;
        Horizontal = false;
        Repeat = ScrollArrow.None;
        RepeatDelay = 0.0f;

        Shapes().Initialize();

        SetColors(InterfaceColors.LightBlue, InterfaceColors.LightBlue);
        SetHotColors(InterfaceColors.LightBlue, InterfaceColors.LightBlue);

        Parts = [UpArrow, Down, Thumb];
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public void Layout()
    {
        float breadth = Horizontal ? Height : Width;
        float extent = Horizontal ? Width : Height;

        float start = breadth + Arrow;
        float end = extent - breadth - Arrow;
        float length;
        if (Discrete)
        {
            Maximum -= 1.0f;
            length = extent - breadth * 4.0f - Arrow * 2.0f;
        }
        else
        {
            length = extent - breadth * 2.0f - Arrow * 2.0f;
        }

        float thumbOffset;
        float size;
        if (Maximum != Minimum)
        {
            thumbOffset = (ScrollPosition - Minimum) * length / (Maximum - Minimum);
            size = length * Page / (Maximum - Minimum);
            if (size < 0.01f)
                size = 0.01f;
            if (Discrete)
                size = 0.0f;
            if (size + thumbOffset > length)
                thumbOffset = length - size;
        }
        else
        {
            thumbOffset = 0.0f;
            size = length;
        }

        float thumbEnd = Discrete ? breadth * 2.0f + thumbOffset + start : size + thumbOffset + start;
        if (Horizontal)
        {
            Thumb.Set(thumbOffset + start, 0.0f, thumbEnd, -Height);
            UpArrow.Set(0.0f, 0.0f, Height, -Height);
            Down.Set(Width - Height, 0.0f, Width, -Height);
            Before.Set(start, 0.0f, Thumb.Left, -Height);
            After.Set(Thumb.Right, 0.0f, end, -Height);
        }
        else
        {
            Thumb.Set(0.0f, -(thumbOffset + start), Width, -thumbEnd);
            UpArrow.Set(0.0f, 0.0f, Width, -Width);
            Down.Set(0.0f, -(Height - Width), Width, -Height);
            Before.Set(0.0f, -start, Width, Thumb.Top);
            After.Set(0.0f, Thumb.Bottom, Width, -end);
        }

        if (Discrete)
            Maximum += 1.0f;
    }

    public void Clamp()
    {
        if (Minimum > Maximum)
            Minimum = Maximum;

        float range = Maximum - Minimum;
        if (range < Page)
            Page = Discrete ? 1.0f : range;
        if (Page < 0.0f)
            Page = 0.0f;

        if (ScrollPosition < Minimum)
            ScrollPosition = Minimum;
        float last = Maximum - Page;
        if (last < ScrollPosition)
            ScrollPosition = last;
    }

    public void SetRange(float first, float last)
    {
        Minimum = first;
        Maximum = last;
        Clamp();
        Layout();
    }

    public void GetRange(ref float first, ref float last)
    {
        first = Minimum;
        last = Maximum;
    }

    public void SetScrollValue(float value)
    {
        ScrollPosition = value;
        Clamp();
        Layout();
    }

    public float GetScrollValue()
    {
        return ScrollPosition;
    }

    public void SetPage(float size)
    {
        SavedPage = Page = size;
        Clamp();
        Layout();
    }

    public void SetStep(float size)
    {
        Step = size;
        Clamp();
        Layout();
    }

    public void SetSize(float width, float height)
    {
        Width = width;
        Height = height;
        Arrow = (Height < Width ? Height : Width) * 0.2f;
        Layout();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        UIPage.ScrollParameters? description = (UIPage.ScrollParameters?)setup;

        bool result = base.Setup(parent, null);
        if (description != null)
        {
            Width = description.Width;
            Height = description.Height;
            Minimum = description.First;
            Maximum = description.Last;
            Page = description.Page;
            Step = description.Step;
            Horizontal = description.Horizontal;
            SavedPage = Page;
        }
        Arrow = (Height < Width ? Height : Width) * 0.2f;
        Layout();
        return result;
    }

    public void SetColors(in Rgba frame, in Rgba fill)
    {
        FrameColor[0] = frame.R;
        FrameColor[1] = frame.G;
        FrameColor[2] = frame.B;
        FrameColor[3] = frame.A;
        FillColor[0] = fill.R;
        FillColor[1] = fill.G;
        FillColor[2] = fill.B;
        FillColor[3] = fill.A;
    }

    public void SetHotColors(in Rgba frame, in Rgba fill)
    {
        HotFrameColor[0] = frame.R;
        HotFrameColor[1] = frame.G;
        HotFrameColor[2] = frame.B;
        HotFrameColor[3] = frame.A;
        HotFillColor[0] = fill.R;
        HotFillColor[1] = fill.G;
        HotFillColor[2] = fill.B;
        HotFillColor[3] = fill.A;
    }

    public override void MoveTo(in Vector position)
    {
        base.MoveTo(position + Offset + Origin);

        Inverse = Transform.GeneralInverse();
    }

    public override void Update()
    {
        base.Update();

        Vector point = ToPlane(WindowManager.GetMousePosition());
        foreach (ScrollRectangle part in Parts)
            part.Hot = part.Contains(point);
        if (Dragging)
            Thumb.Hot = true;
    }

    public void DrawArrow(ScrollRectangle part, bool fill, bool first)
    {
        OpenGl.BindTexture(Shapes().Arrow.GetPipelineHandle(0));
        if (fill)
        {
            SetFillColor(FillColor, HotFillColor, part.Hot);

            OpenGl.Begin(PrimitiveMode.Triangles);
            if (first)
            {
                OpenGl.TexCoord2f(1.0f, 1.0f);
                OpenGl.Vertex3f(part.Right, part.Bottom, 0.0f);
                OpenGl.TexCoord2f(0.0f, 1.0f);
                OpenGl.Vertex3f(part.Left, part.Bottom, 0.0f);
                OpenGl.TexCoord2f(1.0f, 0.0f);
                OpenGl.Vertex3f((part.Right + part.Left) * 0.5f, part.Top, 0.0f);
            }
            else
            {
                OpenGl.TexCoord2f(0.0f, 1.0f);
                OpenGl.Vertex3f(part.Left, part.Top, 0.0f);
                OpenGl.TexCoord2f(1.0f, 0.0f);
                OpenGl.Vertex3f(part.Right, part.Top, 0.0f);
                OpenGl.TexCoord2f(1.0f, 1.0f);
                OpenGl.Vertex3f((part.Right + part.Left) * 0.5f, part.Bottom, 0.0f);
            }
            OpenGl.End();
        }

        OpenGl.Color4ubv(part.Hot ? HotFrameColor : FrameColor);
    }

    public void DrawSideArrow(ScrollRectangle part, bool fill, bool first)
    {
        OpenGl.BindTexture(Shapes().Arrow.GetPipelineHandle(0));
        if (fill)
        {
            SetFillColor(FillColor, HotFillColor, part.Hot);

            OpenGl.Begin(PrimitiveMode.Triangles);
            if (first)
            {
                OpenGl.TexCoord2f(1.0f, 1.0f);
                OpenGl.Vertex3f(part.Right, part.Top, 0.0f);
                OpenGl.TexCoord2f(0.0f, 1.0f);
                OpenGl.Vertex3f(part.Right, part.Bottom, 0.0f);
                OpenGl.TexCoord2f(1.0f, 0.0f);
                OpenGl.Vertex3f(part.Left, (part.Top + part.Bottom) * 0.5f, 0.0f);
            }
            else
            {
                OpenGl.TexCoord2f(1.0f, 0.0f);
                OpenGl.Vertex3f(part.Left, part.Top, 0.0f);
                OpenGl.TexCoord2f(1.0f, 1.0f);
                OpenGl.Vertex3f(part.Left, part.Bottom, 0.0f);
                OpenGl.TexCoord2f(0.0f, 1.0f);
                OpenGl.Vertex3f(part.Right, (part.Top + part.Bottom) * 0.5f, 0.0f);
            }
            OpenGl.End();
        }

        OpenGl.Color4ubv(part.Hot ? HotFrameColor : FrameColor);
    }

    public override void Draw()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.DrawScrollBarControls))
            return;

        if (UseColor)
        {
            SetColors(Color, Color);
            SetHotColors(Color, Color);
        }
        else
        {
            SetColors(InterfaceColors.LightBlue, InterfaceColors.LightBlue);
            SetHotColors(InterfaceColors.LightBlue, InterfaceColors.LightBlue);
        }

        OpenGl.BeginFlatDraw(Transform);

        ScrollShapes shapes = Shapes();
        ScrollRectangle thumb = Thumb;
        if (Horizontal)
        {
            DrawSideArrow(Down, true, false);
            DrawSideArrow(UpArrow, true, true);

            SetFillColor(FillColor, HotFillColor, Thumb.Hot && Enabled);

            float middleLeft = thumb.Left + ThumbEnd;
            float middleRight = thumb.Right - ThumbEnd;

            OpenGl.BindTexture(shapes.Middle.GetPipelineHandle(0));
            OpenGl.Begin(PrimitiveMode.Quads);
            OpenGl.TexCoord2f(1.0f, 0.0f);
            OpenGl.Vertex3f(middleLeft, thumb.Top, 0.0f);
            OpenGl.TexCoord2f(1.0f, 1.0f);
            OpenGl.Vertex3f(middleRight, thumb.Top, 0.0f);
            OpenGl.TexCoord2f(0.0f, 1.0f);
            OpenGl.Vertex3f(middleRight, thumb.Bottom, 0.0f);
            OpenGl.TexCoord2f(0.0f, 0.0f);
            OpenGl.Vertex3f(middleLeft, thumb.Bottom, 0.0f);
            OpenGl.End();

            OpenGl.BindTexture(shapes.Ends.GetPipelineHandle(0));
            OpenGl.Begin(PrimitiveMode.Quads);
            OpenGl.TexCoord2f(1.0f, 1.0f);
            OpenGl.Vertex3f(middleLeft, thumb.Top, 0.0f);
            OpenGl.TexCoord2f(1.0f, 1.0f);
            OpenGl.Vertex3f(thumb.Left, thumb.Top, 0.0f);
            OpenGl.TexCoord2f(1.0f, 0.75f);
            OpenGl.Vertex3f(thumb.Left, thumb.Bottom, 0.0f);
            OpenGl.TexCoord2f(1.0f, 0.75f);
            OpenGl.Vertex3f(middleLeft, thumb.Bottom, 0.0f);
            OpenGl.End();

            OpenGl.BindTexture(shapes.Ends.GetPipelineHandle(0));
            OpenGl.Begin(PrimitiveMode.Quads);
            OpenGl.TexCoord2f(0.0f, 0.25f);
            OpenGl.Vertex3f(middleRight, thumb.Top, 0.0f);
            OpenGl.TexCoord2f(1.0f, 0.25f);
            OpenGl.Vertex3f(thumb.Right, thumb.Top, 0.0f);
            OpenGl.TexCoord2f(1.0f, 0.0f);
            OpenGl.Vertex3f(thumb.Right, thumb.Bottom, 0.0f);
            OpenGl.TexCoord2f(0.0f, 0.0f);
            OpenGl.Vertex3f(middleRight, thumb.Bottom, 0.0f);
            OpenGl.End();

            OpenGl.Color4ubv(FrameColor);
            OpenGl.Begin(PrimitiveMode.LineLoop);
            OpenGl.Vertex3f(Before.Left, After.Top, 0.0f);
            OpenGl.Vertex3f(After.Right, After.Top, 0.0f);
            OpenGl.Vertex3f(After.Right, After.Bottom, 0.0f);
            OpenGl.Vertex3f(Before.Left, After.Bottom, 0.0f);
            OpenGl.End();
        }
        else
        {
            DrawArrow(Down, true, false);
            DrawArrow(UpArrow, true, true);

            OpenGl.Color4ubv(FrameColor);
            OpenGl.Begin(PrimitiveMode.LineLoop);
            OpenGl.Vertex3f(After.Left, Before.Top, 0.0f);
            OpenGl.Vertex3f(After.Right, Before.Top, 0.0f);
            OpenGl.Vertex3f(After.Right, After.Bottom, 0.0f);
            OpenGl.Vertex3f(After.Left, After.Bottom, 0.0f);
            OpenGl.End();

            SetFillColor(FillColor, HotFillColor, Thumb.Hot && Enabled);

            float middleTop = thumb.Top - ThumbEnd;
            float middleBottom = thumb.Bottom + ThumbEnd;

            OpenGl.BindTexture(shapes.Middle.GetPipelineHandle(0));
            OpenGl.Begin(PrimitiveMode.Quads);
            OpenGl.TexCoord2f(0.0f, 0.0f);
            OpenGl.Vertex3f(thumb.Left, middleTop, 0.0f);
            OpenGl.TexCoord2f(1.0f, 0.0f);
            OpenGl.Vertex3f(thumb.Right, middleTop, 0.0f);
            OpenGl.TexCoord2f(1.0f, 1.0f);
            OpenGl.Vertex3f(thumb.Right, middleBottom, 0.0f);
            OpenGl.TexCoord2f(0.0f, 1.0f);
            OpenGl.Vertex3f(thumb.Left, middleBottom, 0.0f);
            OpenGl.End();

            OpenGl.BindTexture(shapes.Ends.GetPipelineHandle(0));
            OpenGl.Begin(PrimitiveMode.Quads);
            OpenGl.TexCoord2f(1.0f, 1.0f);
            OpenGl.Vertex3f(thumb.Left, middleTop, 0.0f);
            OpenGl.TexCoord2f(1.0f, 1.0f);
            OpenGl.Vertex3f(thumb.Right, middleTop, 0.0f);
            OpenGl.TexCoord2f(1.0f, 0.75f);
            OpenGl.Vertex3f(thumb.Right, thumb.Top, 0.0f);
            OpenGl.TexCoord2f(1.0f, 0.75f);
            OpenGl.Vertex3f(thumb.Left, thumb.Top, 0.0f);
            OpenGl.End();

            OpenGl.BindTexture(shapes.Ends.GetPipelineHandle(0));
            OpenGl.Begin(PrimitiveMode.Quads);
            OpenGl.TexCoord2f(0.0f, 0.25f);
            OpenGl.Vertex3f(thumb.Left, thumb.Bottom, 0.0f);
            OpenGl.TexCoord2f(1.0f, 0.25f);
            OpenGl.Vertex3f(thumb.Right, thumb.Bottom, 0.0f);
            OpenGl.TexCoord2f(1.0f, 0.0f);
            OpenGl.Vertex3f(thumb.Right, middleBottom, 0.0f);
            OpenGl.TexCoord2f(0.0f, 0.0f);
            OpenGl.Vertex3f(thumb.Left, middleBottom, 0.0f);
            OpenGl.End();
        }

        if (Repeat != ScrollArrow.None)
        {
            if (RepeatDelay < 0.0f && (Repeat == ScrollArrow.Up || Repeat == ScrollArrow.Down))
            {
                ScrollPosition += Repeat == ScrollArrow.Down ? Step : -Step;
                Clamp();
                Layout();
                Notify();
                RepeatDelay = RepeatInterval;
            }
            else
            {
                RepeatDelay -= (float)FrameTiming.GetDelta();
            }
        }
    }

    public override void OnMouseOver(in Vector mouse)
    {
        if (!Dragging || !Enabled)
            return;

        Vector point = ToPlane(mouse);

        float thumbEdge;
        float scrollValue;
        if (Horizontal)
        {
            thumbEdge = Discrete ? point.X : point.X + DragOffset;
            scrollValue = (Maximum - Minimum) * (Before.Left - thumbEdge) / (Before.Left - After.Right) + Minimum;
        }
        else
        {
            thumbEdge = Discrete ? point.Y : point.Y + DragOffset;
            scrollValue = (Maximum - Minimum) * (Before.Top - thumbEdge) / (Before.Top - After.Bottom) + Minimum;
        }
        if (Discrete)
            scrollValue = (float)FloatToInt(scrollValue);

        if (scrollValue != ScrollPosition)
        {
            SetScrollValue(scrollValue);
            Notify();
        }
    }

    public override void OnMouseLeave(in Vector mouse)
    {
        Repeat = ScrollArrow.None;
    }

    public override bool OnMouseButton(WindowEvent mouseEvent)
    {
        if (!Enabled || mouseEvent.Key != KeyMap.KeyButton0)
            return false;

        bool handled = false;
        Vector point = ToPlane(WindowManager.GetMousePosition());

        Repeat = ScrollArrow.None;
        if (!IsClick(mouseEvent))
            TellParent(ControlNotification.ReleasedOutside);

        if (OnBar(point))
        {
            if (Thumb.Contains(point))
            {
                if (IsClick(mouseEvent))
                {
                    Dragging = true;
                    DragOffset = Horizontal ? Thumb.Left - point.X : Thumb.Top - point.Y;
                    if (WindowManager.GetCapture() != this)
                        WindowManager.SetCapture(this);
                }
            }
            else if (IsClick(mouseEvent))
            {
                bool hit = true;
                float scrollValue = 0.0f;
                if (UpArrow.Contains(point))
                {
                    Repeat = ScrollArrow.Up;
                    RepeatDelay = FirstRepeatDelay;
                    scrollValue = ScrollPosition - Step;
                }
                else if (Down.Contains(point))
                {
                    Repeat = ScrollArrow.Down;
                    RepeatDelay = FirstRepeatDelay;
                    scrollValue = ScrollPosition + Step;
                }
                else if (Before.Contains(point))
                {
                    if (Discrete)
                    {
                        scrollValue = (float)FloatToInt(ScrollPosition - (Maximum - Minimum) * 0.1f);
                        if (scrollValue == ScrollPosition)
                            scrollValue = ScrollPosition - 1.0f;
                    }
                    else
                    {
                        scrollValue = ScrollPosition - Page;
                    }
                }
                else if (After.Contains(point))
                {
                    if (Discrete)
                    {
                        scrollValue = (float)FloatToInt(ScrollPosition + (Maximum - Minimum) * 0.1f);
                        if (scrollValue == ScrollPosition)
                            scrollValue = ScrollPosition + 1.0f;
                    }
                    else
                    {
                        scrollValue = ScrollPosition + Page;
                    }
                }
                else
                {
                    hit = false;
                }

                if (hit)
                {
                    SetScrollValue(scrollValue);
                    Notify();
                }
            }
            handled = true;
        }

        if (!IsClick(mouseEvent) && Dragging)
        {
            Dragging = false;
            if (WindowManager.GetCapture() == this)
                WindowManager.ReleaseCapture(this);
            handled = true;
        }

        if (!handled)
            return base.OnMouseButton(mouseEvent);
        return true;
    }

    public override bool HitTest(in Vector mouse)
    {
        if (!OnBar(ToPlane(mouse)))
            return false;

        TellParent(ControlNotification.MouseOver);
        return true;
    }

    public void SetOrigin(in Vector position)
    {
        Vector old = Origin;
        Origin = position;
        base.MoveTo(Transform.Translation - old + Origin);
    }

    public override void SetModelOffset(Vector offset)
    {
        SetOrigin(offset);
        Inverse = Transform.GeneralInverse();
    }

    public override void SetScrollRange(int first, int last)
    {
        Page = SavedPage;
        if (last - first < Page)
        {
            Hide();
        }
        else
        {
            Show();
            last = FloatToInt(last + 1.0f);
        }
        SetRange((float)first, (float)last);
    }

    public override void SetScrollPosition(int position)
    {
        SetScrollValue((float)position);
    }

    public override int GetScrollPosition()
    {
        return FloatToInt(GetScrollValue());
    }

    public void SetHorizontal(bool value)
    {
        Horizontal = value;
    }

    public static void FreeShapes()
    {
        ScrollShapes shapes = Shapes();
        if (shapes.Loaded)
            shapes.Unload();
    }

    public static void WriteCensus(CensusWriter census)
    {
        ScrollShapes shapes = Shapes();
        shapes.Initialize();
        census.Section("client.scroll");
        ClientCensus.WriteShapeMap(census, "scroll.shape", shapes);
    }

    internal const float FirstRepeatDelay = 0.3f;

    internal static ScrollShapes? s_shapes;

    internal const float RepeatInterval = 0.1f;

    internal const float ThumbEnd = 0.002f;

    public class ScrollShapes : ShapeMap
    {
        public void Initialize()
        {
            if (Loaded)
                return;
            Loaded = true;
            Load("Interface\\UI\\UITextures.ini", global::Liberty.Files.FileSystems.DataFolder.Files);
            Arrow = FindShape("HUD_sliderarrow");
            Ends = FindShape("HUD_slidertextopbottom");
            Middle = FindShape("HUD_slidertexmid");
        }

        public bool Loaded = false;

        [AllowNull]
        public Shape Arrow { get => field ?? throw new InvalidOperationException("The scroll bar has no arrow shape."); private set; }


        [AllowNull]
        public Shape Ends { get => field ?? throw new InvalidOperationException("The scroll bar has no ends shape."); private set; }


        [AllowNull]
        public Shape Middle { get => field ?? throw new InvalidOperationException("The scroll bar has no middle shape."); private set; }

    }

    internal static ScrollShapes Shapes()
    {
        s_shapes ??= new ScrollShapes();
        return s_shapes;
    }

    internal static bool IsClick(WindowEvent mouseEvent)
    {
        return mouseEvent.Type == WindowEventType.Pressed || mouseEvent.Type == WindowEventType.DoubleClicked;
    }

    internal static void SetFillColor(global::System.ReadOnlySpan<byte> fill, global::System.ReadOnlySpan<byte> hotFill, bool hot)
    {
        if (hot)
        {
            Rgba blink = InterfaceColors.Blink(new Rgba(hotFill[0], hotFill[1], hotFill[2], hotFill[3]));
            global::System.Span<byte> blinkBytes = stackalloc byte[] { blink.R, blink.G, blink.B, blink.A };
            OpenGl.Color4ubv(blinkBytes);
        }
        else
        {
            OpenGl.Color4ubv(fill);
        }
    }
}
