namespace Liberty.Game.Content.Comms;

public abstract class GcsHandler
{
    public abstract void Handle(int message, object? data);
}
