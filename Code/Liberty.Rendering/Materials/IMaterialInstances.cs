namespace Liberty.Rendering.Materials;

public interface IMaterialInstances
{
    bool TryGetRootValue(nint instance, out Appearance.AppearanceValue value);

    bool TryGetAppearanceColor(nint instance, out AppearanceColor color);

    IWireframe? FindWireframe(nint instance);

    IMeshEdges? FindMeshEdges(nint instance);
}
