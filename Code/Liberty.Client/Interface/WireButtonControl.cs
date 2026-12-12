using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class WireButtonControl : WireStaticControl
{
    public bool Pressed;

    public bool DoubleClick;

    public bool Enabled;

    public int Command;

    public WireButtonControl()
    {
        Pressed = false;
        Enabled = true;
        Command = 0;
    }

    protected override void Destruct()
    {
        if (Pressed)
        {
            WindowManager.ReleaseCapture(this);
        }
        base.Destruct();
    }

    public virtual void Click()
    {
        if (Command != 0)
        {
            KeyMap.SendEvent(Command, false);
            return;
        }
        NotifyParent(ControlNotification.Clicked, 0);
    }

    public void Initialize(string? sound, in Vector position, in Vector size, bool white, int toolTip, int command, int sides)
    {
        base.Initialize(position, size, white, toolTip, sides);
        this.Command = command;
        if (sound != null && sound.Length != 0)
        {
            SoundName = sound;
            this.InterfaceSoundId = InterfaceSound.Find(SoundName);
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

    public override void Update()
    {
        base.Update();
        if (!Pressed)
        {
            return;
        }

        Vector direction = default;
        MouseRay.PixelDirection(ref direction);
        if (HitTest(direction))
        {
            if (!Down)
            {
                Down = true;
                NotifyEnter();
            }
        }
        else if (Down)
        {
            Down = false;
            NotifyLeave();
        }
    }

    public override bool HitTest(in Vector mouse)
    {
        return HitTestOwn(mouse);
    }

    public override void OnMouseEnter(in Vector mouse)
    {
        NotifyEnter();
        MouseOver = true;
        if (Enabled)
        {
            InterfaceSound.PlayRollover();
        }
    }

    public override void OnMouseLeave(in Vector mouse)
    {
        if (ToolTip != 0)
        {
            Liberty.Client.Screens.ToolTip.HideWindow();
        }
        NotifyLeave();
        MouseOver = false;
    }

    public override bool OnMouseButton(WindowEvent? mouseEvent)
    {
        if (!Enabled)
        {
            return false;
        }

        if (Parent != null && WindowManager.HasCapture())
        {
            WindowControl? modal = Parent.AsControl();
            if (modal != null && !modal.HasCapture)
            {
                return false;
            }
        }

        if (Pressed)
        {
            if (mouseEvent!.Key != KeyMap.KeyButton0 || mouseEvent.Type != WindowEvent.Released)
            {
                return false;
            }

            Down = false;
            Pressed = false;
            WindowManager.ReleaseCapture(this);

            Vector direction = default;
            MouseRay.Direction(ref direction);
            if (HitTest(direction))
            {
                if (InterfaceSoundId != -1)
                {
                    InterfaceSound.PlayOrRestart(InterfaceSoundId);
                }
                else
                {
                    Sound.PlayOnce(ArchetypeClient.IniSound.Find(new IdString(SoundName)), null);
                }

                if (!DoubleClick)
                {
                    Click();
                }
                else if (Parent != null)
                {
                    WindowControl? control = Parent.AsControl();
                    if (control != null &&
                        !control.HandleMessage(ControlNotification.DoubleClicked, AsControl(), 0))
                    {
                        control.HandleMessage(ControlNotification.Clicked, AsControl(), 0);
                    }
                }
            }
            else
            {
                NotifyParent(ControlNotification.ReleasedOutside, 0);
                MouseOver = false;
            }
            return true;
        }

        if (mouseEvent!.Key == KeyMap.KeyButton0 && (mouseEvent.Type == WindowEvent.Pressed || mouseEvent.Type == WindowEvent.DoubleClicked))
        {
            DoubleClick = mouseEvent.Type == WindowEvent.DoubleClicked;
            Down = true;
            Pressed = true;
            NotifyEnter();
            WindowManager.SetCapture(this);
            return true;
        }
        return false;
    }

    public override void ShowToolTip()
    {
        using ToolTipInfo tip = new();
        tip.TextId = (uint)(tip.Id = ToolTip);
        tip.Command = Command;
        tip.Position = Center.Translation;
        tip.Offset = Size;
        tip.HasPosition = true;
        Liberty.Client.Screens.ToolTip.RequestTip(tip);
    }
}
