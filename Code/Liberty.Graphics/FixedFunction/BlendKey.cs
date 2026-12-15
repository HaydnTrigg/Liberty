namespace Liberty.Graphics.FixedFunction;

internal readonly record struct BlendKey(bool Enable, BlendFactor Source, BlendFactor Destination, BlendOperation Operation, uint WriteMask);
