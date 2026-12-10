
namespace Liberty.Client;

public partial class IClientImpl : IClient, IChatClient
{
    public IClientImpl()
    {
        unknown08 = 0;
    }

    public uint unknown08;
}

public static partial class Globals
{
    public static IClientImpl Client = new();
}
