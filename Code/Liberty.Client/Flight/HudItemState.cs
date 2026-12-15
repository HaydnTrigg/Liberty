using System;

namespace Liberty.Client.Flight;

public class HudItemState
{
    public HudItemState()
    {
        ToolTipIds = StringId.None;
        Next = null;
    }

    protected virtual void Destruct()
    {
        Target.Delete();
    }

    public void Delete() => Destruct();

    public Watcher<SpaceObject> Target = new();

    public SpaceObject RequiredTarget => Target.Get() ?? throw new InvalidOperationException("The HUD item watches no ship.");

    public StringId ToolTipIds;

    public IHudItem? Next;
}
