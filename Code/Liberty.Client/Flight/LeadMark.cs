namespace Liberty.Client.Flight;

public class LeadMark
{
    public LeadMark(SpaceObject? @object, in Vector lead, in Vector screen)
    {
        this.Object.CopyFrom(@object);
        this.Lead = lead;
        this.ScreenPosition = screen;
    }

    public Watcher<SpaceObject> Object = new();
    public Vector Lead;
    public Vector ScreenPosition;

    protected virtual void Destruct()
    {
        Object.Delete();
    }

    public void Delete() => Destruct();
}
