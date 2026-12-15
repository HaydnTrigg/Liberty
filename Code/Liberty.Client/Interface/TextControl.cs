using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class TextControl : WindowControl
{
    public void GetHalfSize(ref Vector half)
    {
        half.X = Width * 0.5f;
        half.Y = Height * 0.5f;
        half.Z = 0.0f;
    }

    public float Width;

    public float Height;

    [AllowNull]
    public TextBlock Block { get => field ?? throw new InvalidOperationException("The control has no text block."); private set; }


    public StringId ToolTipIds;

    public Rgba Color = new();

    public float CutLeft;

    public float CutRight;

    public bool Highlight;

    public TextAlignment Justification;

    public bool Clickable;

    public bool CustomColor;

    public Rgba CustomRgba = new();

    public bool Typing;

    public int TypedChars;

    public float TypeTime;

    public float TypeInterval;

    public WString FullText = new();

    public bool TopLeft;

    public bool Blinking;

    public bool BlinkState;

    public float BlinkTime;

    public bool MouseBlink;

    public Rgba BlinkOnColor = new();

    public Rgba BlinkOffColor = new();

    public bool TypingSound;

    public ScreenPoint CachedPosition;

    public bool CachedValid;

    public bool KeepsPlace;

    public int CachedWidth;

    public bool Captured;

    public static int TypingCount = 0;

    public TextControl()
    {
        Width = 0.0f;
        Height = 0.0f;
        Highlight = false;
        Justification = TextAlignment.Near;
        Color = InterfaceColors.LightBlue;
        Color.A = 255;
        CutLeft = 0.0f;
        CutRight = 0.0f;
        ToolTipIds = StringId.None;
        Clickable = false;
        CustomColor = false;
        Typing = false;
        TypedChars = 1;
        TypeTime = 0.0f;
        TypeInterval = 0.05f;
        TopLeft = false;
        Blinking = false;
        BlinkState = false;
        BlinkTime = 0.0f;
        MouseBlink = true;
        TypingSound = false;
        if (TypingCount < 0)
        {
            TypingCount = 0;
        }
        Block = new TextBlock();
        CachedValid = false;
        KeepsPlace = false;
        Captured = false;
    }

    protected override void Destruct()
    {
        StopTyping();
        Block.Clear();
        Block.Delete();
        Block = null;
        if (Captured)
        {
            WindowManager.ReleaseCapture(this);
        }
        FullText.Delete();
        base.Destruct();
    }

    public void StopTyping()
    {
        if (TypingSound)
        {
            TypingSound = false;
            if (--TypingCount <= 0)
            {
                InterfaceSound.Stop(InterfaceSoundId.Typing);
            }
            SetText(FullText.Value);
        }
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        IniFileReader? ini = ((IniWindowSetup?)setup)?.Reader;

        SetupOwn(parent);

        if (ini != null)
        {
            while (ini.ReadValue())
            {
                if (ini.IsValue("font"))
                {
                    SetFont(ini.GetValueString());
                }
                else if (ini.IsValue("offset"))
                {
                    Offset = ini.GetVector();
                }
                else if (ini.IsValue("hardpoint"))
                {
                    GetParentHardpoint(ini.GetValueString(), ref HardpointTransform);
                }
                else if (ini.IsValue("width"))
                {
                    Width = (float)ini.GetValueNumber(0);
                }
                else if (ini.IsValue("height"))
                {
                    Height = (float)ini.GetValueNumber(0);
                }
                else if (ini.IsValue("stringID"))
                {
                    SetTextIds((StringId)DoubleToLong(ini.GetValueNumber(0)));
                }
                else if (ini.IsValue("justification"))
                {
                    Justification = (TextAlignment)DoubleToInt(ini.GetValueNumber(0));
                }
                else if (ini.IsValue("tooltip"))
                {
                    ToolTipIds = (StringId)DoubleToInt(ini.GetValueNumber(0));
                }
            }
        }

        if (this.Parent != null)
        {
            this.Parent.MoveTo(this.Parent.Transform.Translation);
        }
        return true;
    }

    public void Initialize(string? font, in Vector position, string? hardpoint, float width, float height, StringId ids, TextAlignment justification, StringId toolTip, bool topLeft)
    {
        this.TopLeft = topLeft;
        if (font != null)
        {
            SetFont(font);
        }
        Offset = position;

        if (hardpoint != null)
        {
            this.Hardpoint = hardpoint;
            GetParentHardpoint(hardpoint, ref HardpointTransform);
        }

        this.Width = width;
        this.Height = height;
        SetTextIds(ids);
        this.Justification = justification;
        ToolTipIds = toolTip;
    }

    public override bool HitTest(in Vector mouse)
    {
        if (ToolTipIds == StringId.None && !Clickable)
        {
            return false;
        }

        Vector halfSize = default;
        GetHalfSize(ref halfSize);
        WindowSize half = halfSize;
        Vector center = GetPosition();
        center.X += half.X;
        center.Y -= half.Y;
        if (!half.Hit(new Transform(center), mouse))
        {
            return false;
        }

        if (ToolTipIds != StringId.None)
        {
            using ToolTipInfo tip = new();
            tip.Id = (int)ToolTipIds;
            tip.TextId = ToolTipIds;
            tip.Position = center;
            tip.Offset = half;
            tip.HasPosition = true;
            Liberty.Client.Screens.ToolTip.RequestTip(tip);
        }

        NotifyParent(ControlNotification.TextMouseOver, 0);
        return true;
    }

    public string? GetText()
    {
        return Block.Text.Value;
    }

    public void SetText(string? text)
    {
        Block.SetSize(Width, GetPosition().Z);
        Block.SetText(text);
    }

    public void SetTextAscii(string text)
    {
        Block.SetSize(Width, GetPosition().Z);
        Block.SetNumber(text);
    }

    public TextBlock GetBlock()
    {
        return Block;
    }

    public void SetBlock(TextBlock? block)
    {
        Block = block;
    }

    public void SetTextIds(StringId ids)
    {
        if (ids != StringId.None)
        {
            WString text = new();
            WString.AssignResource(text, ids);
            SetText(text.Value);
        }
        else
        {
            SetText("");
        }
    }

    public void SetFont(IFont? font)
    {
        Block.SetFont(font);
    }

    public void SetFont(string? nickname)
    {
        IFont? font = Font.FindFont(nickname);
        if (font != null)
        {
            Block.SetFont(font);
        }
    }

    public void PlaceBox(TextBox box, in Vector position, in ScreenPoint extent)
    {
        if (KeepsPlace)
        {
            if (CachedWidth != DisplayManager.ScreenWidth)
            {
                CachedValid = false;
            }
            if (!CachedValid)
            {
                CachedValid = true;
                CachedPosition = Font.ToScreen(position);
                CachedPosition.X += (extent.X - Block.GetSize().Width) * 0.5f;
                CachedWidth = DisplayManager.ScreenWidth;
            }
            box.X = CachedPosition.X;
            box.Y = CachedPosition.Y;
            box.HorizontalAlign = TextAlignment.Near;
        }
        else
        {
            box.HorizontalAlign = Justification;
            ScreenPoint screenPosition = Font.ToScreen(position);
            box.X = screenPosition.X;
            box.Y = screenPosition.Y;
        }
    }

    public override void Draw()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !ClientConfig.IsOptionOn(ConfigOption.NeuroNet) ||
            !ClientConfig.IsOptionOn(ConfigOption.DrawTextControls))
        {
            return;
        }
        DrawOwn();

        if (Typing)
        {
            if (FullText.Empty())
            {
                FullText.CopyFrom(GetText());
            }
            if (!FullText.Empty())
            {
                if (TypedChars > MaxTypedChars)
                {
                    TypedChars = MaxTypedChars;
                    Typing = false;
                    StopTyping();
                }
                string typed = FullText.Value;
                SetText(typed[..global::System.Math.Clamp(TypedChars, 0, typed.Length)]);
            }
        }

        Vector position = GetPosition();
        Block.SetSize(Width, position.Z);
        if (Block.GetLineCount() == 0)
        {
            return;
        }
        if (Block.Font == null)
        {
            SetFont(Font.FindFont("Normal"));
        }

        if (Block.Font != null)
        {
            if (-position.Z < 0.001f)
            {
                return;
            }

            if (CustomColor)
            {
                Font.SetColor(CustomRgba);
            }
            else if (Highlight)
            {
                Font.SetColor(InterfaceColors.Yellow);
            }
            else if (!Active)
            {
                Font.SetColor(new Rgba(128, 128, 128, 255));
            }
            else
            {
                Font.SetColor(Color);
                if (Clickable)
                {
                    Vector ray = default;
                    MouseRay.Direction(ref ray);
                    if (HitTest(ray) && MouseBlink)
                    {
                        Font.SetColor(InterfaceColors.Blink());
                    }
                }
            }

            Block.GetLineCount();

            ScreenPoint extent = Font.SizeToScreen(Width, Height, position.Z);
            TextBox box = new();
            box.Width = extent.X;
            box.Height = extent.Y;
            box.VerticalAlign = TextAlignment.Near;
            PlaceBox(box, position, extent);
            box.Draw(Block, CutLeft, CutRight);
        }
        OpenGl.Disable(GlCapability.DepthTest);
    }

    public void KeepPlace(bool keep, bool reset)
    {
        KeepsPlace = keep;
        if (reset)
        {
            CachedValid = false;
        }
    }

    public override bool OnMouseButton(WindowEvent mouseEvent)
    {
        if (!Clickable)
        {
            return false;
        }

        bool left = mouseEvent.Key == KeyMap.KeyButton0;
        if (left && mouseEvent.Type == WindowEventType.DoubleClicked)
        {
            NotifyParent(ControlNotification.DoubleClicked, 0);
        }

        if (Captured)
        {
            Captured = false;
            WindowManager.ReleaseCapture(this);
            if (left && mouseEvent.Type == WindowEventType.Released)
            {
                NotifyParent(ControlNotification.Clicked, 0);
                return true;
            }
        }

        if (left && mouseEvent.Type != WindowEventType.Released)
        {
            Captured = true;
            WindowManager.SetCapture(this);
            return true;
        }
        return false;
    }

    public override void MoveTo(in Vector position)
    {
        HardpointFound = true;
        Vector hardpointPosition = GetHardpointPosition();
        if (!TopLeft)
        {
            hardpointPosition.X -= Width * 0.5f;
            hardpointPosition.Y += Height * 0.5f;
        }
        base.MoveTo(hardpointPosition + position);
        if (Width > 0.0f)
        {
            Block.SetSize(Width, GetPosition().Z);
        }
    }

    public override void TurnTo(in Matrix3 orientation)
    {
        HardpointFound = true;
        Transform.Orientation = orientation * GetHardpointOrientation();
    }

    public override void UpdateDisabled()
    {
        base.UpdateDisabled();
        StopTyping();
    }

    public override void Update()
    {
        base.Update();

        if (Typing && Block.Lines.Count != 0 && Visible && !FrameTiming.IsGameSuspended())
        {
            if (FullText.Empty())
            {
                FullText.CopyFrom(GetText());
            }
            if (!FullText.Empty())
            {
                if (TypeTime == 0.0f)
                {
                    InterfaceSound.PlayLooped(InterfaceSoundId.Typing);
                    if (!TypingSound)
                    {
                        TypingSound = true;
                        TypingCount++;
                    }
                }
                TypeTime = (float)(TypeTime + FrameTiming.GetDelta());
                int length = (int)FullText.Length();
                while (TypeTime > TypeInterval)
                {
                    TypeTime -= TypeInterval;
                    TypedChars++;
                    if (TypedChars >= length)
                    {
                        Typing = false;
                        StopTyping();
                    }
                }
            }
        }
        else if (TypingSound && (!Visible || Block.Lines.Count == 0))
        {
            StopTyping();
        }

        if (Blinking)
        {
            BlinkTime = (float)(BlinkTime + FrameTiming.GetDelta());
            while (BlinkTime > 1.0f)
            {
                BlinkTime -= 1.0f;
                BlinkState = !BlinkState;
            }
            CustomRgba = BlinkState ? BlinkOnColor : BlinkOffColor;
        }
    }

    public override void SetModelOffset(Vector offset)
    {
        this.Offset = offset;
        if (Object.Instance != -1)
        {
            Vector hardpointPosition = GetHardpointPosition();
            if (!TopLeft)
            {
                hardpointPosition.X -= Width * 0.5f;
                hardpointPosition.Y += Height * 0.5f;
            }
            base.MoveTo(hardpointPosition + offset);
        }
    }

    public void SetBlink(bool blinking)
    {
        this.Blinking = blinking;
        if (blinking)
        {
            CustomColor = true;
        }
    }

    public override void SetCustomColor(Rgba color, bool use)
    {
        CustomRgba = color;
        CustomColor = use;
    }

    public override void SetSelected(bool selected)
    {
        Highlight = selected;
    }

    public void TypeOut(uint milliseconds)
    {
        StopTyping();
        Typing = false;
        TypedChars = 1;
        TypeTime = 0.0f;
        FullText.Clear();
        Typing = true;
        TypeInterval = milliseconds * 0.001f;
    }

    public override void SetClickable(bool clickable)
    {
        this.Clickable = clickable;
    }

    public override void ReplaceTextIds(StringId ids)
    {
        SetTextIds(ids);
        FullText.Clear();
    }

    public override void ReplaceText(string? text)
    {
        SetText(text);
        FullText.Clear();
    }

    public void SetCut(float left, float right)
    {
        CutLeft = left;
        CutRight = right;
    }

    public void SetWidth(float width)
    {
        this.Width = width;
        Block.SetSize(width, GetPosition().Z);
    }

    public void SetMaxLines(uint count)
    {
        Block.MaxLines = count;
    }

    internal const int MaxTypedChars = 1023;
}
