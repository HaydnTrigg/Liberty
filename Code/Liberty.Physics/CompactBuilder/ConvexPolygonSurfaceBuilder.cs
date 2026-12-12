using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class ConvexPolygonSurfaceBuilder
{
	protected ObjectPolygonTetra Tetras;
	protected CompactLedge Ledge;
	protected PointHash PolygonPointHash;

	public CompactLedge GetAndRemoveCompactLedge()
	{
		CompactLedge ledge;
		ledge = Ledge;
		Ledge = null;
		return ledge;
	}

	protected ConvexPolygonSurfaceBuilder(PolygonTemplate polygonTemplate)
	{
		this.PolygonPointHash = new PointHash(8);
		this.Tetras = new ObjectPolygonTetra(polygonTemplate);
		this.Tetras.TemplatePolygon = polygonTemplate;
		this.Ledge = null;
		this.InitializeSurfaceManagerPolygon();
	}

	protected ConvexPolygonSurfaceBuilder(LedgePolygonSoupTemplate soupTemplate)
	{
		this.Tetras = null;
		this.Ledge = null;
		this.PolygonPointHash = new PointHash(8);

		if (soupTemplate == null) return;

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

				if ((newPoints[cornerIndex] = PolygonPointHash.FindPoint(lookupPoint)) == null)
				{
					newPoints[cornerIndex] = new PolygonPoint();
					newPoints[cornerIndex].BasePoint.Set(in lookupPoint.BasePoint);
					PolygonPointHash.AddPoint(newPoints[cornerIndex]);
				}
			}

			Triangle doubleTriangle = ObjectPolygonTetra.GenerateDoubleTriangle(newPoints[0], newPoints[1], newPoints[2]);

			doubleTriangle.PiercedTriangle = doubleTriangle.OtherSide;
			doubleTriangle.OtherSide.PiercedTriangle = doubleTriangle;
			PolygonSurface surface = new PolygonSurface();

			triangles.Add(doubleTriangle);
			triangles.Add(doubleTriangle.OtherSide);
			surfaces.Add(surface);
		}

		CompactLedge ledge;
		{
			CompactLedgeGenerator ledgeGenerator = new CompactLedgeGenerator();
			ledge = ledgeGenerator.GenerateCompactLedge(triangles);
			ledgeGenerator.Delete();
		}
		{
			surfaces.Clear();
			triangles.Clear();
		}

		this.Ledge = ledge;

		return;
	}

	protected void InitializeSurfaceManagerPolygon()
	{
		string error = this.Tetras.MakeTriangles();

		if (error != null)
		{
			this.Tetras = null;
			this.Ledge = null;
			return;
		}

		Triangle triangle;
		for (triangle = this.Tetras.Triangles.First; triangle != null; triangle = triangle.Next)
		{
			triangle.CalculateHesse();
		}
		this.Tetras.InsertPierceInfo();

		CompactLedge ledge;
		{
			VectorList<Triangle> triangles = new VectorList<Triangle>();
			this.FillListWithAllTriangles(triangles);
			{
				CompactLedgeGenerator ledgeGenerator = new CompactLedgeGenerator();
				ledge = ledgeGenerator.GenerateCompactLedge(triangles);
				ledgeGenerator.Delete();
			}
		}

		this.Ledge = ledge;
	}

	protected void FillListWithAllTriangles(VectorList<Triangle> triangles)
	{
		Triangle triangle;
		for (triangle = this.Tetras.Triangles.First; triangle != null; triangle = triangle.Next)
		{
			if (triangle.Flags.IsBackside) continue;
			triangles.Add(triangle);
		}
	}

	internal static CompactLedge ConvertTemplateToLedge(PolygonTemplate polygonTemplate)
	{
		if (polygonTemplate == null) return (null);

		ConvexPolygonSurfaceBuilder builder = new ConvexPolygonSurfaceBuilder(polygonTemplate);
		CompactLedge ledge = builder.GetAndRemoveCompactLedge();

		return (ledge);
	}

	internal static CompactLedge ConvertLedgePolygonSoupTemplateToLedge(LedgePolygonSoupTemplate soupTemplate)
	{
		if (soupTemplate == null) return (null);

		ConvexPolygonSurfaceBuilder builder = new ConvexPolygonSurfaceBuilder(soupTemplate);
		CompactLedge ledge = builder.GetAndRemoveCompactLedge();
		return (ledge);
	}
}
