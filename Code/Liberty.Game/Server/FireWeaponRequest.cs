namespace Liberty.Game.Server;

public class FireWeaponRequest
{
    public FireWeaponRequest()
    {
        Object = ObjectId.None;
        Target = new Vector(float.MaxValue, float.MaxValue, float.MaxValue);
    }

    public ObjectId Object;
    public Vector Target;
    public global::System.Collections.Generic.List<ushort> HardpointIds = new();
}
