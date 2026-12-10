
namespace Liberty.Game.Common;

public partial class AmbientScriptProperties : IClone<AmbientScriptProperties>
{
    public uint get_key()
    {
        return id;
    }

    public uint id = 0xFFFFFFFF;
    public uint room = 0;
    public uint type = 0;
    public bool loop = true;
    public string name = "";

    public AmbientScriptProperties Clone()
    {
        AmbientScriptProperties copy = new AmbientScriptProperties();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(AmbientScriptProperties other)
    {
        id = other.id;
        room = other.room;
        type = other.type;
        loop = other.loop;
        name = other.name;
    }
}
