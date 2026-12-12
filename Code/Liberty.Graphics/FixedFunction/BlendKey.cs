namespace Liberty.Graphics.FixedFunction;

internal readonly record struct BlendKey(bool Enable, uint Source, uint Destination, uint Operation, uint WriteMask);
