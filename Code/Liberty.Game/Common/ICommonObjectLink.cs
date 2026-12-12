namespace Liberty.Game.Common;

public interface ICommonObjectLink
{
    CommonObjectLink Link { get; }

    ref GameObject? CommonObject => ref Link.CommonObject;

    void SetCommonObject(GameObject? @object)
    {
        CommonObject = @object;
    }

    GameObject? GetCommonObject()
    {
        return CommonObject;
    }
}
