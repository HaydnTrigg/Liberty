using System.Diagnostics;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class ConvexPolygonSurfaceBuilder
{
	protected ObjectPolygonTetra? Tetras;
	protected CompactLedge? Ledge;
	protected PointHash PolygonPointHash;

	public CompactLedge? GetAndRemoveCompactLedge()
	{
		CompactLedge? ledge;
		ledge = Ledge;
		Ledge = null;
		return ledge;
	}

	protected ConvexPolygonSurfaceBuilder(PolygonTemplate polygonTemplate)
	{
		this.PolygonPointHash = new PointHash(8);
		this.Tetras = new ObjectPolygonTetra(polygonTemplate);
		this.Ledge = null;
		this.InitializeSurfaceManagerPolygon(this.Tetras);
	}

	protected ConvexPolygonSurfaceBuilder(LedgePolygonSoupTemplate soupTemplate)
	{
		this.Tetras = null;
		this.Ledge = null;
		this.PolygonPointHash = new PointHash(8);

		int templateTriangleIndex = 0;
		VectorList<Triangle> triangles = new VectorList<Triangle>();
		VectorList<PolygonSurface> surfaces = new VectorList<PolygonSurface>();
		for (int triangleIndex = 0; triangleIndex < 1; triangleIndex++, templateTriangleIndex++)
		{
			PolygonPoint[] newPoints = new PolygonPoint[3];
			for (int cornerIndex = 0; cornerIndex < 3; cornerIndex++)
			{
				PolygonPoint lookupPoint = new PolygonPoint();
				lookupPoint.BasePoint.Set(in soupTemplate.Triangles[templateTriangleIndex].Points[cornerIndex]);

				PolygonPoint? newPoint = PolygonPointHash.FindPoint(lookupPoint);
				if (newPoint == null)
				{
					newPoint = new PolygonPoint();
					newPoint.BasePoint.Set(in lookupPoint.BasePoint);
					PolygonPointHash.AddPoint(newPoint);
				}
				newPoints[cornerIndex] = newPoint;
			}

			Triangle doubleTriangle = ObjectPolygonTetra.GenerateDoubleTriangle(newPoints[0], newPoints[1], newPoints[2]);

			doubleTriangle.PiercedTriangle = doubleTriangle.OtherSide;
			Debug.Assert(doubleTriangle.OtherSide != null);
			doubleTriangle.OtherSide.PiercedTriangle = doubleTriangle;
			PolygonSurface surface = new PolygonSurface();

			triangles.Add(doubleTriangle);
			triangles.Add(doubleTriangle.OtherSide);
			surfaces.Add(surface);
		}

		CompactLedge ledge;
		{
			CompactLedgeGenerator ledgeGenerator = new CompactLedgeGenerator(triangles);
			ledge = ledgeGenerator.GenerateCompactLedge();
			ledgeGenerator.Delete();
		}
		{
			surfaces.Clear();
			triangles.Clear();
		}

		this.Ledge = ledge;

		return;
	}

	private void InitializeSurfaceManagerPolygon(ObjectPolygonTetra tetras)
	{
		string? error = tetras.MakeTriangles();

		if (error != null)
		{
			this.Tetras = null;
			this.Ledge = null;
			return;
		}

		Triangle? triangle;
		for (triangle = tetras.Triangles.First; triangle != null; triangle = triangle.Next)
		{
			triangle.CalculateHesse();
		}
		tetras.InsertPierceInfo();

		CompactLedge ledge;
		{
			VectorList<Triangle> triangles = new VectorList<Triangle>();
			FillListWithAllTriangles(tetras, triangles);
			{
				CompactLedgeGenerator ledgeGenerator = new CompactLedgeGenerator(triangles);
				ledge = ledgeGenerator.GenerateCompactLedge();
				ledgeGenerator.Delete();
			}
		}

		this.Ledge = ledge;
	}

	private static void FillListWithAllTriangles(ObjectPolygonTetra tetras, VectorList<Triangle> triangles)
	{
		Triangle? triangle;
		for (triangle = tetras.Triangles.First; triangle != null; triangle = triangle.Next)
		{
			if (triangle.Flags.IsBackside) continue;
			triangles.Add(triangle);
		}
	}

	internal static CompactLedge? ConvertTemplateToLedge(PolygonTemplate polygonTemplate)
	{
		ConvexPolygonSurfaceBuilder builder = new ConvexPolygonSurfaceBuilder(polygonTemplate);
		CompactLedge? ledge = builder.GetAndRemoveCompactLedge();

		return (ledge);
	}

	internal static CompactLedge? ConvertLedgePolygonSoupTemplateToLedge(LedgePolygonSoupTemplate soupTemplate)
	{
		ConvexPolygonSurfaceBuilder builder = new ConvexPolygonSurfaceBuilder(soupTemplate);
		CompactLedge? ledge = builder.GetAndRemoveCompactLedge();
		return (ledge);
	}
}
