using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class Surface2DTriangle : IIntrusiveListElement<Surface2DTriangle>
{
	public Surface2DTriangle? Next;
	public Surface2DTriangle? Previous;

	public FixedArray3<int> PointNumbers;

	Surface2DTriangle? IIntrusiveListElement<Surface2DTriangle>.Next { get => Next; set => Next = value; }
	Surface2DTriangle? IIntrusiveListElement<Surface2DTriangle>.Previous { get => Previous; set => Previous = value; }

	public Surface2DTriangle(int firstPointNumber, int secondPointNumber, int thirdPointNumber)
	{
		PointNumbers[0] = firstPointNumber;
		PointNumbers[1] = secondPointNumber;
		PointNumbers[2] = thirdPointNumber;
	}
}
