namespace Liberty.Graphics.FixedFunction;

internal readonly record struct RasterizerKey(FillMode FillMode, CullMode CullMode, int DepthBias);
