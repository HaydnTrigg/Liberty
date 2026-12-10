
namespace Liberty.Game.Server;

public partial class CAccount
{
    public string name = "";
    public string id = "";
    public StdList<string> characters = new();
    public bool locked;
    public bool enabled;
    public bool admin;
    public StdVector<uint> clients = new();
}
