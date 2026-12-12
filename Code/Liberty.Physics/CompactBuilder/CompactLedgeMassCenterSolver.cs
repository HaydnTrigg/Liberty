using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.CompactBuilder;

internal ref struct CompactLedgeMassCenterSolver
{
	private ref readonly TransformMatrix _transform;

	public float Volume;
	public float FirstMoment;
	public float SecondMoment;

	public CompactLedgeMassCenterSolver(in TransformMatrix transform)
	{
		_transform = ref transform;
		Volume = 0.0f;
		FirstMoment = 0.0f;
		SecondMoment = 0.0f;
	}

	public void IntegrateTriangle(CompactLedge ledge, CompactTriangle triangle, int xAxis, int yAxis, int zAxis)
	{
		FloatPoint normalizedHesse = default;
		CompactEdge edge = triangle.GetFirstEdge();
		CompactLedgeSolver.CalculateObjectHesseNotNormalized(edge, ledge, ref normalizedHesse);
		normalizedHesse.Normalize();
		ref FloatPoint hesse = ref normalizedHesse;

		float surfaceSlopeZPerY;
		float surfaceSlopeYPerZ;
		bool integrateTriangleOnly;

		if ((float)(MathF.Abs(hesse.Coordinates[zAxis])) < (float)(MathF.Abs(hesse.Coordinates[yAxis])))
		{
			integrateTriangleOnly = false;
			surfaceSlopeYPerZ = 0.5f * hesse.Coordinates[zAxis] / hesse.Coordinates[yAxis];
			surfaceSlopeZPerY = 0.0f;
		}
		else
		{
			integrateTriangleOnly = true;
			if (MathF.Abs(hesse.Coordinates[zAxis]) > NumericLimits.DoubleResolution)
			{
				surfaceSlopeZPerY = -0.5f * hesse.Coordinates[yAxis] / hesse.Coordinates[zAxis];
			}
			else
			{
				surfaceSlopeZPerY = 0.0f;
			}
			surfaceSlopeYPerZ = 0.0f;
		}
		int edgeIndex;
		float triangleVolume = 0.0f;
		float triangleFirstMoment = 0.0f;
		float triangleSecondMoment = 0.0f;
		for (edgeIndex = 0; edgeIndex < 3; edgeIndex++)
		{
			FloatPoint startPoint = default, endPoint = default;
			{
				CompactEdge currentEdge = triangle.GetEdge(edgeIndex);
				CompactEdge nextEdge = currentEdge.GetNext();
				ref readonly FloatPoint objectStartPoint = ref CompactLedgeSolver.GetObjectCoordinates(currentEdge, ledge);
				ref readonly FloatPoint objectEndPoint = ref CompactLedgeSolver.GetObjectCoordinates(nextEdge, ledge);
				_transform.InverseTransformPoint(in objectStartPoint, ref startPoint);
				_transform.InverseTransformPoint(in objectEndPoint, ref endPoint);
			}

			FloatPoint edgeDirection = default; edgeDirection.Subtract(in endPoint, in startPoint);
			if (MathF.Abs(edgeDirection.Coordinates[xAxis]) < NumericLimits.DoubleResolution * edgeDirection.Length())
			{
				continue;
			}
			float lineSlopeYPerX = edgeDirection.Coordinates[yAxis] / edgeDirection.Coordinates[xAxis];
			float lineYIntercept = startPoint.Coordinates[yAxis] - lineSlopeYPerX * startPoint.Coordinates[xAxis];

			float constantCoefficient, linearCoefficient, quadraticCoefficient;
			if (integrateTriangleOnly)
			{
				constantCoefficient = surfaceSlopeZPerY * lineYIntercept * lineYIntercept;
				linearCoefficient = surfaceSlopeZPerY * 2.0f * lineYIntercept * lineSlopeYPerX;
				quadraticCoefficient = surfaceSlopeZPerY * lineSlopeYPerX * lineSlopeYPerX;
			}
			else
			{
				float lineSlopeZPerX = edgeDirection.Coordinates[zAxis] / edgeDirection.Coordinates[xAxis];
				float lineZIntercept = startPoint.Coordinates[zAxis] - lineSlopeZPerX * startPoint.Coordinates[xAxis];
				constantCoefficient = (lineYIntercept + surfaceSlopeYPerZ * lineZIntercept) * lineZIntercept;
				linearCoefficient = lineYIntercept * lineSlopeZPerX + lineSlopeYPerX * lineZIntercept + 2.0f * surfaceSlopeYPerZ * lineZIntercept * lineSlopeZPerX;
				quadraticCoefficient = (lineSlopeYPerX + surfaceSlopeYPerZ * lineSlopeZPerX) * lineSlopeZPerX;
			}
			float startX = startPoint.Coordinates[xAxis];
			float endX = endPoint.Coordinates[xAxis];
			float integralOfOne = endX - startX;
			float integralOfX = (endX * endX - startX * startX) * .5f;
			float integralOfXSquared = (endX * endX * endX - startX * startX * startX) * (1.0f / 3.0f);
			float integralOfXCubed = (endX * endX * endX * endX - startX * startX * startX * startX) * .25f;
			float integralOfXFourth = (endX * endX * endX * endX * endX - startX * startX * startX * startX * startX) * .2f;
			float edgeVolume = integralOfOne * constantCoefficient + integralOfX * linearCoefficient + integralOfXSquared * quadraticCoefficient;
			float edgeFirstMoment = integralOfX * constantCoefficient + integralOfXSquared * linearCoefficient + integralOfXCubed * quadraticCoefficient;
			float edgeSecondMoment = integralOfXSquared * constantCoefficient + integralOfXCubed * linearCoefficient + integralOfXFourth * quadraticCoefficient;
			triangleVolume += edgeVolume;
			triangleFirstMoment += edgeFirstMoment;
			triangleSecondMoment += edgeSecondMoment;
		}
		Volume += triangleVolume;
		FirstMoment += triangleFirstMoment;
		SecondMoment += triangleSecondMoment;
	}
}
