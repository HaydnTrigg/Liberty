using System;
using System.Runtime.InteropServices;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Meshes;

internal sealed class SphereMeshPatch
{
    private static readonly Vector[] s_corners = MakeCorners();

    private int _vertexCount;

    public VertexBufferDescription Vertices { get; } = new() { Format = VertexFormat.Xyz | VertexFormat.Normal | VertexFormat.Texture1 };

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
        _vertexCount = 0;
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
                    AddTriangle(ref index, topLeft, topRight, middle);
                    AddTriangle(ref index, topRight, bottomRight, middle);
                    AddTriangle(ref index, bottomRight, bottomLeft, middle);
                    AddTriangle(ref index, bottomLeft, topLeft, middle);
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
                        AddTriangle(ref index, topLeft, topRight, bottomLeft);
                        AddTriangle(ref index, topRight, bottomRight, bottomLeft);
                    }
                    else
                    {
                        AddTriangle(ref index, topLeft, bottomRight, bottomLeft);
                        AddTriangle(ref index, topLeft, topRight, bottomRight);
                    }
                }
            }
        }

        Vertices.VertexCount = _vertexCount;
        Vertices.Positions = new VertexItem(positions, 12, 12, default, _vertexCount);
        Vertices.Normals = new VertexItem(normals, 12, 12, default, _vertexCount);
        Vertices.MapCoordinates[0] = new VertexItem(coordinates, 8, 8, default, _vertexCount);
    }

    private void AddVertex(in Vector left, in Vector right, float u, float v, float radius, Span<Vector> positions, Span<Vector> normals, Span<float> coordinates)
    {
        float leftWeight = 1.0f - u;
        Vector normal = new(left.X * leftWeight + right.X * u, left.Y * leftWeight + right.Y * u, left.Z * leftWeight + right.Z * u);
        normal *= InverseLength(normal.Z, normal.Y, normal.X);
        positions[_vertexCount] = new Vector(normal.X * radius, normal.Y * radius, normal.Z * radius);
        normals[_vertexCount] = normal;
        coordinates[_vertexCount * 2] = u;
        coordinates[_vertexCount * 2 + 1] = v;
        _vertexCount++;
    }

    private void AddTriangle(ref int index, ushort corner0, ushort corner1, ushort corner2)
    {
        Indices[index++] = corner0;
        Indices[index++] = corner1;
        Indices[index++] = corner2;
    }

    private static void RowEnds(float v, out Vector left, out Vector right)
    {
        float topWeight = 1.0f - v;
        left = new Vector(s_corners[0].X * topWeight + s_corners[2].X * v, s_corners[0].Y * topWeight + s_corners[2].Y * v, s_corners[0].Z * topWeight + s_corners[2].Z * v);
        right = new Vector(s_corners[1].X * topWeight + s_corners[3].X * v, s_corners[1].Y * topWeight + s_corners[3].Y * v, s_corners[1].Z * topWeight + s_corners[3].Z * v);
    }

    private static float InverseLength(float first, float second, float third) => 1.0f / MathF.Sqrt(first * first + second * second + third * third);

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
