namespace Liberty.Game.Common;

public class RoomPropInfo
{
    public string? TemplateName;

    public string? Name;

    public PetalCategory Category;

    public Csys Csys = new();
    public bool LitAmbient;
    public bool LitDynamic;

    public bool Fog;

    public bool Hardpoint;

    public byte LightGroup;
    public sbyte SortGroup;
    public ThornRenderType RenderType;
    public string? Loadout;

    public uint Priority;

    public bool RunningLights;

    public RoomPropInfo()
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
        TemplateName = null;
        Name = null;
        Category = PetalCategory.None;
        Csys.SetIdentity();
        LitAmbient = true;
        LitDynamic = true;
        Fog = true;
        Hardpoint = false;
        LightGroup = 0;
        SortGroup = 0;
        RenderType = ThornRenderType.Model;
        Loadout = null;
        Priority = 0;
        RunningLights = false;
    }

    public void Destroy()
    {
        HeapStrings.Free(ref TemplateName);
        HeapStrings.Free(ref Name);
        HeapStrings.Free(ref Loadout);
    }
}
