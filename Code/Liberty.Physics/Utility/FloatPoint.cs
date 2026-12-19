using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Physics.Utility;

internal struct FloatPoint
{
	public readonly uint GetClientData() => BitConverter.SingleToUInt32Bits(HesseValue);

	public readonly float DotProduct4(in FloatPoint other) =>
		Coordinates[0] * other.Coordinates[0] + Coordinates[1] * other.Coordinates[1] + Coordinates[2] * other.Coordinates[2] + HesseValue * other.HesseValue;

	public void SetLineWiseMultiply4(in FloatPoint first, in FloatPoint second)
	{
		float x = first.Coordinates[0] * second.Coordinates[0];
		float y = first.Coordinates[1] * second.Coordinates[1];
		float z = first.Coordinates[2] * second.Coordinates[2];
		float w = first.HesseValue * second.HesseValue;
		this.Coordinates[0] = x;
		this.Coordinates[1] = y;
		this.Coordinates[2] = z;
		this.HesseValue = w;
	}

	public FixedArray3<float> Coordinates;
	public float HesseValue;

	public FloatPoint(float x, float y, float z) { Coordinates[0] = x; Coordinates[1] = y; Coordinates[2] = z; }

	public static implicit operator FloatPoint(in Vector vector) => new(vector.X, vector.Y, vector.Z);

	public static implicit operator Vector(in FloatPoint point) => new(point.Coordinates[0], point.Coordinates[1], point.Coordinates[2]);

	public static FloatPoint operator +(in FloatPoint first, in FloatPoint second) =>
		new(first.Coordinates[0] + second.Coordinates[0], first.Coordinates[1] + second.Coordinates[1], first.Coordinates[2] + second.Coordinates[2]);

	public static FloatPoint operator -(in FloatPoint first, in FloatPoint second) =>
		new(first.Coordinates[0] - second.Coordinates[0], first.Coordinates[1] - second.Coordinates[1], first.Coordinates[2] - second.Coordinates[2]);

	public static FloatPoint operator *(in FloatPoint vector, float factor) =>
		new(vector.Coordinates[0] * factor, vector.Coordinates[1] * factor, vector.Coordinates[2] * factor);

	public void SetToZero()
	{
		Coordinates[0] = 0.0f;
		Coordinates[1] = 0.0f;
		Coordinates[2] = 0.0f;
	}

	public void Set(in FloatPoint source)
	{
		float x = source.Coordinates[0];
		float y = source.Coordinates[1];
		float z = source.Coordinates[2];
		Coordinates[0] = (float)x;
		Coordinates[1] = (float)y;
		Coordinates[2] = (float)z;
	}

	public void SetMultiple(in FloatPoint vector, float factor)
	{
		float x = vector.Coordinates[0] * factor;
		float y = vector.Coordinates[1] * factor;
		float z = vector.Coordinates[2] * factor;
		Coordinates[0] = (float)x;
		Coordinates[1] = (float)y;
		Coordinates[2] = (float)z;
	}

	public void SetNegative(in FloatPoint source)
	{
		float x = source.Coordinates[0];
		float y = source.Coordinates[1]; x = -x;
		float z = source.Coordinates[2]; y = -y;
		z = -z;
		Coordinates[0] = (float)x;
		Coordinates[1] = (float)y;
		Coordinates[2] = (float)z;
	}

	public void Multiply(float factor)
	{
		float x, y, z;
		x = Coordinates[0] * factor;
		y = Coordinates[1] * factor;
		z = Coordinates[2] * factor;
		Coordinates[0] = (float)x; Coordinates[1] = (float)y; Coordinates[2] = (float)z;
	}

	public readonly float DotProduct(in FloatPoint other) =>
		Coordinates[0] * other.Coordinates[0] + Coordinates[1] * other.Coordinates[1] + Coordinates[2] * other.Coordinates[2];

