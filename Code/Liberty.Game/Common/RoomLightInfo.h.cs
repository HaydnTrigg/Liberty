
namespace Liberty.Game.Common;

public partial class RoomLightInfo
{
    public Csys csys = new();
    public Vector dir;
    public byte[] d3dLight = new byte[104];
    public byte lightGroup;
}
