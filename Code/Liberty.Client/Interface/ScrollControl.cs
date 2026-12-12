using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class ScrollControl : WindowControl
{
    public Object3D BackMesh = new();

    public Vector BackOffset;

    public Transform BackTransform = Transform.Identity;

    public WindowSize BackMouse = new();

    public bool BackNoMeshRender;

    public Transform BackHardpoint = Transform.Identity;

    public Object3D NextButtonMesh = new();

    public Vector NextButtonOffset;

    public Transform NextButtonTransform = Transform.Identity;

    public WindowSize NextButtonMouse = new();

    public bool NextButtonNoMeshRender;

    public Transform NextButtonHardpoint = Transform.Identity;

    public Object3D PreviousButtonMesh = new();

    public Vector PreviousButtonOffset;

    public Transform PreviousButtonTransform = Transform.Identity;

    public WindowSize PreviousButtonMouse = new();

    public bool PreviousButtonNoMeshRender;

    public Transform PreviousButtonHardpoint = Transform.Identity;

    public Object3D ThumbMesh = new();

    public Transform ThumbFirstTransform = Transform.Identity;

    public Transform ThumbLastTransform = Transform.Identity;

    public Vector ThumbFirstOffset;

    public Vector ThumbLastOffset;

    public Transform ThumbTransform = Transform.Identity;

    public WindowSize ThumbMouse = new();

    public bool ThumbNoMeshRender;

    public Transform ThumbFirstHardpoint = Transform.Identity;

    public Transform ThumbLastHardpoint = Transform.Identity;

    public int MinRange;

    public int MaxRange;

    public int PageSize;

    public int ScrollPosition;

    public int LineSize;

    public bool SliderBehavior;

    public bool ThumbVisible;

    public float RepeatTime;

    public bool Dragging;

    public bool Paging;

    public bool NextButtonPressed;

    public bool PreviousButtonPressed;

    public bool ThumbHover;

    public bool NextButtonHover;

    public bool PreviousButtonHover;

    public bool PageBack;

    public ScrollControl()
    {
        BackOffset = new Vector(0.0f, 0.0f, 0.0f);
        BackTransform = Transform.Identity;
        BackMouse = new WindowSize(0.0f, 0.0f, 0.0f);
        BackNoMeshRender = false;
        NextButtonOffset = new Vector(0.0f, 0.0f, 0.0f);
        NextButtonTransform = Transform.Identity;
        NextButtonMouse = new WindowSize(0.0f, 0.0f, 0.0f);
        NextButtonNoMeshRender = false;
        PreviousButtonOffset = new Vector(0.0f, 0.0f, 0.0f);
        PreviousButtonTransform = Transform.Identity;
        PreviousButtonMouse = new WindowSize(0.0f, 0.0f, 0.0f);
        PreviousButtonNoMeshRender = false;
        ThumbFirstTransform = Transform.Identity;
        ThumbLastTransform = Transform.Identity;
        ThumbFirstOffset = new Vector(0.0f, 0.0f, 0.0f);
        ThumbLastOffset = new Vector(0.0f, 0.0f, 0.0f);
        ThumbTransform = Transform.Identity;
        ThumbMouse = new WindowSize(0.0f, 0.0f, 0.0f);
        ThumbNoMeshRender = false;
        MinRange = 0;
        MaxRange = 0;
        PageSize = 1;
        ScrollPosition = 0;
        LineSize = 1;
        SliderBehavior = false;
        ThumbVisible = false;
        Dragging = false;
        Paging = false;
        NextButtonPressed = false;
        PreviousButtonPressed = false;
        ThumbHover = false;
        NextButtonHover = false;
        PreviousButtonHover = false;
    }

    protected override void Destruct()
    {
        BackMesh.Release();
        PreviousButtonMesh.Release();
        NextButtonMesh.Release();
        ThumbMesh.Release();
        if (Dragging || Paging || NextButtonPressed || PreviousButtonPressed)
        {
            WindowManager.ReleaseCapture(this);
        }
        ThumbMesh.Delete();
        PreviousButtonMesh.Delete();
        NextButtonMesh.Delete();
        BackMesh.Delete();
        base.Destruct();
    }

    public void UpdateThumb()
    {
        if (MinRange < MaxRange && MinRange <= ScrollPosition && MaxRange >= ScrollPosition)
        {
            ThumbVisible = true;
            ThumbTransform = ThumbFirstTransform;
            float fraction = (float)(ScrollPosition - MinRange) / (MaxRange - MinRange);
            ThumbTransform.Translation = ThumbFirstTransform.Translation +
                (ThumbLastTransform.Translation - ThumbFirstTransform.Translation) * fraction;
            PlaceModel(ThumbMesh, ThumbTransform);
        }
        else
        {
            ThumbVisible = false;
        }
    }

    public void PlaceParts()
    {
        if (Parent != null && Parent.AsControl() != null)
        {
            Vector position = Transform.Translation + Offset;
            BackTransform = BackHardpoint;
            BackTransform.Translation += BackOffset + position;
            NextButtonTransform = NextButtonHardpoint;
            NextButtonTransform.Translation += NextButtonOffset + position;
            PreviousButtonTransform = PreviousButtonHardpoint;
            PreviousButtonTransform.Translation += PreviousButtonOffset + position;
            ThumbFirstTransform = ThumbFirstHardpoint;
            ThumbFirstTransform.Translation += ThumbFirstOffset + position;
            ThumbLastTransform = ThumbLastHardpoint;
            ThumbLastTransform.Translation += ThumbLastOffset + position;
        }

        PlaceModel(BackMesh, BackTransform);
        PlaceModel(NextButtonMesh, NextButtonTransform);
        PlaceModel(PreviousButtonMesh, PreviousButtonTransform);
        UpdateThumb();
    }

    public void SetPageDirection(uint screenX, uint screenY)
    {
        Vector thumb = ThumbTransform * new Vector(0.0f, 0.0f, 0.0f);
        float along = 0.0f;
        float length = 0.0f;

        if (global::System.Math.Abs(MaxRange - ScrollPosition) < global::System.Math.Abs(MinRange - ScrollPosition))
        {
            Vector first = ThumbFirstTransform * new Vector(0.0f, 0.0f, 0.0f);
            if (MeasureAlong(first, thumb, (float)screenX, (float)screenY, ref along, ref length))
            {
                PageBack = along < length;
            }
            else
            {
                PageBack = true;
            }
        }
        else
        {
            Vector last = ThumbLastTransform * new Vector(0.0f, 0.0f, 0.0f);
            if (MeasureAlong(last, thumb, (float)screenX, (float)screenY, ref along, ref length))
            {
                PageBack = !(along < length);
            }
            else
            {
                PageBack = true;
            }
        }
    }

    public void StepBack(int step)
    {
        ScrollPosition -= step;
        if (ScrollPosition < MinRange)
        {
            ScrollPosition = MinRange;
        }
        UpdateThumb();
        Notify();
    }

    public void StepForward(int step)
    {
        ScrollPosition += step;
        if (ScrollPosition > MaxRange)
        {
            ScrollPosition = MaxRange;
        }
        UpdateThumb();
        Notify();
    }

    public void Page()
    {
        Vector thumb = ThumbTransform * new Vector(0.0f, 0.0f, 0.0f);
        Vector end = (PageBack ? ThumbFirstTransform : ThumbLastTransform) * new Vector(0.0f, 0.0f, 0.0f);
        float along = 0.0f;
        float length = 0.0f;
        if (MeasureAlong(end, thumb, (float)Mouse.Position.X, (float)Mouse.Position.Y, ref along,
            ref length) && along < length)
        {
            if (PageBack)
            {
                StepBack(PageSize);
            }
            else
            {
                StepForward(PageSize);
            }
        }
    }

    public void Drag(uint screenX, uint screenY)
    {
        Vector first = ThumbFirstTransform * new Vector(0.0f, 0.0f, 0.0f);
        Vector last = ThumbLastTransform * new Vector(0.0f, 0.0f, 0.0f);
        float along = 0.0f;
        float length = 0.0f;
        if (MeasureAlong(first, last, (float)screenX, (float)screenY, ref along, ref length))
        {
            float fraction = along / length;
            ScrollPosition = MinRange + DoubleToInt(global::System.Math.Floor(fraction * (MaxRange - MinRange) + 0.5));
            if (ScrollPosition > MaxRange)
            {
                ScrollPosition = MaxRange;
            }
            if (ScrollPosition < MinRange)
            {
                ScrollPosition = MinRange;
            }
            UpdateThumb();
            Notify();
        }
    }

    public void Notify()
    {
        NotifyParent(ControlNotification.ScrollChanged, ScrollPosition);
    }

    public void SetMesh(string? file, Object3D mesh, in Transform partTransform)
    {
        mesh.Release();
        if (file!.Length != 0)
        {
            mesh.Load(file, null, false);
        }
        PlaceModel(mesh, partTransform);
        UpdateHardpoint();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        IniFileReader? ini = (IniFileReader?)argument;

        SetupOwn(parent);

        if (ini != null)
        {
            while (ini.ReadValue())
            {
                if (ini.IsValue("back_mesh"))
                {
                    SetMesh(ini.GetValueString(), BackMesh, BackTransform);
                }
                else if (ini.IsValue("back_offset"))
                {
                    BackOffset = ini.GetVector();
                    PlaceParts();
                    MoveModel(BackMesh, BackTransform.Translation);
                }
                else if (ini.IsValue("back_hp"))
                {
                    GetParentHardpoint(ini.GetValueString(), ref BackHardpoint);
                }
                else if (ini.IsValue("back_mouse"))
                {
                    BackMouse = ini.GetVector();
                }
                else if (ini.IsValue("back_no_mesh_render"))
                {
                    BackNoMeshRender = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("nextb_mesh"))
                {
                    SetMesh(ini.GetValueString(), NextButtonMesh, NextButtonTransform);
                }
                else if (ini.IsValue("nextb_offset"))
                {
                    NextButtonOffset = ini.GetVector();
                    PlaceParts();
                    MoveModel(NextButtonMesh, NextButtonTransform.Translation);
                }
                else if (ini.IsValue("nextb_hp"))
                {
                    GetParentHardpoint(ini.GetValueString(), ref NextButtonHardpoint);
                }
                else if (ini.IsValue("nextb_mouse"))
                {
                    NextButtonMouse = ini.GetVector();
                }
                else if (ini.IsValue("nextb_no_mesh_render"))
                {
                    NextButtonNoMeshRender = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("prevb_mesh"))
                {
                    SetMesh(ini.GetValueString(), PreviousButtonMesh, PreviousButtonTransform);
                }
                else if (ini.IsValue("prevb_offset"))
                {
                    PreviousButtonOffset = ini.GetVector();
                    PlaceParts();
                    MoveModel(PreviousButtonMesh, PreviousButtonTransform.Translation);
                }
                else if (ini.IsValue("prevb_hp"))
                {
                    GetParentHardpoint(ini.GetValueString(), ref PreviousButtonHardpoint);
                }
                else if (ini.IsValue("prevb_mouse"))
                {
                    PreviousButtonMouse = ini.GetVector();
                }
                else if (ini.IsValue("prevb_no_mesh_render"))
                {
                    PreviousButtonNoMeshRender = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("thumb_mesh"))
                {
                    SetMesh(ini.GetValueString(), ThumbMesh, ThumbTransform);
                }
                else if (ini.IsValue("thumb_offset0"))
                {
                    ThumbFirstOffset = ini.GetVector();
                    PlaceParts();
                    MoveModel(ThumbMesh, ThumbTransform.Translation);
                }
                else if (ini.IsValue("thumb_offset1"))
                {
                    ThumbLastOffset = ini.GetVector();
                    PlaceParts();
                    MoveModel(ThumbMesh, ThumbTransform.Translation);
                }
                else if (ini.IsValue("thumb_hp0"))
                {
                    GetParentHardpoint(ini.GetValueString(), ref ThumbFirstHardpoint);
                }
                else if (ini.IsValue("thumb_hp1"))
                {
                    GetParentHardpoint(ini.GetValueString(), ref ThumbLastHardpoint);
                }
                else if (ini.IsValue("thumb_mouse"))
                {
                    ThumbMouse = ini.GetVector();
                }
                else if (ini.IsValue("thumb_no_mesh_render"))
                {
                    ThumbNoMeshRender = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("min_range"))
                {
                    MinRange = DoubleToInt(ini.GetValueNumber(0));
                }
                else if (ini.IsValue("max_range"))
                {
                    MaxRange = DoubleToInt(ini.GetValueNumber(0));
                }
                else if (ini.IsValue("page_size"))
                {
                    PageSize = DoubleToInt(ini.GetValueNumber(0));
                }
                else if (ini.IsValue("slider_behavior"))
                {
                    SliderBehavior = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("no_z_enable"))
                {
                }
            }
        }

        if (this.Parent != null)
        {
            this.Parent.MoveTo(this.Parent.Transform.Translation);
        }
        return true;
    }

    public void Initialize(string? backMesh, in Vector backOffset, string? backHardpoint, in Vector backMouse, bool backNoMeshRender, string? nextButtonMesh, in Vector nextButtonOffset, string? nextButtonHardpoint, in Vector nextButtonMouse, bool nextButtonNoMeshRender, string? previousButtonMesh, in Vector previousButtonOffset, string? previousButtonHardpoint, in Vector previousButtonMouse, bool previousButtonNoMeshRender, string? thumbMesh, in Vector thumbFirstOffset, in Vector thumbLastOffset, string? thumbFirstHardpoint, string? thumbLastHardpoint, in Vector thumbMouse, bool thumbNoMeshRender, int minRange, int maxRange, int pageSize, bool sliderBehavior)
    {
        if (backMesh != null)
        {
            SetMesh(backMesh, this.BackMesh, BackTransform);
        }
        this.BackOffset = backOffset;
        PlaceParts();
        MoveModel(this.BackMesh, BackTransform.Translation);
        if (backHardpoint != null)
        {
            GetParentHardpoint(backHardpoint, ref this.BackHardpoint);
        }
        this.BackMouse = backMouse;
        this.BackNoMeshRender = backNoMeshRender;

        if (nextButtonMesh != null)
        {
            SetMesh(nextButtonMesh, this.NextButtonMesh, NextButtonTransform);
        }
        this.NextButtonOffset = nextButtonOffset;
        PlaceParts();
        MoveModel(this.NextButtonMesh, NextButtonTransform.Translation);
        if (nextButtonHardpoint != null)
        {
            GetParentHardpoint(nextButtonHardpoint, ref this.NextButtonHardpoint);
        }
        this.NextButtonMouse = nextButtonMouse;
        this.NextButtonNoMeshRender = nextButtonNoMeshRender;

        if (previousButtonMesh != null)
        {
            SetMesh(previousButtonMesh, this.PreviousButtonMesh, PreviousButtonTransform);
            this.PreviousButtonOffset = previousButtonOffset;
            PlaceParts();
            MoveModel(this.PreviousButtonMesh, PreviousButtonTransform.Translation);
            if (previousButtonHardpoint != null)
            {
                GetParentHardpoint(previousButtonHardpoint, ref this.PreviousButtonHardpoint);
            }
            this.PreviousButtonMouse = previousButtonMouse;
            this.PreviousButtonNoMeshRender = previousButtonNoMeshRender;
        }

        if (thumbMesh != null)
        {
            SetMesh(thumbMesh, this.ThumbMesh, ThumbTransform);
        }
        this.ThumbFirstOffset = thumbFirstOffset;
        PlaceParts();
        MoveModel(this.ThumbMesh, ThumbTransform.Translation);
        this.ThumbLastOffset = thumbLastOffset;
        PlaceParts();
        MoveModel(this.ThumbMesh, ThumbTransform.Translation);
        if (thumbFirstHardpoint != null)
        {
            GetParentHardpoint(thumbFirstHardpoint, ref this.ThumbFirstHardpoint);
        }
        if (thumbLastHardpoint != null)
        {
            GetParentHardpoint(thumbLastHardpoint, ref this.ThumbLastHardpoint);
        }
        this.ThumbMouse = thumbMouse;
        this.ThumbNoMeshRender = thumbNoMeshRender;
        this.MinRange = minRange;
        this.MaxRange = maxRange;
        this.PageSize = pageSize;
        this.SliderBehavior = sliderBehavior;
    }

    public override void Draw()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !ClientConfig.IsOptionOn(ConfigOption.NeuroNet))
        {
            return;
        }

        DrawOwn();
        if (!ThumbVisible)
        {
            return;
        }

        Rgba color = InterfaceColors.LightBlue;
        Rgba highlight = new(245, 234, 82, 255);
        Rgba wire = InterfaceColors.LightBlue;
        Rgba wireHighlight = new(245, 234, 82, 255);

        if (BackMesh.Instance != -1)
        {
            if (!BackNoMeshRender)
            {
                BackMesh.SetColor(color);
                BackMesh.Draw(WindowManager.Camera, false, 1.0f, 0);
            }
            OpenGl.Disable(OpenGl.DepthTest);
            Wireframe.Draw(WindowManager.Camera, BackMesh.Instance, true, wire, true, 1.0f, 0);
        }

        if (NextButtonMesh.Instance != -1)
        {
            if (!NextButtonNoMeshRender)
            {
                NextButtonMesh.SetColor(NextButtonPressed || NextButtonHover ? highlight : color);
                NextButtonMesh.Draw(WindowManager.Camera, false, 1.0f, 0);
            }
            OpenGl.Disable(OpenGl.DepthTest);
        }

        if (PreviousButtonMesh.Instance != -1)
        {
            if (!PreviousButtonNoMeshRender)
            {
                PreviousButtonMesh.SetColor(PreviousButtonPressed || PreviousButtonHover ? highlight : color);
                PreviousButtonMesh.Draw(WindowManager.Camera, false, 1.0f, 0);
            }
            OpenGl.Disable(OpenGl.DepthTest);
        }

        if (ThumbMesh.Instance != -1)
        {
            if (!ThumbNoMeshRender)
            {
                ThumbMesh.SetColor(color);
                ThumbMesh.Draw(WindowManager.Camera, false, 1.0f, 0);
                OpenGl.Disable(OpenGl.DepthTest);
            }
            Rgba thumbWire = Dragging || ThumbHover ? wireHighlight : wire;
            Wireframe.Draw(WindowManager.Camera, ThumbMesh.Instance, true, thumbWire, true, 1.0f, 0);
            OpenGl.Disable(OpenGl.DepthTest);
        }
    }

    public override void MoveTo(in Vector position)
    {
        base.MoveTo(position);
        PlaceParts();
    }

    public override void TurnTo(in Matrix3 orientation)
    {
        Transform.Orientation = orientation;
        PlaceParts();
    }

    public override void Update()
    {
        UpdateOwn();

        if (!ThumbVisible)
        {
            WindowManager.ReleaseCapture(this);
            Dragging = false;
            Paging = false;
            NextButtonPressed = false;
            PreviousButtonPressed = false;
            return;
        }

        if (Dragging)
        {
            Drag((uint)Mouse.Position.X, (uint)Mouse.Position.Y);
        }
        else if (Paging)
        {
            if (FrameTiming.GetTotalTime() - RepeatTime > RepeatInterval)
            {
                Page();
                RepeatTime = (float)FrameTiming.GetTotalTime();
            }
        }
        else if (NextButtonPressed)
        {
            if (FrameTiming.GetTotalTime() - RepeatTime > RepeatInterval)
            {
                if (ScrollPosition < MaxRange)
                {
                    StepForward(LineSize);
                }
                RepeatTime = (float)FrameTiming.GetTotalTime();
            }
        }
        else if (PreviousButtonPressed)
        {
            if (FrameTiming.GetTotalTime() - RepeatTime > RepeatInterval)
            {
                if (ScrollPosition > MinRange)
                {
                    StepBack(LineSize);
                }
                RepeatTime = (float)FrameTiming.GetTotalTime();
            }
        }
    }

    public override bool OnMouseButton(WindowEvent? mouseEvent)
    {
        if (!ThumbVisible)
        {
            return false;
        }

        bool released = mouseEvent!.Key == KeyMap.KeyButton0 && mouseEvent.Type == WindowEvent.Released;
        if (Dragging || NextButtonPressed || PreviousButtonPressed || Paging)
        {
            if (released)
            {
                WindowManager.ReleaseCapture(this);
                if (Dragging)
                {
                    Dragging = false;
                }
                else if (NextButtonPressed)
                {
                    NextButtonPressed = false;
                }
                else if (PreviousButtonPressed)
                {
                    PreviousButtonPressed = false;
                }
                else
                {
                    Paging = false;
                }
            }
            return true;
        }

        if (mouseEvent.Key != KeyMap.KeyButton0 || mouseEvent.Type != WindowEvent.Pressed)
        {
            return true;
        }

        Vector direction = default;
        MouseRay.PixelDirection(ref direction);

        if (ThumbMouse.Hit(ThumbTransform, direction))
        {
            WindowManager.SetCapture(this);
            Dragging = true;
            Drag((uint)Mouse.Position.X, (uint)Mouse.Position.Y);
        }
        else if (NextButtonMouse.Hit(NextButtonTransform, direction))
        {
            WindowManager.SetCapture(this);
            if (ScrollPosition < MaxRange)
            {
                StepForward(LineSize);
            }
            NextButtonPressed = true;
            RepeatTime = (float)FrameTiming.GetTotalTime();
        }
        else if (PreviousButtonMouse.Hit(PreviousButtonTransform, direction))
        {
            WindowManager.SetCapture(this);
            if (ScrollPosition > MinRange)
            {
                StepBack(LineSize);
            }
            PreviousButtonPressed = true;
            RepeatTime = (float)FrameTiming.GetTotalTime();
        }
        else if (BackMouse.Hit(BackTransform, direction))
        {
            WindowManager.SetCapture(this);
            if (SliderBehavior)
            {
                Dragging = true;
                Drag((uint)Mouse.Position.X, (uint)Mouse.Position.Y);
            }
            else
            {
                Paging = true;
                RepeatTime = (float)FrameTiming.GetTotalTime();
                SetPageDirection((uint)Mouse.Position.X, (uint)Mouse.Position.Y);
                Page();
            }
        }
        return true;
    }

    public override void OnMouseEnter(in Vector mouse)
    {
        NextButtonHover = NextButtonMouse.Hit(NextButtonTransform, mouse);
        PreviousButtonHover = PreviousButtonMouse.Hit(PreviousButtonTransform, mouse);
        ThumbHover = false;
        if (ThumbVisible)
        {
            ThumbHover = ThumbMouse.Hit(ThumbTransform, mouse);
            if (ThumbHover)
            {
                NextButtonHover = false;
                PreviousButtonHover = false;
            }
        }
    }

    public override void OnMouseOver(in Vector mouse)
    {
        OnMouseEnter(mouse);
    }

    public override void OnMouseLeave(in Vector mouse)
    {
        OnMouseEnter(mouse);
    }

    public override bool HitTest(in Vector mouse)
    {
        return BackMouse.Hit(BackTransform, mouse) || NextButtonMouse.Hit(NextButtonTransform, mouse) ||
            PreviousButtonMouse.Hit(PreviousButtonTransform, mouse) || (ThumbVisible && ThumbMouse.Hit(ThumbTransform, mouse));
    }

    public override void SetModelOffset(Vector offset)
    {
        this.Offset = offset;
        PlaceParts();
    }

    public override void SetScrollRange(int first, int last)
    {
        MinRange = first;
        MaxRange = last;
        if (first > last)
        {
            MaxRange = first;
            MinRange = last;
        }
        if (ScrollPosition > MaxRange)
        {
            ScrollPosition = MaxRange;
        }
        if (ScrollPosition < MinRange)
        {
            ScrollPosition = MinRange;
        }
        UpdateThumb();
        Notify();
    }

    public override void SetScrollPosition(int position)
    {
        ScrollPosition = position;
        if (ScrollPosition < MinRange)
        {
            ScrollPosition = MinRange;
        }
        if (ScrollPosition > MaxRange && MaxRange > MinRange)
        {
            ScrollPosition = MaxRange;
        }
        UpdateThumb();
    }

    public override int GetScrollPosition()
    {
        return ScrollPosition;
    }

    public override void MoveHardpoint(in Vector delta)
    {
        BackHardpoint.Translation += delta;
        NextButtonHardpoint.Translation += delta;
        PreviousButtonHardpoint.Translation += delta;
        ThumbFirstHardpoint.Translation += delta;
        ThumbLastHardpoint.Translation += delta;
    }

    public override void UpdateHardpoint()
    {
    }

    internal const double RepeatInterval = 0.3;

    internal static void PlaceModel(Object3D mesh, in global::Liberty.Engine.Mathematics.Transform partTransform)
    {
        if (mesh.Instance != -1)
        {
            EngineHost.Engine.SetTransform(mesh.GetInstance(), partTransform);
            EngineHost.Engine.UpdateInstance(mesh.GetInstance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    internal static void MoveModel(Object3D mesh, in Vector position)
    {
        if (mesh.Instance != -1)
        {
            EngineHost.Engine.SetPosition(mesh.GetInstance(), position);
            EngineHost.Engine.UpdateInstance(mesh.GetInstance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    internal static bool MeasureAlong(in Vector from, in Vector toPoint, float screenX, float screenY, ref float along, ref float length)
    {
        Vector fromScreen = default;
        Vector toScreen = default;
        if (!WindowManager.Camera.PointToScreen(ref fromScreen.X, ref fromScreen.Y, ref fromScreen.Z, from) ||
            !WindowManager.Camera.PointToScreen(ref toScreen.X, ref toScreen.Y, ref toScreen.Z, toPoint))
        {
            return false;
        }

        Vector line = toScreen - fromScreen;
        float lineLength = FastMath.Length(line);
        Vector pointOffset = new Vector(screenX, screenY, 0.0f) - fromScreen;
        float pointDistance = FastMath.Length(pointOffset);
        if (lineLength == 0.0f || pointDistance == 0.0f)
        {
            return false;
        }

        line = line / lineLength;
        pointOffset = pointOffset / pointDistance;
        along = Vector.Dot(line, pointOffset) * pointDistance;
        length = lineLength;
        return true;
    }
}
