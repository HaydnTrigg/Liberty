using System.Runtime.InteropServices;

namespace Liberty.Rendering.Materials;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct MaterialAnimationDelta(float Duration, float UOffset, float VOffset, float UScale, float VScale);
