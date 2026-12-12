namespace Liberty.Graphics.FixedFunction;

internal readonly record struct DepthStencilKey(bool DepthEnable, bool DepthWrite, uint DepthFunction, bool StencilEnable, uint Fail, uint DepthFail,
    uint Pass, uint Function, byte ReadMask, byte WriteMask);
