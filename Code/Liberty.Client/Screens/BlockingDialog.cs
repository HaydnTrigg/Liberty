using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class BlockingDialog : WindowControl
{
    public BlockingDialog()
    {
        MouseShownBeforePause = true;
        FrameTiming.Pause();
        WindowManager.ModalCount++;
    }

    protected override void Destruct()
    {
        WindowManager.ModalCount--;
        WindowManager.SetFocus(null);
        FrameTiming.Unpause();
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        Mouse.SetCursor("Arrow", false);
        ZOrder = 100;
        Layer = GeneralDialogs.DialogLayer;
        MouseShownBeforePause = NeuroNetPause.Suspend();
        WindowManager.SetFocus(this);
        Size = new WindowSize(2.0f, 2.0f, 0.0f);
        return base.Setup(parent, setup);
    }

    public override void Draw()
    {
        NeuroNet.FlushControls();
        base.Draw();
    }

    public bool MouseShownBeforePause;
}
