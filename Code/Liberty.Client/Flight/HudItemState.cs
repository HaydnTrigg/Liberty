using System;

namespace Liberty.Client.Flight;

public class HudItemState
{
    public virtual void Delete() => Target.Delete();

    public readonly Watcher<SpaceObject> Target = new();

    public SpaceObject RequiredTarget => Target.Get() ?? throw new InvalidOperationException("The HUD item watches no ship.");

    public StringId ToolTipIds;

    public IHudItem? Next;
}
