namespace Liberty.Rendering.Materials;

public readonly record struct MaterialOption(string Name, string Description, MaterialOptionValue Default, MaterialOptionValue Minimum, MaterialOptionValue Maximum, bool IsAddressV = false);
