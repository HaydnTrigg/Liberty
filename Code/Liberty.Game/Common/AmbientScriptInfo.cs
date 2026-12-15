namespace Liberty.Game.Common;

public class AmbientScriptInfo
{
    public AmbientScriptType Type;
    public string? Name;
    public uint Priority;

    public AmbientScriptInfo()
    {
        Clear();
    }

    protected virtual void Destruct()
    {
        Destroy();
    }

    public void Delete() => Destruct();

    public void Clear()
    {
        Type = AmbientScriptType.None;
        Name = null;
        Priority = 0;
    }

    public void Destroy()
    {
        HeapStrings.Free(ref Name);
    }
}
