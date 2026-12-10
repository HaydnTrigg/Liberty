using System;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;

namespace Liberty.Rendering.Meshes;

internal sealed class SphereMeshPatch
{
    private static readonly Vector[] Corners = MakeCorners();

    private int vertexCount;

    public VertexBufferDescription Vertices { get; } = new() { Format = VertexFormat.Xyz | VertexFormat.Normal | (1u << VertexFormat.TextureCountShift) };

    public ushort[] Indices { get; private set; } = [];

    public void Tessellate(float radius, int level)
    {
        int segments = 1 << (level / 2);
        int points = segments + 1;
        int count = points * points + ((level % 2) != 0 ? segments * segments : 0);
        byte[] positions = new byte[count * 12];
        byte[] normals = new byte[count * 12];
        byte[] coordinates = new byte[count * 8];
        Span<Vector> positionSpan = MemoryMarshal.Cast<byte, Vector>(positions.AsSpan());
        Span<Vector> normalSpan = MemoryMarshal.Cast<byte, Vector>(normals.AsSpan());
        Span<float> coordinateSpan = MemoryMarshal.Cast<byte, float>(coordinates.AsSpan());
        vertexCount = 0;
        Indices = new ushort[6 << level];
        int index = 0;
        float step = 1.0f / segments;
        float v = 0.0f;

        if ((level % 2) != 0)
        {
            float halfStep = step * 0.5f;
            int rows = 2 * points - 1;
            for (int row = 0; row < rows; row++)
            {
                RowEnds(v, out Vector left, out Vector right);
                left *= InverseLength(left.X, left.Z, left.Y);
                right *= InverseLength(right.Z, right.Y, right.X);
                bool middleRow = (row % 2) != 0;
                float u = middleRow ? halfStep : 0.0f;
                for (int column = middleRow ? segments : points; column > 0; column--)
                {
                    AddVertex(left, right, u, v, radius, positionSpan, normalSpan, coordinateSpan);
                    u = Step(u, step);
                }
                v = Step(v, halfStep);
            }

            for (int row = 0; row < segments; row++)
            {
                int top = row * rows;
                for (int column = 0; column < segments; column++)
                {
                    ushort topLeft = (ushort)(top + column);
                    ushort topRight = (ushort)(top + column + 1);
                    ushort middle = (ushort)(top + points + column);
                    ushort bottomLeft = (ushort)(top + rows + column);
                    ushort bottomRight = (ushort)(top + rows + column + 1);
                    Add(ref index, topLeft, topRight, middle);
                    Add(ref index, topRight, bottomRight, middle);
                    Add(ref index, bottomRight, bottomLeft, middle);
                    Add(ref index, bottomLeft, topLeft, middle);
                }
            }
        }
        else
        {
            for (int row = 0; row < points; row++)
            {
                RowEnds(v, out Vector left, out Vector right);
                left *= InverseLength(left.Z, left.Y, left.X);
                right *= InverseLength(right.Z, right.Y, right.X);
                float u = 0.0f;
                for (int column = 0; column < points; column++)
                {
                    AddVertex(left, right, u, v, radius, positionSpan, normalSpan, coordinateSpan);
                    u = Step(u, step);
                }
                v = Step(v, step);
            }

            for (int row = 0; row < segments; row++)
            {
                int top = row * points;
                for (int column = 0; column < segments; column++)
                {
                    ushort topLeft = (ushort)(top + column);
                    ushort topRight = (ushort)(top + column + 1);
                    ushort bottomLeft = (ushort)(top + points + column);
                    ushort bottomRight = (ushort)(top + points + column + 1);
                    if (((row + column) % 2) != 0)
                    {
                        Add(ref index, topLeft, topRight, bottomLeft);
                        Add(ref index, topRight, bottomRight, bottomLeft);
                    }
                    else
                    {
                        Add(ref index, topLeft, bottomRight, bottomLeft);
                        Add(ref index, topLeft, topRight, bottomRight);
                    }
                }
            }
        }

        Vertices.VertexCount = vertexCount;
        Vertices.Positions = new VertexItem(positions, 12, 12, default, vertexCount);
        Vertices.Normals = new VertexItem(normals, 12, 12, default, vertexCount);
        Vertices.MapCoordinates[0] = new VertexItem(coordinates, 8, 8, default, vertexCount);
    }

    private void AddVertex(in Vector left, in Vector right, float u, float v, float radius, Span<Vector> positions, Span<Vector> normals, Span<float> coordinates)
    {
        float t = 1.0f - u;
        Vector normal = new(left.X * t + right.X * u, left.Y * t + right.Y * u, left.Z * t + right.Z * u);
        normal *= InverseLength(normal.Z, normal.Y, normal.X);
        positions[vertexCount] = new Vector(normal.X * radius, normal.Y * radius, normal.Z * radius);
        normals[vertexCount] = normal;
        coordinates[vertexCount * 2] = u;
        coordinates[vertexCount * 2 + 1] = v;
        vertexCount++;
    }

    private void Add(ref int index, ushort a, ushort b, ushort c)
    {
        Indices[index++] = a;
        Indices[index++] = b;
        Indices[index++] = c;
    }

    private static void RowEnds(float v, out Vector left, out Vector right)
    {
        float w = 1.0f - v;
        left = new Vector(Corners[0].X * w + Corners[2].X * v, Corners[0].Y * w + Corners[2].Y * v, Corners[0].Z * w + Corners[2].Z * v);
        right = new Vector(Corners[1].X * w + Corners[3].X * v, Corners[1].Y * w + Corners[3].Y * v, Corners[1].Z * w + Corners[3].Z * v);
    }

    private static float InverseLength(float a, float b, float c) => 1.0f / MathF.Sqrt(a * a + b * b + c * c);

    private static float Step(float coordinate, float step)
    {
        coordinate += step;
        return coordinate > 1.0f ? 1.0f : coordinate;
    }

    private static Vector[] MakeCorners()
    {
        float corner = (float)(1.0 / Math.Sqrt(3.0));
        return [new(-corner, -corner, corner), new(corner, -corner, corner), new(-corner, corner, corner), new(corner, corner, corner)];
    }
}
