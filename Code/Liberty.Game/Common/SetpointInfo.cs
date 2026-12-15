using System;

namespace Liberty.Game.Common;

public class SetpointInfo
{
    public string? Name;


    public Csys Csys = new();
    public SetpointProperties Properties = new();

    public SetpointInfo()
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
        Name = null;
        Csys.SetIdentity();
        Properties.Clear();
    }

    public void Destroy()
    {
        HeapStrings.Free(ref Name);
        Clear();
    }
}
