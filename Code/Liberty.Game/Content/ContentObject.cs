namespace Liberty.Game.Content;

public abstract class ContentObject
{
    public abstract void HandleMessage(ControllerMessage message);

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}
