using System;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Client.Flight;

namespace Liberty.Client.Interface;

public class ButtonControl : WindowControl
{
    protected override void Destruct()
    {
        if (Pressed)
        {
            WindowManager.ReleaseCapture(this);
        }
        base.Destruct();
    }

    public StringId SecondToolTip;

    public bool Hover;

    public bool Flash;

    public bool Inside;

    public bool Pressed;

    public bool NoColorChange;

    public bool Selected;

    public bool DoubleClick;

    public bool NoMeshRender;

    public bool Enabled;

    public bool PressHighlight;

    public bool HoverBlink;

    public bool DrawDisabled;

    public bool Rotate;

    public bool UseCustomColor;

    public bool DrawWire;

    public ButtonIcon? Icon;

    public float Angle;

    public float RotationSpeed;

    public uint WireColor;

    public UserCommand Event;

    public string SecondMesh = "";

    public string SoundName = "";

    public Rgba CustomColor = new();

    public InterfaceSoundId SoundId;

    public ButtonControl()
    {
        Hover = false;
        Flash = false;
        Inside = false;
        Pressed = false;
        NoColorChange = false;
        Selected = false;
        NoMeshRender = false;
        DrawDisabled = false;
        SecondToolTip = StringId.None;
        Event = UserCommand.None;
        SoundId = InterfaceSoundId.SelectItem;
        UseCustomColor = false;
        Enabled = true;
        PressHighlight = true;
        HoverBlink = true;
        DrawWire = false;
        Angle = 0.0f;
        Rotate = false;
        RotationSpeed = 180.0f;
        Icon = null;
    }

    public virtual void Click()
    {
        if (Event != UserCommand.None)
        {
            KeyMap.SendEvent(Event, false);
        }
        else
        {
            NotifyParent(ControlNotification.Clicked, 0);
        }
    }

    public void NotifyEnter()
    {
        if (Parent != null)
        {
            WindowManager.ResetBlink();
            NotifyParent(ControlNotification.MouseEnter, 0);
        }
    }

    public void NotifyLeave()
    {
        NotifyParent(ControlNotification.MouseLeave, 0);
    }

    public void FindIcon()
    {
        Icon = ButtonIcons.Find(ModelFile);
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        IniFileReader? ini = ((IniWindowSetup?)setup)?.Reader;

        SetupOwn(parent);

        if (ini != null)
        {
            while (ini.ReadValue())
            {
                if (ini.IsValue("mesh"))
                {
                    SetModel(ini.GetValueString(), null);
                }
                else if (ini.IsValue("mesh2"))
                {
                    SecondMesh = ini.GetValueString();
                }
                else if (ini.IsValue("button_sound"))
                {
                    string? name = ini.GetValueString();
                    if (name.Length != 0)
                    {
                        SoundName = name;
                        SoundId = InterfaceSound.Find(SoundName);
                    }
                }
                else if (ini.IsValue("event"))
                {
                    string? name = ini.GetValueString();
                    if (name.Length != 0)
                    {
                        GetEventCommand(name, ref Event, ref ToolTip);
                        if (Event != UserCommand.None || ToolTip != StringId.None)
                        {
                            UpdateHardpoint();
                        }
                    }
                }
                else if (ini.IsValue("offset"))
                {
                    Offset = ini.GetVector();
                    PlaceModel(this);
                }
                else if (ini.IsValue("hardpoint"))
                {
                    GetParentHardpoint(ini.GetValueString(), ref HardpointTransform);
                }
                else if (ini.IsValue("mouse_size"))
                {
                    Size = ini.GetVector();
                }
                else if (ini.IsValue("no_mesh_render"))
                {
                    NoMeshRender = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("action_button"))
                {
                }
                else if (ini.IsValue("no_color_change"))
                {
                    NoColorChange = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("no_z_enable"))
                {
                }
                else if (ini.IsValue("tooltip"))
                {
                    ToolTip = (StringId)DoubleToInt(ini.GetValueNumber(0));
                }
                else if (ini.IsValue("tooltip2"))
                {
                    SecondToolTip = (StringId)DoubleToInt(ini.GetValueNumber(0));
                }
            }
            FindIcon();
        }

        if (this.Parent != null)
        {
            this.Parent.MoveTo(this.Parent.Transform.Translation);
        }
        return true;
    }

