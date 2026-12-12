namespace Liberty.Graphics.FixedFunction;

internal readonly record struct RasterizerKey(uint FillMode, uint CullMode, int DepthBias);
