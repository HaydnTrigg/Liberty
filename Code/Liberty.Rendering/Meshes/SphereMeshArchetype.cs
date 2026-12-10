using Liberty.Engine.Meshes;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class SphereMeshArchetype : IMatHookUp
{
    private const int AtmosphereSide = 6;
    private const string AtmosphereType = "AtmosphereMaterial";
    private const int ScaleOption = 8;

    private readonly MaterialLibrary? library;

    internal SphereMeshArchetype(SphereMeshData data, MaterialLibrary library)
    {
        Data = data;
        Materials = new IMaterial?[data.SideMaterialIds.Length];
        if (Materials.Length == 0)
        {
            return;
        }
        this.library = library;
        HookUp();
        if (Materials.Length > AtmosphereSide && Materials[AtmosphereSide] is IMaterial atmosphere && atmosphere.TypeName == AtmosphereType &&
            atmosphere.OptionCount > ScaleOption)
        {
            atmosphere.GetOptionValue(ScaleOption, out MaterialOptionValue scale);
            data.AtmosphereScale = scale.Floats.X;
        }
    }

    public SphereMeshData Data { get; }

    internal IMaterial?[] Materials { get; }

    public bool HookUp()
    {
        if (library == null)
        {
            return false;
        }
        bool missing = false;
        for (int side = 0; side < Materials.Length; side++)
        {
            Materials[side] = library.FindMaterial(Data.SideMaterialIds[side]);
            missing |= Materials[side] == null;
        }
        return !missing;
    }

    GraphicsResult IMatHookUp.HookUp() => HookUp() ? GraphicsResult.Ok : GraphicsResult.Failed;
}
