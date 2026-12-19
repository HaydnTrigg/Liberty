using System;
using Liberty.Files.Ini;
namespace Liberty.Client.Flight;

public abstract class ClientFuseAction : FuseAction
{
    public ClientEquippedObject Owner
    {
        get => field ?? throw new InvalidOperationException("The fuse action has no owner.");
        set;
    }

    internal static Vector ReadVector(IniReader ini)
    {
        Vector offset = default;
        offset.X = ini.GetFloat(0);
        offset.Y = ini.GetFloat(1);
        offset.Z = ini.GetFloat(2);
        return offset;
    }
}
