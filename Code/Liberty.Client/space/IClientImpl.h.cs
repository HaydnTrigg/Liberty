
namespace Liberty.Client;

public partial class IClientImpl : IClient, IChatClient
{
    public IClientImpl()
    {
    }
}

public static partial class Globals
{
    public static IClientImpl Client = new();
}
