namespace Liberty.Client.Flight;

public abstract class ClientFuseAction : FuseAction
{
    public ClientFuseAction()
    {
        Owner = null;
    }

    public ClientEquippedObject? Owner;

    internal static Vector ReadVector(IniFileReader ini)
    {
        Vector offset = default;
        offset.X = ini.GetValueFloat(0);
        offset.Y = ini.GetValueFloat(1);
        offset.Z = ini.GetValueFloat(2);
        return offset;
    }
}
