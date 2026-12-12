namespace Liberty.Client.Interface;

public abstract class ServerFilterBase
{
    public abstract bool Matches(ServerInfo? server);
}
