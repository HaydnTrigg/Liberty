namespace Liberty.Engine.Meshes;

public readonly record struct VMeshGroup(uint MaterialCrc, ushort StartVertex, ushort EndVertex, ushort IndexCount);
