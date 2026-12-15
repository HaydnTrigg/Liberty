namespace Liberty.Graphics.FixedFunction;

internal readonly record struct DepthStencilKey(bool DepthEnable, bool DepthWrite, CompareFunction DepthFunction, bool StencilEnable, StencilOperation Fail,
    StencilOperation DepthFail, StencilOperation Pass, CompareFunction Function, byte ReadMask, byte WriteMask);
