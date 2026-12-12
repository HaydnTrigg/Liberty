namespace Liberty.Game.Common;

public class CommonObjectLink
{
    public CommonObjectLink()
    {
        CommonObject = null;
    }

    public GameObject? CommonObject;

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}
