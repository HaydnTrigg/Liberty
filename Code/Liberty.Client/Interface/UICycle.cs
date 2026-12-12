using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class UICycle : UIScroll
{
    public override void Draw()
    {
        OpenGl.BeginFlatDraw(Transform);

        if (Horizontal)
        {
            DrawSideArrow(Down, true, false);
            DrawSideArrow(UpArrow, true, true);
        }
        else
        {
            DrawArrow(Down, true, false);
            DrawArrow(UpArrow, true, true);
        }

        if (Repeat == -1)
            return;

        if (RepeatDelay < 0.0f)
        {
            if (Repeat == 0 || Repeat == 1)
            {
                ScrollPosition += Repeat == 1 ? Step : -Step;
                if (Discrete)
                    Maximum -= 1.0f;
                Clamp();
                if (Discrete)
                    Maximum += 1.0f;
                Layout();
                Notify();
            }
            RepeatDelay = RepeatInterval;
        }
        else
        {
            RepeatDelay -= (float)FrameTiming.GetDelta();
        }
    }

    public override bool OnMouseButton(WindowEvent? mouseEvent)
    {
        if (!Enabled || mouseEvent!.Key != KeyMap.KeyButton0)
            return false;

        Vector point = ToPlane(WindowManager.GetMousePosition());

        Repeat = -1;
        if (!OnBar(point))
            return OnMouseButtonOwn(mouseEvent);

        if (mouseEvent.Type == WindowEvent.Pressed)
        {
            if (UpArrow.Contains(point))
            {
                Repeat = 0;
                ScrollPosition -= Step;
            }
            else if (Down.Contains(point))
            {
                Repeat = 1;
                ScrollPosition += Step;
            }
            else
            {
                return true;
            }

            RepeatDelay = FirstRepeatDelay;
            if (Discrete)
                Maximum -= 1.0f;
            Clamp();
            if (Discrete)
                Maximum += 1.0f;
            Layout();
            Notify();
        }
        return true;
    }
}
