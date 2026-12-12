namespace Liberty.Rendering.Materials;

public readonly record struct MaterialOption(MaterialOptionFlags Flags, string Name, string Description, MaterialOptionValue Default, MaterialOptionValue Minimum, MaterialOptionValue Maximum);
