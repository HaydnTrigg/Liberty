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

        if (Repeat == ScrollArrow.None)
            return;

        if (RepeatDelay < 0.0f)
        {
            if (Repeat == ScrollArrow.Up || Repeat == ScrollArrow.Down)
            {
                ScrollPosition += Repeat == ScrollArrow.Down ? Step : -Step;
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

    public override bool OnMouseButton(WindowEvent mouseEvent)
    {
        if (!Enabled || mouseEvent.Key != KeyMap.KeyButton0)
            return false;

        Vector point = ToPlane(WindowManager.GetMousePosition());

        Repeat = ScrollArrow.None;
        if (!OnBar(point))
            return OnMouseButtonOwn(mouseEvent);

        if (mouseEvent.Type == WindowEventType.Pressed)
        {
            if (UpArrow.Contains(point))
            {
                Repeat = ScrollArrow.Up;
                ScrollPosition -= Step;
            }
            else if (Down.Contains(point))
            {
                Repeat = ScrollArrow.Down;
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
