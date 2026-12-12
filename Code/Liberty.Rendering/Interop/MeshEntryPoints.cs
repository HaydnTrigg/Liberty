using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Interop;

public static class MeshEntryPoints
{
    public const int MeshInterface = 1;

    public const int RenderableInterface = 2;

    public const int HookUpInterface = 4;

    public const int PartInterface = 8;

    public const int SphereInterface = 16;

    public const int WireInterface = 32;

    internal static object? AnswerObject(object? value, int iface)
    {
        if (value is TriangleMeshInstance instance && (iface & (MeshInterface | RenderableInterface)) != 0)
        {
            value = instance.Archetype;
        }
        return value != null && (Interfaces(value) & iface) != 0 ? value : null;
    }

    internal static int InterfaceOf(string interfaceName) => interfaceName switch
    {
        "IMesh" => MeshInterface,
        "IRenderableMesh" => RenderableInterface,
        "IMatHookUp" => HookUpInterface,
        "IVMeshLibrary" => PartInterface,
        "ISphereMesh" => SphereInterface,
        "IVMeshWire" => WireInterface,
        _ => 0,
    };

    private static int Interfaces(object? value) => value switch
    {
        VMeshPart => MeshInterface | RenderableInterface | HookUpInterface | PartInterface,
        TriangleMeshArchetype => MeshInterface | RenderableInterface | HookUpInterface,
        TriangleMeshInstance or SphereMeshArchetype => HookUpInterface,
        SphereMeshInstance => HookUpInterface | SphereInterface,
        VMeshWireframe => WireInterface,
        _ => 0,
    };
}
