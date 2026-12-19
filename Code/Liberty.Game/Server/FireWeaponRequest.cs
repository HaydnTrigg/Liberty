using System.Collections.Generic;

namespace Liberty.Game.Server;

public class FireWeaponRequest
{
    public FireWeaponRequest()
    {
        Target = new Vector(float.MaxValue, float.MaxValue, float.MaxValue);
    }

    public ObjectId Object;
    public Vector Target;
    public List<ushort> HardpointIds = new();
}
