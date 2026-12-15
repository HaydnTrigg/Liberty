using System;

namespace Liberty.Client.Interface;

public class UIScrollTable : UIFastTable
{
    public Action<int, int>? ScrollCallback;

    public int Fixed;

    public UIScroll? Scroll;

    private UIScroll RequiredScroll => Scroll ?? throw new InvalidOperationException("The table has no scroll bar.");

    public UIScrollTable()
    {
        ScrollCallback = null;
        Fixed = 0;
        Scroll = null;
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public void SetRange(int total, int @fixed)
    {
        this.Fixed = @fixed;
        uint shown = (uint)(Rows.Length - @fixed);
        if ((uint)total <= shown)
        {
            RequiredScroll.SetScrollValue(0.0f);
            RequiredScroll.Hide();
        }
        else
        {
            RequiredScroll.Show();
            RequiredScroll.SetRange(0.0f, (float)total);
            RequiredScroll.SetPage((float)shown);
            RequiredScroll.SetStep(1.0f);
        }
        Invalidate(true, true);
    }

    public int GetFirstRow()
    {
        return FloatToInt(RequiredScroll.GetScrollValue());
    }

    public void SetCallback(Action<int, int>? callback)
    {
        this.ScrollCallback = callback;
        if (callback != null)
            callback(GetFirstRow(), Rows.Length - Fixed);
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        if (!base.Setup(parent, setup))
            return false;

        Scroll = CreateScrollBar();
        SetRange(Rows.Length, 0);
        RequiredScroll.SetScrollValue(0.0f);
        return true;
    }

    public void SetScrollDistance(float distance)
    {
        Margin = distance;
        if (Scroll != null)
        {
            Scroll.SetOffset(Transform.Orientation * new Vector(distance + Width, 0.0f, 0.0f));
            Scroll.Place(Transform);
        }
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.ScrollMoved)
        {
            if (sender == Scroll)
            {
                if (ScrollCallback != null)
                    ScrollCallback(GetFirstRow(), Rows.Length - Fixed);
                return true;
            }
            if (sender == null)
                return true;
        }
        return base.HandleCommand(command, sender, value);
    }
}
