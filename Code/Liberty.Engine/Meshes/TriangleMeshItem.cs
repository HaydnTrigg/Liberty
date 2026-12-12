namespace Liberty.Engine.Meshes;

public readonly record struct TriangleMeshItem(byte[]? Data, int Size, int Count, uint[]? Indices);
