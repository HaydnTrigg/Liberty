using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class Triangle : IIntrusiveListElement<Triangle>
{
	public Triangle? Next;
	public Triangle? Previous;
	public Triangle? OtherSide;
	public Triangle? PiercedTriangle;

	public struct TriangleFlags
	{
		public bool IsBackside;
	}
	public TriangleFlags Flags;

	public readonly TriangleEdge[] Edges;

	public FloatPoint Hesse;
	public int Index;

	Triangle? IIntrusiveListElement<Triangle>.Next { get => Next; set => Next = value; }
	Triangle? IIntrusiveListElement<Triangle>.Previous { get => Previous; set => Previous = value; }

	public void CalculateHesse()
	{
		PolygonPoint startPoint, nextPoint, previousPoint;

		startPoint = this.Edges[0].StartPoint;
		nextPoint = this.Edges[0].Next.StartPoint;
		previousPoint = this.Edges[0].Previous.StartPoint;

		this.Hesse.CalculateHesse(in startPoint.BasePoint, in previousPoint.BasePoint, in nextPoint.BasePoint);
		this.Hesse.NormalizeHesse();
	}

	public Triangle(PolygonPoint firstPoint, PolygonPoint secondPoint, PolygonPoint thirdPoint)
	{
		Next = Previous = OtherSide = null;
		PiercedTriangle = null;
		Flags.IsBackside = false;
		Edges = [new TriangleEdge(this, firstPoint), new TriangleEdge(this, secondPoint), new TriangleEdge(this, thirdPoint)];
	}
}
