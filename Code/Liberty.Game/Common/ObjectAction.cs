namespace Liberty.Game.Common;

public abstract class ObjectAction
{
    public abstract bool Update(float delta);

    public ObjectAction()
    {
    }

    public virtual string? GetId()
    {
        return "";
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}
