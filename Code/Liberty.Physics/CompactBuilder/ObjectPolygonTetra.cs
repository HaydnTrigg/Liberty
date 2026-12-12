using System.Collections.Generic;
using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class ObjectPolygonTetra
{
	public PolygonTemplate TemplatePolygon;

	public IntrusiveList<Triangle> Triangles = new IntrusiveList<Triangle>();

	public PolygonPoint[] Points;
	public int PointCount;

	public const float CrossingEpsilon = 0.0001f;
	public const float CrossingEpsilonSquared = (CrossingEpsilon * CrossingEpsilon);

	public const float MaxPiercingDotProduct = -1E-6f;

	public static float SumSquaredSideLengths(Surface2DPoint baseStart, Surface2DPoint baseEnd, Surface2DPoint apex)
	{
		return apex.BasePoint.SquaredDistanceTo(in baseStart.BasePoint) + apex.BasePoint.SquaredDistanceTo(in baseEnd.BasePoint);
	}

	public static void CheckForOpposite(Dictionary<(PolygonPoint, PolygonPoint), TriangleEdge> edgesByPoints, PolygonPoint startPoint, PolygonPoint endPoint, TriangleEdge edge)
	{
		(PolygonPoint, PolygonPoint) pointPair = startPoint._serialNumber < endPoint._serialNumber ? (startPoint, endPoint) : (endPoint, startPoint);
		TriangleEdge oppositeEdge = edgesByPoints.GetValueOrDefault(pointPair);
		if (oppositeEdge == null)
		{
			edgesByPoints.Add(pointPair, edge);
		}
		else
		{
			edge.Opposite = oppositeEdge;
			oppositeEdge.Opposite = edge;
		}
	}

	public static void LinkTriangleEdges(Triangle triangle)
	{
		int edgeIndex;
		for (edgeIndex = 0; edgeIndex < 3; edgeIndex++)
		{
			triangle.Edges[edgeIndex].Triangle = triangle;
			triangle.Edges[edgeIndex].Opposite = triangle.Edges[edgeIndex].FindOtherSideEdge();
		}
	}

	public ObjectPolygonTetra(PolygonTemplate templatePolygon)
	{
		this.TemplatePolygon = templatePolygon;

		this.PointCount = templatePolygon.PointCount;
		this.Points = new PolygonPoint[this.PointCount];
		int pointIndex;
		for (pointIndex = 0; pointIndex < this.PointCount; pointIndex++)
		{
			this.Points[pointIndex] = new PolygonPoint();
			ref FloatPoint templatePoint = ref templatePolygon.Points[pointIndex];
			this.Points[pointIndex].BasePoint.Set(in templatePoint);
		}

		TemplatePolygon = null;
	}

	public string MakeTriangles()
	{
		SurfaceTemplate surfaceTemplate;
		PolygonPoint firstCorner, secondCorner, thirdCorner;
		Triangle triangle;
		Dictionary<(PolygonPoint, PolygonPoint), TriangleEdge> edgesByPoints;
		PolygonTemplate polygonTemplate = TemplatePolygon;
		int edgeCount;

		edgeCount = 6 * (polygonTemplate.PointCount - 2);
		edgesByPoints = new Dictionary<(PolygonPoint, PolygonPoint), TriangleEdge>(edgeCount);
		{
			int remainingSurfaces;
			int surfaceIndex;
			TriangleEdge edge;
			for (remainingSurfaces = polygonTemplate.SurfaceCount - 1, surfaceIndex = 0; remainingSurfaces >= 0; remainingSurfaces--, surfaceIndex++)
			{
				surfaceTemplate = polygonTemplate.Surfaces[surfaceIndex];
				Surface2D surface2D = new Surface2D(this, surfaceTemplate);
				string error = surface2D.CalculateLineRepresentation();
				if (error != null)
				{
					PhysicsLog.Info($"make_triangles:calc_line_representation: {error}\n");
					return "No 2d representation";
				}
				error = surface2D.CalculateTriangleRepresentation();
				if (error != null)
				{
					PhysicsLog.Info($"make_triangles:calc_triangle_representation: {error}\n");
					return "no 3d representation";
				}

				Surface2DTriangle planeTriangle;

				for (planeTriangle = surface2D.Triangles.First; planeTriangle != null; planeTriangle = planeTriangle.Next)
				{
					firstCorner = this.Points[planeTriangle.PointNumbers[2]];
					secondCorner = this.Points[planeTriangle.PointNumbers[1]];
					thirdCorner = this.Points[planeTriangle.PointNumbers[0]];

					{
						ref FloatPoint normal = ref surfaceTemplate.Normal;
						FloatPoint firstSide = default, secondSide = default;
						firstSide.Subtract(in secondCorner.BasePoint, in firstCorner.BasePoint);
						secondSide.Subtract(in thirdCorner.BasePoint, in firstCorner.BasePoint);
						FloatPoint crossProduct = default;
						crossProduct.CalculateCrossProduct(in firstSide, in secondSide);
						float orientation = crossProduct.DotProduct(in normal);
						if (orientation < 0.0f)
						{
							PolygonPoint swapped = thirdCorner;
							thirdCorner = secondCorner;
							secondCorner = swapped;
						}
					}

					triangle = new Triangle();
					this.Triangles.Insert(triangle);
					triangle.Flags.IsBackside = false;

					edge = triangle.Edges[0];

					edge.StartPoint = firstCorner;
					edge.Triangle = triangle;
					edge.Next = triangle.Edges[1];
					edge.Previous = triangle.Edges[2];
					CheckForOpposite(edgesByPoints, firstCorner, secondCorner, edge);

					edge = triangle.Edges[1];
					edge.StartPoint = secondCorner;
					edge.Triangle = triangle;
					edge.Next = triangle.Edges[2];
					edge.Previous = triangle.Edges[0];
					CheckForOpposite(edgesByPoints, secondCorner, thirdCorner, edge);

					edge = triangle.Edges[2];
					edge.StartPoint = thirdCorner;
					edge.Triangle = triangle;
					edge.Next = triangle.Edges[0];
					edge.Previous = triangle.Edges[1];
					CheckForOpposite(edgesByPoints, thirdCorner, firstCorner, edge);
				}
				surface2D = null;
			}
			edgesByPoints = null;
		}

		Triangle frontTriangle;
		for (frontTriangle = this.Triangles.First; frontTriangle != null; frontTriangle = frontTriangle.Next)
		{
			triangle = new Triangle();
			this.Triangles.Insert(triangle);
			triangle.Flags.IsBackside = true;
			triangle.OtherSide = frontTriangle;
			frontTriangle.OtherSide = triangle;

			int edgeIndex;
			for (edgeIndex = 2; edgeIndex >= 0; edgeIndex--)
			{
				TriangleEdge edge = triangle.Edges[edgeIndex];
				edge.StartPoint = frontTriangle.Edges[edgeIndex].Next.StartPoint;
				edge.Triangle = triangle;
				edge.Next = triangle.Edges[(edgeIndex + 2) % 3];
				edge.Previous = triangle.Edges[(edgeIndex + 1) % 3];
				TriangleEdge opposite = edge.FindOtherSideEdge().Opposite.FindOtherSideEdge();
				if (opposite != null)
				{
					edge.Opposite = opposite;
					opposite.Opposite = edge;
				}
			}
		}
		return null;
	}

	public static Triangle GenerateDoubleTriangle(PolygonPoint firstPoint, PolygonPoint secondPoint, PolygonPoint thirdPoint)
	{
		Triangle frontTriangle = new Triangle();
		Triangle backTriangle = new Triangle();

		TriangleEdge frontFirstEdge = frontTriangle.Edges[0];
		TriangleEdge frontSecondEdge = frontTriangle.Edges[1];
		TriangleEdge frontThirdEdge = frontTriangle.Edges[2];

		TriangleEdge backFirstEdge = backTriangle.Edges[0];
		TriangleEdge backSecondEdge = backTriangle.Edges[1];
		TriangleEdge backThirdEdge = backTriangle.Edges[2];

		frontFirstEdge.Next = frontSecondEdge; frontFirstEdge.Previous = frontThirdEdge; frontFirstEdge.StartPoint = firstPoint; frontFirstEdge.Triangle = frontTriangle;
		frontSecondEdge.Next = frontThirdEdge; frontSecondEdge.Previous = frontFirstEdge; frontSecondEdge.StartPoint = secondPoint; frontSecondEdge.Triangle = frontTriangle;
		frontThirdEdge.Next = frontFirstEdge; frontThirdEdge.Previous = frontSecondEdge; frontThirdEdge.StartPoint = thirdPoint; frontThirdEdge.Triangle = frontTriangle;

		backFirstEdge.Next = backThirdEdge; backFirstEdge.Previous = backSecondEdge; backFirstEdge.StartPoint = secondPoint; backFirstEdge.Triangle = backTriangle;
		backSecondEdge.Next = backFirstEdge; backSecondEdge.Previous = backThirdEdge; backSecondEdge.StartPoint = thirdPoint; backSecondEdge.Triangle = backTriangle;
		backThirdEdge.Next = backSecondEdge; backThirdEdge.Previous = backFirstEdge; backThirdEdge.StartPoint = firstPoint; backThirdEdge.Triangle = backTriangle;

		frontTriangle.OtherSide = backTriangle; backTriangle.OtherSide = frontTriangle;

		LinkTriangleEdges(frontTriangle); LinkTriangleEdges(backTriangle);

		frontTriangle.CalculateHesse();
		backTriangle.CalculateHesse();
		return frontTriangle;
	}

	public void InsertPierceInfo()
	{
		{
			Triangle triangle;
			for (triangle = Triangles.First; triangle != null; triangle = triangle.Next)
			{
				triangle.PiercedTriangle = null;
			}
		}

		{
			Triangle triangle;
			for (triangle = Triangles.First; triangle != null; triangle = triangle.Next)
			{
				if (triangle.Flags.IsBackside) continue;
				if (triangle.PiercedTriangle != null) continue;

				Triangle candidate;
				Triangle bestCandidate = null;
				float minDotProduct = MaxPiercingDotProduct;
				for (candidate = Triangles.First; candidate != null; candidate = candidate.Next)
				{
					if (candidate.Flags.IsBackside) continue;
					float dotProduct = triangle.Hesse.DotProduct(in candidate.Hesse);
					if (dotProduct < minDotProduct)
					{
						minDotProduct = dotProduct;
						bestCandidate = candidate;
					}
				}

				triangle.PiercedTriangle = bestCandidate;
				bestCandidate.PiercedTriangle = triangle;
			}
		}
	}
}