	public void AddMultiple(in FloatPoint vector, in FloatPoint addend, float factor)
	{
		float x, y, z;

		x = addend.Coordinates[0] * factor;
		y = addend.Coordinates[1] * factor; x += vector.Coordinates[0];
		z = addend.Coordinates[2] * factor; y += vector.Coordinates[1];
		z += vector.Coordinates[2];
		Coordinates[0] = x;
		Coordinates[1] = y;
		Coordinates[2] = z;
	}

	public void SetPairwiseProduct(in FloatPoint first, in FloatPoint second)
	{
		float x, y, z;
		x = first.Coordinates[0] * second.Coordinates[0];
		y = first.Coordinates[1] * second.Coordinates[1];
		z = first.Coordinates[2] * second.Coordinates[2];

		Coordinates[0] = x;
		Coordinates[1] = y;
		Coordinates[2] = z;
	}

	public void Add(in FloatPoint first, in FloatPoint second)
	{
		float x = first.Coordinates[0] + second.Coordinates[0];
		float y = first.Coordinates[1] + second.Coordinates[1];
		float z = first.Coordinates[2] + second.Coordinates[2];
		Coordinates[0] = (float)x; Coordinates[1] = (float)y; Coordinates[2] = (float)z;
	}

	public void Subtract(in FloatPoint first, in FloatPoint second)
	{
		float x, y, z;
		x = first.Coordinates[0] - second.Coordinates[0];
		y = first.Coordinates[1] - second.Coordinates[1];
		z = first.Coordinates[2] - second.Coordinates[2];

		Coordinates[0] = (float)x;
		Coordinates[1] = (float)y;
		Coordinates[2] = (float)z;
	}

	public void SubtractAndMultiply(in FloatPoint first, in FloatPoint second, float factor)
	{
		float x, y, z;
		x = (first.Coordinates[0] - second.Coordinates[0]);
		y = (first.Coordinates[1] - second.Coordinates[1]); x *= factor;
		z = (first.Coordinates[2] - second.Coordinates[2]); y *= factor;
		z *= factor;
		Coordinates[0] = x;
		Coordinates[1] = y;
		Coordinates[2] = z;
	}

	public readonly float SquaredLength() => Coordinates[0] * Coordinates[0] + Coordinates[1] * Coordinates[1] + Coordinates[2] * Coordinates[2];

	public readonly float SquaredDistanceTo(in FloatPoint other)
	{
		float deltaX = Coordinates[0] - other.Coordinates[0];
		float deltaY = Coordinates[1] - other.Coordinates[1];
		float deltaZ = Coordinates[2] - other.Coordinates[2];
		deltaX *= deltaX; deltaY *= deltaY; deltaZ *= deltaZ;
		return deltaX + deltaY + deltaZ;
	}

	public readonly float GetDistance(in FloatPoint point) => this.DotProduct(in point) + HesseValue;

	public void CalculateCrossProduct(in FloatPoint first, in FloatPoint second)
	{
		float x = first.Coordinates[1] * second.Coordinates[2];
		float xSubtrahend = second.Coordinates[1] * first.Coordinates[2];
		float y = first.Coordinates[2] * second.Coordinates[0];
		float ySubtrahend = second.Coordinates[2] * first.Coordinates[0]; x -= xSubtrahend;
		float z = first.Coordinates[0] * second.Coordinates[1];
		float zSubtrahend = second.Coordinates[0] * first.Coordinates[1]; y -= ySubtrahend;
		Coordinates[0] = (float)x; Coordinates[1] = (float)y; z -= zSubtrahend;
		Coordinates[2] = (float)z;
	}