    public void Initialize(string? model, string? toggledModel, string? sound, string? eventName, in Vector offset, string? hardpoint, in Vector size, bool noMeshRender, bool noColorChange, StringId toolTip, StringId toggledToolTip, UserCommand @event)
    {
        if (model != null)
        {
            ModelFile = model;
            FindIcon();
            if (Icon == null || Icon.Scale == 0.0f)
            {
                SetModel(model, null);
            }
        }

        if (toggledModel != null)
        {
            this.SecondMesh = toggledModel;
        }

        if (sound != null && sound.Length != 0)
        {
            this.SoundName = sound;
            SoundId = InterfaceSound.Find(this.SoundName);
        }

        if (eventName != null && eventName.Length != 0)
        {
            GetEventCommand(eventName, ref this.Event, ref this.ToolTip);
            if (this.Event != UserCommand.None || this.ToolTip != StringId.None)
            {
                UpdateHardpoint();
            }
        }

        this.Offset = offset;
        PlaceModel(this);

        if (hardpoint != null)
        {
            this.Hardpoint = hardpoint;
            GetParentHardpoint(hardpoint, ref HardpointTransform);
        }

        this.Size = size;
        this.NoMeshRender = noMeshRender;
        this.NoColorChange = noColorChange;
        this.ToolTip = toolTip;
        this.SecondToolTip = toggledToolTip;
        this.Event = @event;
    }

    public override void Draw()
    {
        WireColor = 0;
        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !ClientConfig.IsOptionOn(ConfigOption.NeuroNet) ||
            !ClientConfig.IsOptionOn(ConfigOption.DrawButtonControls))
        {
            return;
        }
        if (!Visible || (!DrawDisabled && !Active))
        {
            return;
        }

        DrawOwn();
        bool wasSelected = Selected;

        if (Rotate)
        {
            if (RotationSpeed > 0.0f)
            {
                float step = (float)(FrameTiming.GetDelta() * RotationSpeed);
                if (Hover)
                {
                    Angle += step;
                }
                else if (Angle > 180.0f)
                {
                    Angle += 2.0f * step;
                    if (Angle > 359.0f)
                    {
                        Angle = 0.0f;
                    }
                }
                else
                {
                    Angle -= 2.0f * step;
                    if (Angle < 1.0f)
                    {
                        Angle = 0.0f;
                    }
                }
            }
            if (Angle >= 360.0f)
            {
                Angle -= 360.0f;
            }
            else if (Angle <= -360.0f)
            {
                Angle += 360.0f;
            }

            EngineHost.Engine.SetOrientation(Object.GetInstance(), OrientationMatrices.FromYawPitchRoll(new Vector(0.0f, Angle, 0.0f)));
            EngineHost.Engine.UpdateInstance(Object.GetInstance(), 0);
        }

        Rgba color;
        Rgba wire;
        if (!Active)
        {
            Inside = false;
            Selected = false;
            color = wire = new Rgba(128, 128, 128, 255);
        }
        else if (Selected || (PressHighlight && Inside))
        {
            color = wire = new Rgba(255, 255, 0, 255);
        }
        else if (Flash || (Hover && HoverBlink))
        {
            color = InterfaceColors.Blink();
            wire = InterfaceColors.Blink();
        }
        else
        {
            color = wire = InterfaceColors.LightBlue;
        }
        if (NoColorChange)
        {
            color = new Rgba(255, 255, 255, 255);
        }
        if (UseCustomColor)
        {
            wire = color = CustomColor;
        }

        if (!NoMeshRender)
        {
            if (Rotate && Hover)
            {
                if (Object.GetInstance() != -1)
                {
                    Object.SetColor(color);
                    Object.Draw(WindowManager.Camera, false, 1.0f);
                }
            }
            else
            {
                DrawButton(this, color);
            }
        }
        OpenGl.Disable(GlCapability.DepthTest);

        if ((NoMeshRender || DrawWire) && Object.GetInstance() != -1)
        {
            WireColor = Rgba.ToArgb(wire);
            Wireframe.Draw(WindowManager.Camera, Object.GetInstance(), true, wire, true, 1.0f);
        }
        OpenGl.Disable(GlCapability.DepthTest);

