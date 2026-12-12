namespace Liberty.Client.Interface;

public class UIScrollTable : UIFastTable
{
    public delegate void Callback(object? data, int position, int count);

    public UIScrollTable.Callback? ScrollCallback;

    public int Fixed;

    public object? CallbackData;

    public UIScroll? Scroll;

    public UIScrollTable()
    {
        ScrollCallback = null;
        CallbackData = null;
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
            Scroll!.SetScrollValue(0.0f);
            Scroll.Hide();
        }
        else
        {
            Scroll!.Show();
            Scroll.SetRange(0.0f, (float)total);
            Scroll.SetPage((float)shown);
            Scroll.SetStep(1.0f);
        }
        Invalidate(true, true);
    }

    public int GetFirstRow()
    {
        return FloatToInt(Scroll!.GetScrollValue());
    }

    public void SetCallback(UIScrollTable.Callback? callback, object? data)
    {
        this.ScrollCallback = callback;
        CallbackData = data;
        if (callback != null)
            callback(CallbackData, GetFirstRow(), Rows.Length - Fixed);
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        if (!base.Setup(parent, argument))
            return false;

        Scroll = CreateScrollBar();
        SetRange(Rows.Length, 0);
        Scroll!.SetScrollValue(0.0f);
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

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command == ControlNotification.ScrollMoved)
        {
            if (sender == Scroll)
            {
                if (ScrollCallback != null)
                    ScrollCallback(CallbackData, GetFirstRow(), Rows.Length - Fixed);
                return true;
            }
            if (sender == null)
                return true;
        }
        return base.HandleCommand(command, sender, value);
    }
}
