using System.Diagnostics;
using System;
using System.Collections.Generic;
using Liberty.Physics.Collisions;
using Liberty.Physics.ConvexHulls;
using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal static class PointSoupSurfaceBuilder
{
	internal static CompactLedge? s_singleTriangleLedge;

	private record struct PointPairKey
	{
		public ushort FirstPointIndex;
		public ushort SecondPointIndex;
	}

	private static int FindPointIndex(FloatPoint[] points, int count, in FloatPoint point)
	{
		int pointIndex;

		for (pointIndex = 0; pointIndex < count; pointIndex++)
		{
			if (
				points[pointIndex].Coordinates[0] == point.Coordinates[0] &&
				points[pointIndex].Coordinates[1] == point.Coordinates[1] &&
				points[pointIndex].Coordinates[2] == point.Coordinates[2])
			{
				return (pointIndex);
			}
		}

		return (0);
	}

	private static int FindLineIndex(LineTemplate[] lines,
		int count,
		int startPointIndex,
		int endPointIndex,
		ref sbyte reverse)
	{
		int lineIndex;

		for (lineIndex = 0; lineIndex < count; lineIndex++)
		{
			if (
				(startPointIndex == lines[lineIndex].PointIndices[0])
				&& (endPointIndex == lines[lineIndex].PointIndices[1])
			)
			{
				reverse = 0;
				return ((ushort)lineIndex);
			}
			if (
				(startPointIndex == lines[lineIndex].PointIndices[1])
				&& (endPointIndex == lines[lineIndex].PointIndices[0])
			)
			{
				reverse = 1;
				return (lineIndex);
			}
		}

		return (0);
	}

	private static PolygonTemplate PlanesToTemplate(VectorList<FloatPoint> points,
		VectorList<PointSoupPlane> planes)
	{
		PolygonTemplate polygonTemplate = new PolygonTemplate();

		int objectVertexCount = points.Count();

		polygonTemplate.PointCount = 0;
		polygonTemplate.Points = new FloatPoint[objectVertexCount];

		int index;
		for (index = 0; index < objectVertexCount; index++)
		{
			FloatPoint point = points.ElementAt(index);

			if (FindPointIndex(polygonTemplate.Points, polygonTemplate.PointCount, in point) == 0)
			{
				polygonTemplate.Points[polygonTemplate.PointCount].Set(in point);
				polygonTemplate.PointCount++;
			}
		}

		HashSet<PointPairKey>? lineKeys = new HashSet<PointPairKey>(points.Count() * 2);
		VectorList<PointPairKey> uniqueLines = new VectorList<PointPairKey>();

		int faceCount = planes.Count();

		polygonTemplate.SurfaceCount = faceCount;
		polygonTemplate.Surfaces = new SurfaceTemplate[faceCount];
		for (index = 0; index < faceCount; index++) polygonTemplate.Surfaces[index] = new SurfaceTemplate();

		polygonTemplate.LineCount = 0;

		for (index = 0; index < faceCount; index++)
		{
			PointSoupPlane plane = planes.ElementAt(index);

			int faceVertexCount = plane.Points.Count();

			polygonTemplate.Surfaces[index].LineCount = faceVertexCount;

			for (int vertexIndex = 0; vertexIndex < faceVertexCount; vertexIndex++)
			{
				FloatPoint point;

				ushort startPointIndex, endPointIndex;

				point = plane.Points.ElementAt(vertexIndex);
				startPointIndex = (ushort)FindPointIndex(polygonTemplate.Points, polygonTemplate.PointCount, in point);

				if (vertexIndex + 1 == faceVertexCount)
				{
					point = plane.Points.ElementAt(0);
				}
				else
				{
					point = plane.Points.ElementAt(vertexIndex + 1);
				}
				endPointIndex = (ushort)FindPointIndex(polygonTemplate.Points, polygonTemplate.PointCount, in point);

				PointPairKey lineKey = default;
				if (endPointIndex < startPointIndex)
				{
					lineKey.FirstPointIndex = startPointIndex;
					lineKey.SecondPointIndex = endPointIndex;
				}
				else
				{
					lineKey.FirstPointIndex = endPointIndex;
					lineKey.SecondPointIndex = startPointIndex;
				}

				if (lineKeys.Add(lineKey))
				{
					PointPairKey newLine = default;
					newLine.FirstPointIndex = startPointIndex;
					newLine.SecondPointIndex = endPointIndex;
					uniqueLines.Add(newLine);

					polygonTemplate.LineCount++;
				}
			}
		}

		lineKeys = null;

		polygonTemplate.Lines = new LineTemplate[polygonTemplate.LineCount];
		for (index = 0; index < uniqueLines.Count(); index++)
		{
			PointPairKey line = uniqueLines.ElementAt(index);
			polygonTemplate.Lines[index].PointIndices[0] = line.FirstPointIndex;
			polygonTemplate.Lines[index].PointIndices[1] = line.SecondPointIndex;
		}

		for (index = 0; index < faceCount; index++)
		{
			PointSoupPlane plane;

			plane = planes.ElementAt(index);

			polygonTemplate.Surfaces[index].Normal.Set(in plane.Normal);
			polygonTemplate.Surfaces[index].LineIndices = new ushort[polygonTemplate.Surfaces[index].LineCount];
			polygonTemplate.Surfaces[index].LineReversed = new sbyte[polygonTemplate.Surfaces[index].LineCount];

			int vertexCount = polygonTemplate.Surfaces[index].LineCount;
			ushort[]? vertexIndices = new ushort[vertexCount + 1];

			int vertexIndex;
			for (vertexIndex = 0; vertexIndex < vertexCount; vertexIndex++)
			{
				FloatPoint point;

				point = plane.Points.ElementAt(vertexIndex);
				vertexIndices[vertexIndex] = (ushort)FindPointIndex(polygonTemplate.Points, polygonTemplate.PointCount, in point);
			}
			vertexIndices[vertexIndex] = vertexIndices[0];

			for (int surfaceLineIndex = 0; surfaceLineIndex < vertexCount; surfaceLineIndex++)
			{
				sbyte reverse = 0;
				int lineIndex = FindLineIndex(polygonTemplate.Lines, polygonTemplate.LineCount,
					vertexIndices[surfaceLineIndex], vertexIndices[surfaceLineIndex + 1], ref reverse);
				polygonTemplate.Surfaces[index].LineIndices[surfaceLineIndex] = (ushort)lineIndex;
				polygonTemplate.Surfaces[index].LineReversed[surfaceLineIndex] = (sbyte)((reverse * (-1)) + 1);
			}

			vertexIndices = null;
		}

		return (polygonTemplate);
	}

	private static bool HasSkippedPoint(VectorList<int> pointIndices, sbyte[] skipList)
	{
		for (int entryIndex = 0; entryIndex < pointIndices.Count(); entryIndex++)
		{
			if (skipList[pointIndices.ElementAt(entryIndex)] != 0)
			{
				return true;
			}
		}
		return false;
	}

	private static CompactLedge? TryBuildConvexLedgeFromQhullResult(VectorList<FloatPoint> points, ref bool skipPoint, sbyte[] skipList, sbyte[] useList)
	{
		skipPoint = false;

		VectorList<PointSoupPlane> planes = new VectorList<PointSoupPlane>();
		VectorList<int> pointIndices = new VectorList<int>();

		Facet? facet;
		for (facet = Qhull.State.FacetList; facet != null && facet.Next != null; facet = facet.Next)
		{
			PointSoupPlane plane = new PointSoupPlane();
			planes.Add(plane);
			for (int axis = 0; axis < Qhull.Dimension; axis++)
			{
				plane.Normal.Coordinates[axis] = (float)(facet.Normal[axis]);
			}

			Vertex? vertex;
			QhullSet? vertices;
			vertices = Qhull.GetFacet3DVertices(facet);
			pointIndices.RemoveAll();
			vertex = null;
			if (vertices != null) for (int vertexSlot = 0; (vertex = (Vertex?)vertices.Elements[vertexSlot++].Value) != null;)
			{
				int pointIndex = Qhull.GetPointId(vertex.Point);
				pointIndices.Add(pointIndex);
				plane.Points.Add(points.ElementAt(pointIndex));
				useList[pointIndex]++;
			}
			float areaSum = plane.GetAreaSize();
			float squaredEdgeLengthSum = plane.GetSquaredLengthOfAllEdges();

			if (areaSum < 0)
			{
				plane.Normal.Multiply(-1);
				areaSum *= -1;
			}

			if (areaSum < 0.5 * NumericLimits.MinEdgeLength * MathF.Sqrt(squaredEdgeLengthSum)
				&& !HasSkippedPoint(pointIndices, skipList))
			{
				float maxSquaredDistance = (float)(-1.0);
				int firstExtremeIndex = 0;
				int secondExtremeIndex = 0;
				for (int vertexIndex = 0; vertexIndex < pointIndices.Count(); vertexIndex++)
				{
					FloatPoint candidatePoint = plane.Points.ElementAt(vertexIndex);
					float squaredDistance = plane.Points.ElementAt(0).SquaredDistanceTo(in candidatePoint);
					if (squaredDistance > maxSquaredDistance)
					{
						firstExtremeIndex = vertexIndex;
						maxSquaredDistance = squaredDistance;
					}
				}
				maxSquaredDistance = (float)(-1.0);
				{
					for (int vertexIndex = 0; vertexIndex < pointIndices.Count(); vertexIndex++)
					{
						skipPoint = true;
						FloatPoint candidatePoint = plane.Points.ElementAt(vertexIndex);
						float squaredDistance = plane.Points.ElementAt(firstExtremeIndex).SquaredDistanceTo(in candidatePoint);
						if (squaredDistance > maxSquaredDistance)
						{
							secondExtremeIndex = vertexIndex;
							maxSquaredDistance = squaredDistance;
						}
					}
				}
				{
					for (int vertexIndex = 0; vertexIndex < pointIndices.Count(); vertexIndex++)
					{
						if (vertexIndex != secondExtremeIndex && vertexIndex != firstExtremeIndex)
						{
							int interiorPointIndex = pointIndices.ElementAt(vertexIndex);
							skipList[interiorPointIndex]++;

							break;
						}
					}
				}
			}

			Qhull.SetTemporaryFree(ref vertices);
		}

		CompactLedge? compactLedge = null;
		if (!skipPoint)
		{
			PolygonTemplate polygonTemplate = PlanesToTemplate(points, planes);
			compactLedge = ConvexPolygonSurfaceBuilder.ConvertTemplateToLedge(polygonTemplate);
		}

		return compactLedge;
	}

	private static CompactLedge? ConvertPointSoupToCompactLedgeWithQhull(VectorList<FloatPoint> inputPoints)
	{
		int dimension = 3;

		VectorList<FloatPoint> points = new VectorList<FloatPoint>(inputPoints.Count());
		double[][] qhullPoints = new double[inputPoints.Count()][];
		{
			IndexedPointHash pointHash = new IndexedPointHash(1024);
			int uniqueCount = 0;
			for (int inputIndex = 0; inputIndex < inputPoints.Count(); inputIndex++)
			{
				FloatPoint point = inputPoints.ElementAt(inputIndex);
				if (pointHash.FindPoint(in point) != null)
				{
					continue;
				}
				pointHash.AddPoint(in point);
				points.Add(point);
				qhullPoints[uniqueCount] = new double[dimension];
				qhullPoints[uniqueCount][0] = point.Coordinates[0];
				qhullPoints[uniqueCount][1] = point.Coordinates[1];
				qhullPoints[uniqueCount][2] = point.Coordinates[2];
				uniqueCount++;
			}
		}

		int pointCount = points.Count();
		sbyte[] skipList = new sbyte[pointCount];
		sbyte[] useList = new sbyte[pointCount];

		CompactLedge? ledge = null;
		bool tryUnjumbled = true;
		bool qhullAllocated = false;
		for (float joggleEpsilon = 1e-12f; joggleEpsilon < 0.02f;)
		{
			QhullError exitCode = QhullError.None;
			if (tryUnjumbled)
			{
				if (qhullAllocated) Qhull.FreeQhull(false);
				exitCode = Qhull.NewQhull(pointCount, qhullPoints, Qhull.RealMax);
				qhullAllocated = true;
			}
			if (exitCode != QhullError.None || !tryUnjumbled)
			{
				if (qhullAllocated) Qhull.FreeQhull(false);
				exitCode = Qhull.NewQhull(pointCount, qhullPoints, Qhull.RoundJoggle(joggleEpsilon));
				qhullAllocated = true;
				if (exitCode != QhullError.None)
				{
					joggleEpsilon = (joggleEpsilon + 1e-12f) * 1.2f;
					tryUnjumbled = false;
					continue;
				}
			}

			bool skipPoint = false;

			useList.AsSpan(0, pointCount).Clear();
			skipList.AsSpan(0, pointCount).Clear();
			ledge = TryBuildConvexLedgeFromQhullResult(points, ref skipPoint, skipList, useList);

			if (ledge != null)
			{
				IndexedPointHash pointHash = new IndexedPointHash(1024);

				{
					for (int pointIndex = 0; pointIndex < points.Count(); pointIndex++)
					{
						pointHash.AddPoint(in points.Elements[pointIndex]);
					}
				}

				int ledgePointCount = ledge.GetPointCount();

				{
					for (int pointIndex = 0; pointIndex < ledgePointCount; pointIndex++)
					{
						ref FloatPoint compactPoint = ref ledge.GetPoint(pointIndex);
						FloatPoint? associatedPoint = pointHash.FindPoint(in compactPoint);

						if (associatedPoint != null)
						{
							compactPoint.HesseValue = associatedPoint.Value.HesseValue;
						}
					}
				}

				break;
			}

			{
				int keptCount = 0;
				for (int pointIndex = 0; pointIndex < pointCount; pointIndex++)
				{
					if (useList[pointIndex] != 0 && skipList[pointIndex] == 0)
					{
						qhullPoints[keptCount][0] = qhullPoints[pointIndex][0];
						qhullPoints[keptCount][1] = qhullPoints[pointIndex][1];
						qhullPoints[keptCount][2] = qhullPoints[pointIndex][2];
						points.Elements[keptCount] = points.Elements[pointIndex];
						keptCount++;
					}
				}
				points.ElementCount = (ushort)keptCount;
				if (pointCount == keptCount)
				{
					joggleEpsilon = (joggleEpsilon + 1e-12f) * 1.2f;
					tryUnjumbled = false;
				}
				pointCount = keptCount;
				if (pointCount == 3)
				{
					ledge = ConvertPointSoupToCompactLedge(points);
				}
				if (pointCount <= 3)
				{
					break;
				}
			}
		}

		{
			Qhull.FreeQhull(false);
			Qhull.ResetMemory();

		}
		return ledge;
	}

	public static void Cleanup()
	{
		s_singleTriangleLedge = null;
	}

	public static CompactLedge? ConvertTriangleToCompactLedge(in FloatPoint firstPoint, in FloatPoint secondPoint, in FloatPoint thirdPoint)
	{
		if (s_singleTriangleLedge == null)
		{
			TriangleTemplate[] triangleTemplates = new TriangleTemplate[1];

			triangleTemplates[0].Points[0].Set(0, 0, 1);
			triangleTemplates[0].Points[1].Set(0, 1, 0);
			triangleTemplates[0].Points[2].Set(0, 0, -1);

			LedgePolygonSoupTemplate soupTemplate = new LedgePolygonSoupTemplate { Triangles = triangleTemplates };
			s_singleTriangleLedge = ConvexPolygonSurfaceBuilder.ConvertLedgePolygonSoupTemplateToLedge(soupTemplate);
		}

		FloatPoint normal = default; normal.SetPerpendicularToThreePoints(in firstPoint, in secondPoint, in thirdPoint);
		if (normal.SquaredLength() < NumericLimits.DoubleResolution) return null;

		Debug.Assert(s_singleTriangleLedge != null);
		CompactLedge ledge = s_singleTriangleLedge.Clone();

		ledge.GetPoint(0).Set(in firstPoint);
		ledge.GetPoint(1).Set(in secondPoint);
		ledge.GetPoint(2).Set(in thirdPoint);
		return ledge;
	}

	public static CompactLedge? ConvertPointSoupToCompactLedge(VectorList<FloatPoint> points)
	{
		int pointCount = points.Count();

		CompactLedge? ledge = null;
		if (pointCount == 3)
		{
			ledge = ConvertTriangleToCompactLedge(in points.Elements[0], in points.Elements[1], in points.Elements[2]);
		}
		else if (pointCount > 3)
		{
			ledge = ConvertPointSoupToCompactLedgeWithQhull(points);
		}
		return ledge;
	}
}