        Selected = wasSelected;
    }

    public override void MoveTo(in Vector position)
    {
        HardpointFound = true;
        base.MoveTo(position + GetHardpointPosition());
        if (Object.GetInstance() != -1)
        {
            EngineHost.Engine.SetPosition(Object.GetInstance(), Offset + Transform.Translation);
            EngineHost.Engine.UpdateInstance(Object.GetInstance(), 0);
        }
    }

    public override void TurnTo(in Matrix3 orientation)
    {
        HardpointFound = true;
        Transform.Orientation = orientation * GetHardpointOrientation();
        if (Object.GetInstance() != -1)
        {
            EngineHost.Engine.SetOrientation(Object.GetInstance(), Transform.Orientation);
            EngineHost.Engine.UpdateInstance(Object.GetInstance(), 0);
        }
    }

    public override void Update()
    {
        UpdateOwn();

        if (Pressed)
        {
            Vector direction = default;
            MouseRay.PixelDirection(ref direction);
            if (HitTest(direction))
            {
                if (!Inside)
                {
                    Inside = true;
                    NotifyEnter();
                }
            }
            else if (Inside)
            {
                Inside = false;
                NotifyLeave();
            }
        }
    }

    public override void OnMouseEnter(in Vector mouse)
    {
        NotifyEnter();
        Hover = true;
        if (Enabled)
        {
            InterfaceSound.PlayRollover();
        }
    }

    public override void OnMouseLeave(in Vector mouse)
    {
        if (ToolTip != StringId.None)
        {
            Liberty.Client.Screens.ToolTip.HideWindow();
        }
        NotifyLeave();
        Hover = false;
    }

    public override bool OnMouseButton(WindowEvent mouseEvent)
    {
        if (!Enabled)
        {
            return false;
        }

        if (Parent != null && WindowManager.HasCapture())
        {
            WindowControl? control = Parent.AsControl();
            if (control == null || !control.HasCapture)
            {
                return false;
            }
        }

        if (Pressed)
        {
            if (mouseEvent.Key != KeyMap.KeyButton0 || mouseEvent.Type != WindowEventType.Released)
            {
                return false;
            }

            Pressed = false;
            Inside = false;
            WindowManager.ReleaseCapture(this);

            Vector direction = default;
            MouseRay.Direction(ref direction);
            if (HitTest(direction))
            {
                if (SoundId != InterfaceSoundId.None)
                {
                    InterfaceSound.PlayOrRestart(SoundId);
                }
                else if (SoundName.Length != 0)
                {
                    Sound.PlayOnce(ArchetypeClient.IniSound.Find(new IdString(SoundName)), null);
                }

                if (DoubleClick)
                {
                    NotifyParent(ControlNotification.DoubleClicked, 0);
                }
                else
                {
                    Click();
                }
            }
            else
            {
                NotifyParent(ControlNotification.ReleasedOutside, 0);
                Hover = false;
            }
            return true;
        }

        if (mouseEvent.Key == KeyMap.KeyButton0 && (mouseEvent.Type == WindowEventType.Pressed || mouseEvent.Type == WindowEventType.DoubleClicked))
        {
            DoubleClick = mouseEvent.Type == WindowEventType.DoubleClicked;
            Pressed = true;
            Inside = true;
            NotifyEnter();
            WindowManager.SetCapture(this);
            return true;
        }
        return false;
    }

    public override void SetRotate(bool rotate)
    {
        this.Rotate = rotate;
    }

    public override void SetDrawWire(bool drawWire)
    {
        this.DrawWire = drawWire;
    }

    public override void SetDrawDisabled(bool drawDisabled)
    {
        this.DrawDisabled = drawDisabled;
    }

    public void SetNoMeshRender(bool noMeshRender)
    {
        this.NoMeshRender = noMeshRender;
    }

    public override void SetCustomColor(Rgba color, bool use)
    {
        CustomColor = color;
        UseCustomColor = use;
    }

    public override void SetSelected(bool selected)
    {
        this.Selected = selected;
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.MouseEnter:
                Flash = true;
                break;
            case ControlNotification.MouseLeave:
                Flash = false;
                break;
            default:
                return base.HandleMessage(message, sender, value);
        }
        return false;
    }

    public override void ShowToolTip()
    {
        using ToolTipInfo tip = new();
        tip.TextId = ToolTip;
        tip.Id = (int)ToolTip;
        tip.Command = Event;
        if (Object.GetInstance() != -1)
        {
            tip.Position = EngineHost.Engine.GetTransform(Object.GetInstance()).Translation;
        }
        else
        {
            tip.Position = Offset + Transform.Translation;
        }
        tip.Offset = Size;
        tip.HasPosition = true;
        Liberty.Client.Screens.ToolTip.RequestTip(tip);
    }

    internal static void DrawButton(ButtonControl button, in Rgba color)
    {
        float radius = 0.022f;
        if (button.Icon != null)
        {
            radius = button.Icon.Scale;
            if (radius == 0.0f)
            {
                EngineHost.Engine.GetInstanceBoundingSphere(button.Object.GetInstance(),
                    out radius, out _, recurse: false);
            }
        }
        float size = radius * 1.4142135f;

        Vector position = button.Object.GetInstance() != -1 ? button.Object.GetPosition()
            : button.GetPosition();

        if (!ButtonIcons.Draw(button.Icon, position, color, size, 0, 0.0f) && button.Object.GetInstance() != -1)
        {
            button.Object.SetColor(color);
            button.Object.Draw(WindowManager.Camera, false, 1.0f);
        }
    }

    internal static void GetEventCommand(string? name, ref UserCommand @event, ref StringId toolTip)
    {
        @event = UserCommand.None;
        toolTip = StringId.None;
        if (string.Equals(name, "tractor", StringComparison.OrdinalIgnoreCase))
        {
            @event = UserCommand.TractorBeam;
            toolTip = HudTarget.IdsToggleTractorBeam;
        }
        else if (string.Equals(name, "next", StringComparison.OrdinalIgnoreCase))
        {
            @event = UserCommand.NextTarget;
            toolTip = IdsNextTargetTip;
        }
        else if (string.Equals(name, "prev", StringComparison.OrdinalIgnoreCase))
        {
            @event = UserCommand.PreviousTarget;
            toolTip = IdsPreviousTargetTip;
        }
        else if (string.Equals(name, "next_subtarget", StringComparison.OrdinalIgnoreCase))
        {
            @event = UserCommand.NextSubtarget;
            toolTip = HudTarget.IdsNextSubTarget;
        }
        else if (string.Equals(name, "prev_subtarget", StringComparison.OrdinalIgnoreCase))
        {
            @event = UserCommand.PreviousSubtarget;
            toolTip = HudTarget.IdsPreviousSubTarget;
        }
    }

    internal static void PlaceModel(WindowControl control)
    {
        if (control.Object.GetInstance() != -1)
        {
            EngineHost.Engine.SetPosition(control.Object.GetInstance(), control.Offset + control.Transform.Translation);
            EngineHost.Engine.UpdateInstance(control.Object.GetInstance(), 0);
        }
    }

    internal static void PlaceSecondModel(ToggleButtonControl button)
    {
        int instance = button.SecondModel.GetInstance();
        if (instance != -1)
        {
            EngineHost.Engine.SetPosition(instance, button.Offset + button.Transform.Translation);
            EngineHost.Engine.UpdateInstance(instance, 0);
            if (button.Object.GetInstance() != -1)
            {
                EngineHost.Engine.SetOrientation(instance,
                    EngineHost.Engine.GetTransform(button.Object.GetInstance()).Orientation);
                EngineHost.Engine.UpdateInstance(instance, 0);
            }
        }
        button.UpdateHardpoint();
    }

    internal static void RequestToolTip(ToggleButtonControl button, StringId toolTip)
    {
        using ToolTipInfo tip = new();
        tip.TextId = toolTip;
        tip.Id = (int)toolTip;
        tip.Position = EngineHost.Engine.GetTransform(button.Object.Instance).Translation;
        tip.Offset = button.Size;
        tip.HasPosition = true;
        Liberty.Client.Screens.ToolTip.RequestTip(tip);
    }

    private const StringId IdsNextTargetTip = (StringId)3001;

    private const StringId IdsPreviousTargetTip = (StringId)3002;
}
