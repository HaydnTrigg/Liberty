using Liberty.Client.Interface;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public interface IHudItem
{
    HudItemState ItemState { get; }

    ref int ToolTipIds => ref ItemState.ToolTipIds;

    ref IHudItem? Next => ref ItemState.Next;

    void Delete();

    void SetPane()
    {
    }

    bool Keep()
    {
        return true;
    }

    void Unload()
    {
    }

    void SetTarget(SpaceObject? @object)
    {
        ItemState.Target.CopyFrom(@object);
    }

    void Render(float delta)
    {
    }

    bool KeyCommand()
    {
        return false;
    }

    bool KeyEvent()
    {
        return false;
    }

    void RequestToolTip()
    {
        if (ToolTipIds != 0)
        {
            using ToolTipInfo tip = new();
            tip.TextId = (uint)ToolTipIds;
            tip.Id = WindowControl.ToolTipObjectId(this) + ToolTipIds;
            ToolTip.RequestTip(tip);
        }
    }
}
