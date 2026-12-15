namespace Liberty.Game.Content;

public class DockActivation
{
    public ObjectId Object;
    public int DockPointIndex;
    public bool Active;

    public DockActivation Clone()
    {
        DockActivation copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(DockActivation other)
    {
        Object = other.Object;
        DockPointIndex = other.DockPointIndex;
        Active = other.Active;
    }
}
