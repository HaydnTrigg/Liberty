namespace Liberty.Client.Flight;

public class ObjectLod
{
    public ObjectLod()
    {
    }

    public ObjectLod(ushort visibility, short level)
    {
        this.Visibility = visibility;
        this.Level = level;
    }

    public ushort Visibility;
    public short Level;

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
