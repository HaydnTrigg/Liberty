using System.Runtime.CompilerServices;

namespace Liberty.Graphics.FixedFunction;

[InlineArray(FixedFunctionConstants.Lights)]
internal struct LightArray
{
    private LightConstants _element;
}
