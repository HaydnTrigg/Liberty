using System;
namespace Liberty.Client.Flight;

public abstract class ClientFuseAction : FuseAction
{
    public ClientEquippedObject Owner
    {
        get => field ?? throw new InvalidOperationException("The fuse action has no owner.");
        set;
    }

    internal static Vector ReadVector(IniFileReader ini)
    {
        Vector offset = default;
        offset.X = ini.GetValueFloat(0);
        offset.Y = ini.GetValueFloat(1);
        offset.Z = ini.GetValueFloat(2);
        return offset;
    }
}
