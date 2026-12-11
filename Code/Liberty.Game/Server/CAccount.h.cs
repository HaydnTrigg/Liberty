
namespace Liberty.Game.Server;

public partial class CAccount
{
    public string name = "";
    public string id = "";
    public global::System.Collections.Generic.List<string> characters = new();
    public bool locked;
    public bool enabled;
    public bool admin;
    public global::System.Collections.Generic.List<uint> clients = new();
}
