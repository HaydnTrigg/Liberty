using System.Runtime.InteropServices;

namespace Liberty.Rendering.Materials;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct MaterialAnimationKey(float UOffset, float VOffset, float UScale, float VScale);
