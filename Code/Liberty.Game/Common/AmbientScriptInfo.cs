namespace Liberty.Game.Common;

public class AmbientScriptInfo
{
    public uint Type;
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
        Type = 0;
        Name = null;
        Priority = 0;
    }

    public void Destroy()
    {
        HeapStrings.Free(ref Name);
    }

    internal const uint Ambient = 1;

    internal const uint Traffic = 2;

    internal const uint Once = 3;
}
