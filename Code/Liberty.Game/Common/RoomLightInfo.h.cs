
namespace Liberty.Game.Common;

public partial class RoomLightInfo
{
    public Csys csys = new();
    public Vector dir;
    public global::Liberty.Engine.Thorn.D3DLight d3dLight;
    public byte lightGroup;
}