	public void CalculateCrossProductAndNormalize(in FloatPoint first, in FloatPoint second)
	{
		float x = first.Coordinates[1] * second.Coordinates[2];
		float xSubtrahend = second.Coordinates[1] * first.Coordinates[2];
		float y = first.Coordinates[2] * second.Coordinates[0];
		float ySubtrahend = second.Coordinates[2] * first.Coordinates[0]; x -= xSubtrahend;
		float z = first.Coordinates[0] * second.Coordinates[1];
		float zSubtrahend = second.Coordinates[0] * first.Coordinates[1]; y -= ySubtrahend;
		Coordinates[0] = (float)x; Coordinates[1] = (float)y; z -= zSubtrahend;
		Coordinates[2] = (float)z;
		this.Normalize();
	}

	public void SetPerpendicularToThreePoints(in FloatPoint firstPoint, in FloatPoint secondPoint, in FloatPoint thirdPoint)
	{
		float firstEdgeX, firstEdgeY, firstEdgeZ, secondEdgeX, secondEdgeY, secondEdgeZ;
		float firstPointX = firstPoint.Coordinates[0];
		float firstPointY = firstPoint.Coordinates[1];
		float firstPointZ = firstPoint.Coordinates[2];
		firstEdgeX = secondPoint.Coordinates[0] - firstPointX;
		firstEdgeY = secondPoint.Coordinates[1] - firstPointY;
		firstEdgeZ = secondPoint.Coordinates[2] - firstPointZ;
		secondEdgeX = thirdPoint.Coordinates[0] - firstPointX;
		secondEdgeY = thirdPoint.Coordinates[1] - firstPointY;
		secondEdgeZ = thirdPoint.Coordinates[2] - firstPointZ;

		float normalX = secondEdgeY * firstEdgeZ - firstEdgeY * secondEdgeZ;
		float normalY = secondEdgeZ * firstEdgeX - firstEdgeZ * secondEdgeX;
		float normalZ = secondEdgeX * firstEdgeY - firstEdgeX * secondEdgeY;

		this.Coordinates[0] = normalX;
		this.Coordinates[1] = normalY;
		this.Coordinates[2] = normalZ;
	}

	public void Set(float x, float y, float z)
	{
		Coordinates[0] = x; Coordinates[1] = y; Coordinates[2] = z;
	}

	public void Set(ReadOnlySpan<float> coordinates)
	{
		Coordinates[0] = coordinates[0];
		Coordinates[1] = coordinates[1];
		Coordinates[2] = coordinates[2];
	}

	public void Subtract(in FloatPoint other) => this.Subtract(in this, in other);

	public void Add(in FloatPoint other) => this.Add(in this, in other);

	public void AddMultiple(in FloatPoint addend, float factor) => this.AddMultiple(in this, in addend, factor);

	public void SetInterpolate(in FloatPoint start, in FloatPoint end, float fraction)
	{
		float remainingFraction = 1.0f - fraction;
		float x = start.Coordinates[0] * remainingFraction;
		float toX = end.Coordinates[0] * fraction;
		float y = start.Coordinates[1] * remainingFraction;
		float toY = end.Coordinates[1] * fraction; x += toX;
		float z = start.Coordinates[2] * remainingFraction;
		float toZ = end.Coordinates[2] * fraction; y += toY;

		Coordinates[0] = (float)x; Coordinates[1] = (float)y; Coordinates[2] = (float)(z + toZ);
	}

	public readonly float Length() => MathF.Sqrt(this.SquaredLength());

	public float GetLengthAndNormalize()
	{
		float squaredLength = this.SquaredLength();
		if (squaredLength < NumericLimits.DoubleEpsilon)
		{
			return 0.0f;
		}
		float inverseLength = FloatMath.InverseSqrt(squaredLength);
		this.Multiply(inverseLength);
		return inverseLength * squaredLength;
	}

	public ResultCode Normalize()
	{
		float squaredLength = this.SquaredLength();
		if (squaredLength < NumericLimits.DoubleEpsilon) return ResultCode.Fault;
		float inverseLength = FloatMath.InverseSqrt(squaredLength);
		this.Multiply(inverseLength);
		return ResultCode.Success;
	}

