using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.SurfaceManagers;

internal sealed class CompactSurfaceReader
{
	private const int NodeSize = 28;
	private const int LedgeSize = 16;
	private const int TriangleSize = 16;
	private const int EdgeSize = 4;
	private const int PointSize = 16;

	private readonly byte[] _image;
	private readonly List<(CompactLedgeTreeNode node, int ledgeOffset)> _nodeLedges = new();
	private readonly Dictionary<int, CompactLedgeTreeNode> _nodes = new();
	private readonly Dictionary<int, CompactLedge> _ledges = new();

	private CompactSurfaceReader(byte[] image)
	{
		_image = image;
	}

	public static CompactSurface Read(ReadOnlySpan<byte> image)
	{
		return new CompactSurfaceReader(image.ToArray()).ReadSurface();
	}

	private int ReadInt(int offset) => BinaryPrimitives.ReadInt32LittleEndian(_image.AsSpan(offset));
	private uint ReadUint(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(_image.AsSpan(offset));
	private float ReadFloat(int offset) => BinaryPrimitives.ReadSingleLittleEndian(_image.AsSpan(offset));

	private FloatTriple ReadPoint3(int offset)
	{
		FloatTriple point = default;
		point.Coordinates[0] = ReadFloat(offset);
		point.Coordinates[1] = ReadFloat(offset + 4);
		point.Coordinates[2] = ReadFloat(offset + 8);
		return point;
	}

	private CompactSurface ReadSurface()
	{
		CompactSurface surface = new CompactSurface();
		surface.MassCenter = ReadPoint3(0);
		surface.RotationInertia = ReadPoint3(12);
		surface.UpperLimitRadius = ReadFloat(24);
		surface.MaxFactorSurfaceDeviation = ReadUint(28) & 0xff;
		surface.SetCompactLedgeTreeRoot(ReadNode(ReadInt(32)));

		FloatPoint[] points = ReadPoints(out int firstPointOffset);
		foreach ((CompactLedgeTreeNode node, int ledgeOffset) in _nodeLedges)
		{
			node.SetCompactLedge(ReadLedge(ledgeOffset, points, firstPointOffset));
		}
		return surface;
	}

	private CompactLedgeTreeNode ReadNode(int offset)
	{
		CompactLedgeTreeNode node = new CompactLedgeTreeNode();
		_nodes.Add(offset, node);
		int offsetRightNode = ReadInt(offset);
		int offsetCompactLedge = ReadInt(offset + 4);
		node.Center = ReadPoint3(offset + 8);
		node.Radius = ReadFloat(offset + 20);
		for (int direction = 0; direction < CompactLedge.BoundingBoxDirectionCount; direction++)
		{
			node.BoxSizes[direction] = _image[offset + 24 + direction];
		}
		if (offsetCompactLedge != 0)
		{
			_nodeLedges.Add((node, offset + offsetCompactLedge));
		}
		if (offsetRightNode != 0)
		{
			node.SetSons(ReadNode(offset + NodeSize), ReadNode(offset + offsetRightNode));
		}
		return node;
	}

	private FloatPoint[] ReadPoints(out int firstPointOffset)
	{
		int start = int.MaxValue, end = int.MinValue;
		foreach ((_, int ledgeOffset) in _nodeLedges)
		{
			int pointCount = CountPoints(ledgeOffset);
			if (pointCount == 0) continue;
			int ledgePointsOffset = ledgeOffset + ReadInt(ledgeOffset);
			start = Math.Min(start, ledgePointsOffset);
			end = Math.Max(end, ledgePointsOffset + pointCount * PointSize);
		}
		firstPointOffset = start;
		if (start > end)
		{
			return Array.Empty<FloatPoint>();
		}

		FloatPoint[] points = new FloatPoint[(end - start) / PointSize];
		foreach ((_, int ledgeOffset) in _nodeLedges)
		{
			int pointCount = CountPoints(ledgeOffset);
			int ledgePointsOffset = ledgeOffset + ReadInt(ledgeOffset);
			if (pointCount != 0 && (ledgePointsOffset - start) % PointSize != 0)
			{
				throw new InvalidDataException("compact surface: misaligned ledge points");
			}
			for (int pointIndex = 0; pointIndex < pointCount; pointIndex++)
			{
				int offset = ledgePointsOffset + pointIndex * PointSize;
				ref FloatPoint point = ref points[(offset - start) / PointSize];
				point.Coordinates[0] = ReadFloat(offset);
				point.Coordinates[1] = ReadFloat(offset + 4);
				point.Coordinates[2] = ReadFloat(offset + 8);
				point.HesseValue = ReadFloat(offset + 12);
			}
		}
		return points;
	}

	private int CountPoints(int ledgeOffset)
	{
		int triangleCount = ReadTriangleCount(ledgeOffset);
		int pointCount = 0;
		for (int triangleIndex = 0; triangleIndex < triangleCount; triangleIndex++)
		{
			for (int edgeIndex = 0; edgeIndex < 3; edgeIndex++)
			{
				uint edgeBits = ReadUint(EdgeOffset(ledgeOffset, triangleIndex, edgeIndex));
				pointCount = Math.Max(pointCount, (int)(edgeBits & 0xffff) + 1);
			}
		}
		return pointCount;
	}

	private int ReadTriangleCount(int ledgeOffset) => BinaryPrimitives.ReadInt16LittleEndian(_image.AsSpan(ledgeOffset + 12));

	private static int EdgeOffset(int ledgeOffset, int triangle, int edge) => ledgeOffset + LedgeSize + triangle * TriangleSize + (edge + 1) * EdgeSize;

	private CompactLedge ReadLedge(int offset, FloatPoint[] points, int firstPointOffset)
	{
		if (_ledges.TryGetValue(offset, out CompactLedge knownLedge))
		{
			return knownLedge;
		}

		int triangleCount = ReadTriangleCount(offset);
		int firstPointIndex = triangleCount == 0 ? 0 : (offset + ReadInt(offset) - firstPointOffset) / PointSize;
		CompactLedge ledge = new CompactLedge(triangleCount, points, firstPointIndex);
		_ledges.Add(offset, ledge);

		int clientData = ReadInt(offset + 4);
		ledge._hasChildren = (ReadUint(offset + 8) & 0x3) != 0;
		if (ledge._hasChildren)
		{
			ledge.SetLedgeTreeNode(_nodes[offset + clientData], clientData);
		}
		else
		{
			ledge.SetClientData(clientData);
		}

		for (int triangleIndex = 0; triangleIndex < triangleCount; triangleIndex++)
		{
			CompactTriangle triangle = ledge.GetTriangle(triangleIndex);
			uint triangleBits = ReadUint(offset + LedgeSize + triangleIndex * TriangleSize);
			if ((triangleBits & 0xfff) != triangleIndex)
			{
				throw new InvalidDataException("compact surface: a triangle's index is not its position");
			}
			triangle.SetPierceIndex((int)((triangleBits >> 12) & 0xfff));
			triangle.SetMaterialIndex((int)((triangleBits >> 24) & 0x7f));
			triangle.SetIsVirtual((triangleBits >> 31) != 0);
			for (int edgeIndex = 0; edgeIndex < 3; edgeIndex++)
			{
				CompactEdge edge = triangle.GetEdge(edgeIndex);
				uint edgeBits = ReadUint(EdgeOffset(offset, triangleIndex, edgeIndex));
				edge.SetStartPointIndex((int)(edgeBits & 0xffff));
				edge.SetIsVirtual((edgeBits >> 31) != 0);

				int edgeSlot = triangleIndex * 4 + 1 + edgeIndex + (((int)(edgeBits << 1)) >> 17);
				int oppositeTriangle = edgeSlot >> 2;
				int oppositeEdge = (edgeSlot & 3) - 1;
				if (edgeSlot >= 0 && oppositeEdge >= 0 && oppositeTriangle < triangleCount)
				{
					edge.SetOpposite(ledge.GetTriangle(oppositeTriangle).GetEdge(oppositeEdge));
				}
			}
		}
		return ledge;
	}
}
