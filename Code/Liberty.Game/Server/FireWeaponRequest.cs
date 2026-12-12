namespace Liberty.Game.Server;

public class FireWeaponRequest
{
    public FireWeaponRequest()
    {
        Object = 0;
        Target = new Vector(float.MaxValue, float.MaxValue, float.MaxValue);
    }

    public uint Object;
    public Vector Target;
    public global::System.Collections.Generic.List<ushort> HardpointIds = new();
}
