using System;

namespace Liberty.Client.Flight;

public class LeadMark
{
    public LeadMark(SpaceObject? @object, in Vector lead, in Vector screen)
    {
        this.Object.CopyFrom(@object);
        this.Lead = lead;
        this.ScreenPosition = screen;
    }

    public readonly Watcher<SpaceObject> Object = new();
    public SpaceObject RequiredObject => Object.Get() ?? throw new InvalidOperationException("The lead mark's object is gone.");
    public Vector Lead;
    public Vector ScreenPosition;

    public virtual void Delete() => Object.Delete();
}
