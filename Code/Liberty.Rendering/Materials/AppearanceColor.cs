using Vector4 = System.Numerics.Vector4;

namespace Liberty.Rendering.Materials;

public readonly record struct AppearanceColor(Vector4 Color, float Opacity);
