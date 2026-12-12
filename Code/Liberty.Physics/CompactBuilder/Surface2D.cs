using System;
using System.Globalization;
using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal class Surface2D
{
	public ObjectPolygonTetra OriginalTetras;
	public SurfaceTemplate OriginalSurface;

	public IntrusiveList<Surface2DLine> Lines = new IntrusiveList<Surface2DLine>();
	public IntrusiveList<Surface2DTriangle> Triangles = new IntrusiveList<Surface2DTriangle>();

	public Surface2D(ObjectPolygonTetra tetras, SurfaceTemplate surface)
	{
		OriginalTetras = tetras;
		OriginalSurface = surface;
	}

	public string CalculateLineRepresentation()
	{
		SurfaceTemplate surface = this.OriginalSurface;
		if (surface == null)
		{
			return "calc_line_representation: no orig_surface specified!\n";
		}

		ObjectPolygonTetra tetras = OriginalTetras;

		ref FloatPoint normal = ref surface.Normal;
		int droppedAxis = 0;
		float droppedAxisMagnitude = MathF.Abs(normal.Coordinates[0]);
		if (MathF.Abs(normal.Coordinates[1]) > droppedAxisMagnitude)
		{
			droppedAxisMagnitude = MathF.Abs(normal.Coordinates[1]);
			droppedAxis = 1;
		}
		if (MathF.Abs(normal.Coordinates[2]) > droppedAxisMagnitude)
		{
			droppedAxisMagnitude = MathF.Abs(normal.Coordinates[2]);
			droppedAxis = 2;
		}

		int planeXAxis, planeYAxis;
		switch (droppedAxis)
		{
			case 0:
				planeXAxis = 1; planeYAxis = 2;
				break;
			case 1:
				planeXAxis = 0; planeYAxis = 2;
				break;
			case 2:
				planeXAxis = 0; planeYAxis = 1;
				break;
			default:
				throw PhysicsLog.FatalError();
		}

		bool projectionIsMirrored = false;
		if (normal.Coordinates[droppedAxis] < 0.0f) projectionIsMirrored = true;

		if (droppedAxis == 1) projectionIsMirrored = !projectionIsMirrored;

		Surface2DPoint[] pointsByNumber = new Surface2DPoint[tetras.PointCount];
		int surfaceLineIndex;
		for (surfaceLineIndex = surface.LineCount - 1; surfaceLineIndex >= 0; --surfaceLineIndex)
		{
			int templateLineIndex = surface.LineIndices[surfaceLineIndex];
			ref LineTemplate line = ref tetras.TemplatePolygon.Lines[templateLineIndex];

			int revert = surface.LineReversed[surfaceLineIndex];
			if (projectionIsMirrored) revert = 1 - revert;
			int startPointNumber = line.PointIndices[revert];
			int endPointNumber = line.PointIndices[1 - revert];

			Surface2DPoint startPoint = pointsByNumber[startPointNumber];
			if (startPoint == null)
			{
				startPoint = new Surface2DPoint(startPointNumber);
				pointsByNumber[startPointNumber] = startPoint;
			}
			startPoint.BasePoint.Set(tetras.Points[startPointNumber].BasePoint.Coordinates[planeXAxis],
				tetras.Points[startPointNumber].BasePoint.Coordinates[planeYAxis], 0.0f);

			Surface2DPoint endPoint = pointsByNumber[endPointNumber];
			if (endPoint == null)
			{
				endPoint = new Surface2DPoint(endPointNumber);
				pointsByNumber[endPointNumber] = endPoint;
			}
			endPoint.BasePoint.Set(tetras.Points[endPointNumber].BasePoint.Coordinates[planeXAxis],
				tetras.Points[endPointNumber].BasePoint.Coordinates[planeYAxis], 0.0f);

			Surface2DLine planeLine = new Surface2DLine(startPoint, endPoint);
			this.Lines.Insert(planeLine);
		}

		pointsByNumber = null;

		return PhysicsLog.NoError;
	}

	public string CalculateTriangleRepresentation()
	{
		MinHash apexCandidates = new MinHash(16);
		Surface2DLine baseLine;

		Surface2DLine apexToStartLine = null;
		Surface2DLine endToApexLine = null;

		int loopCounter = 0;
		while ((baseLine = this.Lines.First) != null)
		{
			if (loopCounter++ > 100)
			{
				Surface2DLine outlineLine;
				for (outlineLine = this.Lines.First; outlineLine != null; outlineLine = outlineLine.Next)
				{
					Surface2DPoint outlinePoint = outlineLine.StartPoint;
					PhysicsLog.Info(string.Create(CultureInfo.InvariantCulture,
						$"  {(double)outlinePoint.BasePoint.Coordinates[0]:F6} {(double)outlinePoint.BasePoint.Coordinates[1]:F6} {(double)outlinePoint.BasePoint.Coordinates[2]:F6}\n"));
				}
				return "Cannot convert";
			}
			while (apexCandidates.FindMinElement() != null)
			{
				apexCandidates.RemoveMin();
			}
			Surface2DPoint baseStart = baseLine.StartPoint;
			Surface2DPoint baseEnd = baseLine.EndPoint;
			Surface2DLine apexLine;
			for (apexLine = this.Lines.First; apexLine != null; apexLine = apexLine.Next)
			{
				Surface2DPoint apex = apexLine.StartPoint;
				apexCandidates.Add(apexLine, ObjectPolygonTetra.SumSquaredSideLengths(baseStart, baseEnd, apex));
			}

			for (apexLine = (Surface2DLine)apexCandidates.FindMinElement();
				apexLine != null;
				apexCandidates.RemoveMin(), apexLine = (Surface2DLine)apexCandidates.FindMinElement())
			{
				if (apexLine == baseLine) continue;
				if (apexLine.StartPoint == baseLine.EndPoint) continue;

				Surface2DPoint apex = apexLine.StartPoint;

				if (!baseLine.PointLiesToTheLeft(in apex.BasePoint))
				{
					continue;
				}

				bool skipThisPoint = false;

				apexToStartLine = new Surface2DLine(apex, baseStart);
				endToApexLine = new Surface2DLine(baseEnd, apex);

				Surface2DLine crossingLine;
				for (crossingLine = this.Lines.First; crossingLine != null; crossingLine = crossingLine.Next)
				{
					if (!crossingLine.HasPoints(apex, baseStart))
					{
						if (crossingLine.IsCrossingLine(apexToStartLine))
						{
							skipThisPoint = true;
							break;
						}
					}

					if (!crossingLine.HasPoints(baseEnd, apex))
					{
						if (crossingLine.IsCrossingLine(endToApexLine))
						{
							skipThisPoint = true;
							break;
						}
					}
				}
				if (skipThisPoint)
				{
					continue;
				}

				Surface2DLine insideLine;
				for (insideLine = this.Lines.First; insideLine != null; insideLine = insideLine.Next)
				{
					Surface2DPoint insidePoint = insideLine.StartPoint;
					if (baseLine.PointLiesToTheLeft(in insidePoint.BasePoint) &&
						endToApexLine.PointLiesToTheLeft(in insidePoint.BasePoint) &&
						apexToStartLine.PointLiesToTheLeft(in insidePoint.BasePoint))
					{
						skipThisPoint = true;
						break;
					}
				}
				if (skipThisPoint)
				{
					if (apexLine.Next == null)
					{
						PhysicsLog.Info("Couldn't find a matching point to baseline!\n");
						throw PhysicsLog.FatalError();
					}
					continue;
				}

				Surface2DTriangle triangle = new Surface2DTriangle(baseStart.PointNumber,
					apex.PointNumber,
					baseEnd.PointNumber);
				this.Triangles.Insert(triangle);

				this.Lines.Remove(baseLine);

				Surface2DLine identicalLine;
				Surface2DLine nextIdenticalLine;
				bool apexToStartRemoved = false;
				bool endToApexRemoved = false;
				baseLine = null;

				for (identicalLine = this.Lines.First; identicalLine != null; identicalLine = nextIdenticalLine)
				{
					nextIdenticalLine = identicalLine.Next;
					if (identicalLine.HasPoints(apex, baseStart))
					{
						this.Lines.Remove(identicalLine);
						apexToStartRemoved = true;
						identicalLine = null;
					}
					if (identicalLine != null && identicalLine.HasPoints(apex, baseEnd))
					{
						this.Lines.Remove(identicalLine);
						endToApexRemoved = true;
						identicalLine = null;
					}
				}

				if (!apexToStartRemoved)
				{
					Surface2DLine newLine = new Surface2DLine(baseStart, apex);
					this.Lines.Insert(newLine);
				}
				if (!endToApexRemoved)
				{
					Surface2DLine newLine = new Surface2DLine(apex, baseEnd);
					this.Lines.Insert(newLine);
				}

				break;
			}
		}

		apexToStartLine = null;
		endToApexLine = null;

		return PhysicsLog.NoError;
	}
}
