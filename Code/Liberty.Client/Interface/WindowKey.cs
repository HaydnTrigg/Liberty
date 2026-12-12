namespace Liberty.Client.Interface;

public struct WindowKey
{
    public WindowKey()
    {
        Released = false;
        Down = false;
    }

    public bool Released;

    public bool Down;
}
