
namespace Liberty.Game.Common;

public partial class CharPlaceInfo
{
    public string? name;
    public Csys csys = new();
    public uint occupancy;
    public int posture;
    public byte type;
    public string? startScript;
}
