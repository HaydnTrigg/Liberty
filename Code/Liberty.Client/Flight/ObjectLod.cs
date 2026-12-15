using Liberty.Engine.Cameras;

namespace Liberty.Client.Flight;

public class ObjectLod
{
    public ObjectLod()
    {
    }

    public ObjectLod(Visibility visibility, LodLevel level)
    {
        this.Visibility = visibility;
        this.Level = level;
    }

    public Visibility Visibility;
    public LodLevel Level;

    public ObjectLod Clone()
    {
        ObjectLod copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ObjectLod other)
    {
        Visibility = other.Visibility;
        Level = other.Level;
    }
}
