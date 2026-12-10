
namespace Liberty.Game.Common;

public partial class RoomPropInfo
{
    public string? templateName;
    public string? name;
    public int category;
    public Csys csys = new();
    public bool thornFlag2;
    public bool thornFlag4;
    public bool fog;
    public bool hardpoint;
    public byte lightGroup;
    public sbyte sortGroup;
    public uint renderType;
    public string? loadout;
    public uint priority;
    public bool runningLights;
}
