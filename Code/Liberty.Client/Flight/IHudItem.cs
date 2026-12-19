using Liberty.Client.Interface;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public interface IHudItem
{
    HudItemState ItemState { get; }

    ref StringId ToolTipIds => ref ItemState.ToolTipIds;

    ref IHudItem? Next => ref ItemState.Next;

    void Delete();

    bool Keep() => true;

    void SetTarget(SpaceObject? @object) => ItemState.Target.CopyFrom(@object);

    void Render(float delta)
    {
    }

    void RequestToolTip()
    {
        if (ToolTipIds != StringId.None)
        {
            using ToolTipInfo tip = new();
            tip.TextId = ToolTipIds;
            tip.Id = WindowControl.ToolTipObjectId(this) + (int)ToolTipIds;
            ToolTip.RequestTip(tip);
        }
    }
}
