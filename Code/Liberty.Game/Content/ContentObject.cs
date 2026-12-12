namespace Liberty.Game.Content;

public abstract class ContentObject
{
    public abstract void HandleMessage(int message, object? data);

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}
