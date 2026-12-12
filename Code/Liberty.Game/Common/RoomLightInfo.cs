namespace Liberty.Game.Common;

public class RoomLightInfo
{
    public Csys Csys = new();
    public Vector Direction;
    public global::Liberty.Engine.Thorn.D3DLight D3dLight;
    public byte LightGroup;

    public RoomLightInfo()
    {
        Clear();
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void Clear()
    {
        Csys.SetIdentity();
        Direction = new Vector(0.0f, 0.0f, -1.0f);
        LightGroup = 0;
    }
}
