using System.Collections.Generic;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class CompactLedgeGenerator
{
	private PointHash _pointHash;

	private VectorList<PolygonPoint> _points = new VectorList<PolygonPoint>();
	private int _pointCount;
	private int _triangleCount;
	private Dictionary<TriangleEdge, CompactEdge> _compactEdges;

	private VectorList<Triangle> _originalTriangles;

	public CompactLedgeGenerator()
	{
	}

	public CompactLedge GenerateCompactLedge(VectorList<Triangle> triangles)
	{
		_originalTriangles = triangles;
		_triangleCount = triangles.Count();

		int hashSize = 16;
		while (hashSize < (_triangleCount * 3) / 2)
		{
			hashSize = hashSize << 1;
		}
		_pointHash = new PointHash(hashSize);

		{
			int triangleIndex;
			for (triangleIndex = 0; triangleIndex < _triangleCount; triangleIndex++)
			{
				Triangle triangle = triangles.ElementAt(triangleIndex);
				triangle.Index = triangleIndex;

				int edgeIndex;
				TriangleEdge edge = triangle.Edges[0];
				for (edgeIndex = 0; edgeIndex < 3; edge = edge.Next, edgeIndex++)
				{
					if (_pointHash.FindPoint(edge.StartPoint) == null)
					{
						edge.StartPoint.CompactIndex = _pointCount;
						_pointCount++;
						_pointHash.AddPoint(edge.StartPoint);

						_points.Add(edge.StartPoint);
					}
				}
			}
		}

		FloatPoint[] points = new FloatPoint[_pointCount];
		for (int pointIndex = 0; pointIndex < _pointCount; pointIndex++)
		{
			ref FloatPoint compactPoint = ref points[pointIndex];
			compactPoint.HesseValue = 0.0f;
			compactPoint.Set(in _points.ElementAt(pointIndex).BasePoint);
		}
		CompactLedge compactLedge = new CompactLedge(_triangleCount, points, 0);

		_compactEdges = new Dictionary<TriangleEdge, CompactEdge>(hashSize * 4);
		{
			int triangleIndex;
			for (triangleIndex = 0; triangleIndex < _triangleCount; triangleIndex++)
			{
				Triangle triangle = triangles.ElementAt(triangleIndex);

				CompactTriangle compactTriangle = compactLedge.GetTriangle(triangleIndex);

				if (triangle.PiercedTriangle != null)
				{
					compactTriangle.SetPierceIndex(triangle.PiercedTriangle.Index);
				}
				else
				{
					PhysicsLog.Info("no valid pierce index!? Probably a backside triangle...\n");
				}

				compactTriangle.SetMaterialIndex(0);

				{
					int edgeIndex;
					TriangleEdge edge = triangle.Edges[0];
					for (edgeIndex = 0; edgeIndex < 3; edge = edge.Next, edgeIndex++)
					{
						CompactEdge compactEdge = compactTriangle.GetEdge(edgeIndex);
						compactEdge.SetStartPointIndex(edge.StartPoint.CompactIndex);

						_compactEdges.Add(edge, compactEdge);
					}
				}
			}
		}
		{
			int triangleIndex;
			for (triangleIndex = 0; triangleIndex < _triangleCount; triangleIndex++)
			{
				int edgeIndex;
				Triangle triangle = triangles.ElementAt(triangleIndex);
				CompactTriangle compactTriangle = compactLedge.GetTriangle(triangleIndex);

				TriangleEdge edge = triangle.Edges[0];
				for (edgeIndex = 0; edgeIndex < 3; edge = edge.Next, edgeIndex++)
				{
					CompactEdge compactEdge = compactTriangle.GetEdge(edgeIndex);
					TriangleEdge opposite = edge.Opposite;
					compactEdge.SetOpposite(opposite != null ? _compactEdges.GetValueOrDefault(opposite) : null);
				}
			}
		}

		return compactLedge;
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		int triangleIndex;

		for (triangleIndex = 0; triangleIndex < _triangleCount; triangleIndex++)
		{
			Triangle triangle = _originalTriangles.ElementAt(triangleIndex);
			triangle.CalculateHesse();
		}

		_points.Clear();
		_pointHash = null;

		_compactEdges = null;
	}
}
