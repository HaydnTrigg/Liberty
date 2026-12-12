using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class Surface2DLine : IIntrusiveListElement<Surface2DLine>
{
	public Surface2DLine Next;
	public Surface2DLine Previous;

	public Surface2DPoint StartPoint;
	public Surface2DPoint EndPoint;

	public float DeltaX;
	public float DeltaY;

	Surface2DLine IIntrusiveListElement<Surface2DLine>.Next { get => Next; set => Next = value; }
	Surface2DLine IIntrusiveListElement<Surface2DLine>.Previous { get => Previous; set => Previous = value; }

	public Surface2DLine(Surface2DPoint startPoint, Surface2DPoint endPoint)
	{
		StartPoint = startPoint;
		EndPoint = endPoint;

		if (startPoint != null && endPoint != null)
		{
			this.DeltaX = endPoint.BasePoint.Coordinates[0] - startPoint.BasePoint.Coordinates[0];
			this.DeltaY = endPoint.BasePoint.Coordinates[1] - startPoint.BasePoint.Coordinates[1];
		}
	}

	public bool PointLiesToTheLeft(in FloatPoint point)
	{
		float hesseDistance = this.HesseDistanceToPoint(in point);
		if (hesseDistance <= NumericLimits.DoubleEpsilon) return false;
		return true;
	}

	public bool HasPoints(Surface2DPoint firstPoint, Surface2DPoint secondPoint = null)
	{
		if (secondPoint == null)
		{
			if ((StartPoint == firstPoint) || (EndPoint == firstPoint)) return true;
			return false;
		}

		if ((StartPoint == firstPoint) && (EndPoint == secondPoint)) return true;
		if ((EndPoint == firstPoint) && (StartPoint == secondPoint)) return true;
		return false;
	}

	public float DistanceToPoint(in FloatPoint point)
	{
		float squaredLength = DeltaY * DeltaY + DeltaX * DeltaX;
		if (squaredLength < NumericLimits.DoubleEpsilon)
		{
			float offsetX = this.StartPoint.BasePoint.Coordinates[0] - point.Coordinates[0];
			float offsetY = this.StartPoint.BasePoint.Coordinates[1] - point.Coordinates[1];
			return offsetX * offsetX + offsetY * offsetY;
		}

		float hesseDistance = DeltaY * (StartPoint.BasePoint.Coordinates[0] - point.Coordinates[0]) +
			DeltaX * (point.Coordinates[1] - StartPoint.BasePoint.Coordinates[1]);

		return hesseDistance / MathF.Sqrt(squaredLength);
	}

	public float HesseDistanceToPoint(in FloatPoint point)
	{
		float hesseDistance = DeltaY * (StartPoint.BasePoint.Coordinates[0] - point.Coordinates[0]) +
			DeltaX * (point.Coordinates[1] - StartPoint.BasePoint.Coordinates[1]);

		return hesseDistance;
	}

	public bool PointLiesInInterval(in FloatPoint point)
	{
		float lineAbsDelta = MathF.Abs(DeltaX);
		if (lineAbsDelta > NumericLimits.DoubleEpsilon)
		{
			int directionSign = (DeltaX > 0) ? 1 : -1;
			float pointDelta = (point.Coordinates[0] - StartPoint.BasePoint.Coordinates[0]) * directionSign;
			if (pointDelta > ObjectPolygonTetra.CrossingEpsilon && pointDelta < lineAbsDelta - ObjectPolygonTetra.CrossingEpsilon)
			{
				return true;
			}
			return false;
		}

		lineAbsDelta = MathF.Abs(DeltaY);
		if (lineAbsDelta > NumericLimits.DoubleEpsilon)
		{
			int directionSign = (DeltaY > 0) ? 1 : -1;
			float pointDelta = (point.Coordinates[1] - StartPoint.BasePoint.Coordinates[1]) * directionSign;
			if (pointDelta > ObjectPolygonTetra.CrossingEpsilon && pointDelta < lineAbsDelta - ObjectPolygonTetra.CrossingEpsilon)
			{
				return true;
			}
			return false;
		}

		return false;
	}

	public bool OverlapsWithLine(Surface2DLine otherLine)
	{
		const float OverlapEpsilon = 1E-8f;
		Surface2DLine thisLine = this;

		float lineAbsDelta = MathF.Abs(DeltaX);
		if (lineAbsDelta > OverlapEpsilon)
		{
			float thisLower, thisHigher;
			if (DeltaX > 0.0f)
			{
				thisLower = thisLine.StartPoint.BasePoint.Coordinates[0];
				thisHigher = thisLine.EndPoint.BasePoint.Coordinates[0];
			}
			else
			{
				thisLower = thisLine.EndPoint.BasePoint.Coordinates[0];
				thisHigher = thisLine.StartPoint.BasePoint.Coordinates[0];
			}
			thisLower += OverlapEpsilon;
			thisHigher -= OverlapEpsilon;
			float otherStart = otherLine.StartPoint.BasePoint.Coordinates[0];
			float otherEnd = otherLine.EndPoint.BasePoint.Coordinates[0];

			if (((otherStart <= thisLower) && (otherEnd <= thisLower)) ||
				((otherStart >= thisHigher) && (otherEnd >= thisHigher)))
			{
				return false;
			}
			return true;
		}

		lineAbsDelta = MathF.Abs(DeltaY);
		if (lineAbsDelta > OverlapEpsilon)
		{
			float thisLower, thisHigher;
			if (DeltaY > 0.0f)
			{
				thisLower = thisLine.StartPoint.BasePoint.Coordinates[1];
				thisHigher = thisLine.EndPoint.BasePoint.Coordinates[1];
			}
			else
			{
				thisLower = thisLine.EndPoint.BasePoint.Coordinates[1];
				thisHigher = thisLine.StartPoint.BasePoint.Coordinates[1];
			}
			thisLower += OverlapEpsilon;
			thisHigher -= OverlapEpsilon;
			float otherStart = otherLine.StartPoint.BasePoint.Coordinates[1];
			float otherEnd = otherLine.EndPoint.BasePoint.Coordinates[1];

			if (((otherStart <= thisLower) && (otherEnd <= thisLower)) ||
				((otherStart >= thisHigher) && (otherEnd >= thisHigher)))
			{
				return false;
			}
			return true;
		}

		return otherLine.PointLiesInInterval(in thisLine.StartPoint.BasePoint);
	}

	public bool IsCrossingLine(Surface2DLine otherLine)
	{
		Surface2DLine thisLine = this;

		const float DeterminantEpsilon = 0.000000001f;

		float determinant = otherLine.DeltaX * thisLine.DeltaY - thisLine.DeltaX * otherLine.DeltaY;
		if (MathF.Abs(determinant) < DeterminantEpsilon)
		{
			if (MathF.Abs(thisLine.DistanceToPoint(in otherLine.StartPoint.BasePoint)) < ObjectPolygonTetra.CrossingEpsilonSquared)
			{
				if (thisLine.OverlapsWithLine(otherLine))
				{
					return true;
				}
				else
				{
					return false;
				}
			}
			else
			{
				return false;
			}
		}

		if ((thisLine.StartPoint == otherLine.EndPoint) ||
			(thisLine.StartPoint == otherLine.StartPoint) ||
			(thisLine.EndPoint == otherLine.StartPoint) ||
			(thisLine.EndPoint == otherLine.EndPoint))
		{
			return false;
		}

		float originDeltaX = otherLine.StartPoint.BasePoint.Coordinates[0] - thisLine.StartPoint.BasePoint.Coordinates[0];
		float originDeltaY = otherLine.StartPoint.BasePoint.Coordinates[1] - thisLine.StartPoint.BasePoint.Coordinates[1];

		float leftBorder, rightBorder;
		if (determinant > 0.0f)
		{
			leftBorder = 0.0f;
			rightBorder = determinant;
		}
		else
		{
			leftBorder = determinant;
			rightBorder = 0.0f;
		}

		float thisCrossingParameter = otherLine.DeltaX * originDeltaY - otherLine.DeltaY * originDeltaX;
		if (thisCrossingParameter < leftBorder || thisCrossingParameter > rightBorder)
		{
			return false;
		}
		float otherCrossingParameter = thisLine.DeltaX * originDeltaY - originDeltaX * thisLine.DeltaY;
		if (otherCrossingParameter < leftBorder || otherCrossingParameter > rightBorder)
		{
			return false;
		}
		return true;
	}
}
