namespace Liberty.Game.Common;

public class AmbientScriptProperties
{
    public uint GetKey()
    {
        return Id;
    }

    public uint Id = 0xFFFFFFFF;
    public RoomId Room;
    public AmbientScriptType Type = AmbientScriptType.None;
    public bool Loop = true;
    public string Name = "";

    public AmbientScriptProperties Clone()
    {
        AmbientScriptProperties copy = new AmbientScriptProperties();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(AmbientScriptProperties other)
    {
        Id = other.Id;
        Room = other.Room;
        Type = other.Type;
        Loop = other.Loop;
        Name = other.Name;
    }

    public void Initialize(AmbientScriptDescription description)
    {
        Id = 0;
        Room = description.Room;
        Type = description.Type;
        Loop = false;
        Name = description.Name != null ? description.Name : "";
    }
}