	public void SolveQuadraticEquationAccurate(in FloatPoint coefficients)
	{
		if (MathF.Abs(coefficients.Coordinates[0]) < NumericLimits.DoubleEpsilon)
		{
			Coordinates[0] = 0;
			if (MathF.Abs(coefficients.Coordinates[1]) < NumericLimits.DoubleEpsilon)
			{
				Coordinates[0] = -1.0f;
				return;
			}
			Coordinates[1] = Coordinates[2] = -coefficients.Coordinates[2] / coefficients.Coordinates[1];
			return;
		}
		float bSquared = coefficients.Coordinates[1] * coefficients.Coordinates[1];
		float fourAc = coefficients.Coordinates[0] * coefficients.Coordinates[2] * 4.0f;
		Coordinates[0] = bSquared - fourAc;
		if (Coordinates[0] >= 0)
		{
			float inverseTwoA = .5f / coefficients.Coordinates[0];
			float discriminantRoot = MathF.Sqrt(Coordinates[0]);
			float firstRoot = (-coefficients.Coordinates[1] - discriminantRoot) * inverseTwoA;
			float secondRoot = (-coefficients.Coordinates[1] + discriminantRoot) * inverseTwoA;
			Coordinates[1] = firstRoot;
			Coordinates[2] = secondRoot;
		}
	}

	public readonly float FastLength()
	{
		float squaredLength = this.SquaredLength();
		return MathF.Sqrt(squaredLength);
	}

	public void CalculateHesse(in FloatPoint firstPoint, in FloatPoint secondPoint, in FloatPoint thirdPoint)
	{
		float firstEdgeX, firstEdgeY, firstEdgeZ, secondEdgeX, secondEdgeY, secondEdgeZ;

		float firstPointX = firstPoint.Coordinates[0];
		float firstPointY = firstPoint.Coordinates[1];
		float firstPointZ = firstPoint.Coordinates[2];
		firstEdgeX = secondPoint.Coordinates[0] - firstPointX;
		firstEdgeY = secondPoint.Coordinates[1] - firstPointY;
		firstEdgeZ = secondPoint.Coordinates[2] - firstPointZ;
		secondEdgeX = thirdPoint.Coordinates[0] - firstPointX;
		secondEdgeY = thirdPoint.Coordinates[1] - firstPointY;
		secondEdgeZ = thirdPoint.Coordinates[2] - firstPointZ;

		float normalX = secondEdgeY * firstEdgeZ - firstEdgeY * secondEdgeZ;
		float normalY = secondEdgeZ * firstEdgeX - firstEdgeZ * secondEdgeX;
		float normalZ = secondEdgeX * firstEdgeY - firstEdgeX * secondEdgeY;

		this.Coordinates[0] = normalX;
		this.Coordinates[1] = normalY;
		this.Coordinates[2] = normalZ;
		this.HesseValue = -(this.Coordinates[0] * firstPointX +
			this.Coordinates[1] * firstPointY + this.Coordinates[2] * firstPointZ);
	}

	public void NormalizeHesse()
	{
		float inverseLength = 1.0f / this.Length();
		this.Multiply(inverseLength);
		HesseValue *= inverseLength;
	}

	public void CalculateOrthogonal(in FloatPoint vector)
	{
		this.Set(in vector);

		int largestAxis = 0;
		float largestMagnitude = 0.0f;
		int axis;
		for (axis = 2; axis >= 0; axis--)
		{
			float magnitude = MathF.Abs(Coordinates[axis]);
			if (magnitude > largestMagnitude)
			{
				largestMagnitude = magnitude;
				largestAxis = axis;
			}
		}
		Coordinates[largestAxis] *= -1;
		float swapped;
		int otherAxis = largestAxis - 1;
		if (otherAxis < 0) otherAxis = 2;
		swapped = Coordinates[largestAxis];
		Coordinates[largestAxis] = Coordinates[otherAxis];
		Coordinates[otherAxis] = swapped;

		this.CalculateCrossProduct(in this, in vector);
	}
}
