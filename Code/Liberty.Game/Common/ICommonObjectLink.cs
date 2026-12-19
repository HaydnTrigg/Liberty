namespace Liberty.Game.Common;

public interface ICommonObjectLink
{
    CommonObjectLink Link { get; }

    GameObject? CommonObject
    {
        get => Link.CommonObject;
        set => Link.CommonObject = value;
    }

    void SetCommonObject(GameObject? @object)
    {
        CommonObject = @object;
    }

    GameObject? GetCommonObject()
    {
        return CommonObject;
    }
}
