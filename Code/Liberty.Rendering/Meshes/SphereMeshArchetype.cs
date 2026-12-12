using Liberty.Engine.Meshes;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public sealed class SphereMeshArchetype : IMaterialHookUp
{
    private const int AtmosphereSide = 6;

    private const string AtmosphereType = "AtmosphereMaterial";

    private const int ScaleOption = 8;

    private readonly MaterialLibrary? _library;

    internal SphereMeshArchetype(SphereMeshData data, MaterialLibrary library)
    {
        Data = data;
        Materials = new IMaterial?[data.SideMaterialIds.Length];
        if (Materials.Length == 0)
        {
            return;
        }
        _library = library;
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
        if (_library == null)
        {
            return false;
        }
        bool missing = false;
        for (int side = 0; side < Materials.Length; side++)
        {
            Materials[side] = _library.FindMaterial(Data.SideMaterialIds[side]);
            missing |= Materials[side] == null;
        }
        return !missing;
    }

    void IMaterialHookUp.HookUp()
    {
        HookUp();
    }
}
