using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Physics.Utility;

internal struct FloatQuaternion
{
	private const float LinearInterpolationCosineMargin = 0.001f;

	public float X, Y, Z, W;

	public static implicit operator FloatQuaternion(in Quaternion quaternion) =>
		new() { X = quaternion.X, Y = quaternion.Y, Z = quaternion.Z, W = quaternion.W };

	public static implicit operator Quaternion(in FloatQuaternion rotation) => new(rotation.W, rotation.X, rotation.Y, rotation.Z);

	public void SetIdentity()
	{
		X = Y = Z = 0.0f;
		W = 1.0f;
	}

	public readonly float DotProduct(in FloatQuaternion other) => X * other.X + Y * other.Y + Z * other.Z + W * other.W;

	public void SetProduct(in FloatQuaternion first, in FloatQuaternion second)
	{
		float x, y, z, w;
		x = first.W * second.X + first.X * second.W + first.Y * second.Z - first.Z * second.Y;
		y = first.W * second.Y + first.Y * second.W + first.Z * second.X - first.X * second.Z;
		z = first.W * second.Z + first.Z * second.W + first.X * second.Y - first.Y * second.X;
		w = first.W * second.W - first.X * second.X - first.Y * second.Y - first.Z * second.Z;
		this.X = x;
		this.Y = y;
		this.Z = z;
		this.W = w;
	}

	public void NormalizeInSteps(int steps)
	{
		float square = this.X * this.X + this.Y * this.Y + this.Z * this.Z + this.W * this.W;
		square *= 0.5f;
		float factor = 1.5f - square;
		if (steps > 1) factor += 0.5f - (factor * factor * square);
		if (steps > 2) factor += 0.5f - (factor * factor * square);
		if (steps > 3) factor += 0.5f - (factor * factor * square);
		if (steps > 4) factor += 0.5f - (factor * factor * square);
		if (steps > 5) factor += 0.5f - (factor * factor * square);
		this.X *= factor;
		this.Y *= factor;
		this.Z *= factor;
		this.W *= factor;
	}

	public void Set(in FloatQuaternion source)
	{
		X = (float)source.X;
		Y = (float)source.Y;
		Z = (float)source.Z;
		W = (float)source.W;
	}

	public readonly float EstimateSquaredAngleTo(in FloatQuaternion other)
	{
		float cosHalfAngle = this.X * other.X + this.Y * other.Y + this.Z * other.Z + this.W * other.W;
		float squaredCosHalfAngle = cosHalfAngle * cosHalfAngle;
		float squaredSinHalfAngle = 1 - squaredCosHalfAngle;
		return squaredSinHalfAngle * 2;
	}

	public void GetAngles(ref FloatPoint angles)
	{
		float factor = 2.0f;
		angles.Coordinates[0] = factor * MathF.Asin(X);
		angles.Coordinates[1] = factor * MathF.Asin(Y);
		angles.Coordinates[2] = factor * MathF.Asin(Z);
	}

	private static float VeryFastSin(float angle) => angle - angle * angle * angle * (1.0f / 6.0f);

	public void SetFromScaledAnglesVeryFast(in FloatPoint angles, float factor)
	{
		float halfFactor = factor * .5f;
		X = VeryFastSin(angles.Coordinates[0] * halfFactor);
		Y = VeryFastSin(angles.Coordinates[1] * halfFactor);
		Z = VeryFastSin(angles.Coordinates[2] * halfFactor);
		W = MathF.Sqrt(1.0f - (X * X + Y * Y + Z * Z));
	}

	public void SetFromScaledAnglesWithClip(in FloatPoint angles, float factor)
	{
		float halfFactor = factor * .5f;
		X = MathF.Sin(angles.Coordinates[0] * halfFactor);
		Y = MathF.Sin(angles.Coordinates[1] * halfFactor);
		Z = MathF.Sin(angles.Coordinates[2] * halfFactor);

		float squaredLength = X * X + Y * Y + Z * Z;
		if (squaredLength > 1.0f)
		{
			float scale = (1.0f - NumericLimits.WorldResolution) / MathF.Sqrt(squaredLength);
			X *= scale;
			Y *= scale;
			Z *= scale;
			squaredLength = X * X + Y * Y + Z * Z;
		}
		W = MathF.Sqrt(1.0f - squaredLength);
	}

	public readonly void GetRotationMatrix(ref TransformMatrix matrix)
	{
		float wx, wy, wz, xx, yy, yz, xy, xz, zz, doubleX, doubleY, doubleZ;

		doubleX = this.X + this.X; doubleY = this.Y + this.Y; doubleZ = this.Z + this.Z;
		xx = this.X * doubleX; xy = this.X * doubleY; xz = this.X * doubleZ;
		yy = this.Y * doubleY; yz = this.Y * doubleZ; zz = this.Z * doubleZ;
		wx = this.W * doubleX; wy = this.W * doubleY; wz = this.W * doubleZ;

		matrix.SetElement(0, 0, 1.0f - (yy + zz));
		matrix.SetElement(0, 1, xy - wz);
		matrix.SetElement(0, 2, xz + wy);

		matrix.SetElement(1, 0, xy + wz);
		matrix.SetElement(1, 1, 1.0f - (xx + zz));
		matrix.SetElement(1, 2, yz - wx);

		matrix.SetElement(2, 0, xz - wy);
		matrix.SetElement(2, 1, yz + wx);
		matrix.SetElement(2, 2, 1.0f - (xx + yy));
	}

	public void SetFromMatrix(in TransformMatrix matrix)
	{
		float trace = matrix.GetElement(0, 0) + matrix.GetElement(1, 1) + matrix.GetElement(2, 2);

		if (trace > 0.0f)
		{
			float scale = MathF.Sqrt(trace + 1.0f);

			this.W = 0.5f * scale;

			scale = 0.5f / scale;

			this.X = (matrix.GetElement(2, 1) - matrix.GetElement(1, 2)) * scale;
			this.Y = (matrix.GetElement(0, 2) - matrix.GetElement(2, 0)) * scale;
			this.Z = (matrix.GetElement(1, 0) - matrix.GetElement(0, 1)) * scale;
		}
		else
		{
			FixedArray4<float> components = default;
			int largestAxis, nextAxis, lastAxis;
			ReadOnlySpan<int> nextAxisOf = [1, 2, 0];

			largestAxis = 0;

			if (matrix.GetElement(1, 1) > matrix.GetElement(0, 0)) largestAxis = 1;
			if (matrix.GetElement(2, 2) > matrix.GetElement(largestAxis, largestAxis)) largestAxis = 2;

			nextAxis = nextAxisOf[largestAxis];
			lastAxis = nextAxisOf[nextAxis];

			float scale = MathF.Sqrt(matrix.GetElement(largestAxis, largestAxis) - (matrix.GetElement(nextAxis, nextAxis) + matrix.GetElement(lastAxis, lastAxis)) + 1.0f);

			components[largestAxis] = scale * 0.5f;

			if (scale != 0.0f) scale = 0.5f / scale;

			components[3] = (matrix.GetElement(lastAxis, nextAxis) - matrix.GetElement(nextAxis, lastAxis)) * scale;
			components[nextAxis] = (matrix.GetElement(nextAxis, largestAxis) + matrix.GetElement(largestAxis, nextAxis)) * scale;
			components[lastAxis] = (matrix.GetElement(lastAxis, largestAxis) + matrix.GetElement(largestAxis, lastAxis)) * scale;

			this.X = components[0];
			this.Y = components[1];
			this.Z = components[2];
			this.W = components[3];
		}
		this.Normalize();
	}

	public void SetInterpolateSmoothly(in FloatQuaternion start, in FloatQuaternion end, float fraction)
	{
		float cosOmega = start.X * end.X + start.Y * end.Y + start.Z * end.Z
			+ start.W * end.W;

		float sign;
		if (cosOmega > 0.0f)
		{
			sign = 1.0f;
		}
		else
		{
			cosOmega = -cosOmega;
			sign = -1.0f;
		}

		if (cosOmega < 1.0f - LinearInterpolationCosineMargin)
		{
			float fromScale, toScale;
			float omega = MathF.Acos(cosOmega);
			float inverseSinOmega = 1.0f / MathF.Sqrt(1.0f - cosOmega * cosOmega);
			fromScale = MathF.Sin((1.0f - fraction) * omega) * inverseSinOmega;
			toScale = MathF.Sin(fraction * omega) * inverseSinOmega * sign;
			this.X = fromScale * start.X + toScale * end.X;
			this.Y = fromScale * start.Y + toScale * end.Y;
			this.Z = fromScale * start.Z + toScale * end.Z;
			this.W = fromScale * start.W + toScale * end.W;
		}
		else
		{
			this.X = start.X + fraction * (sign * end.X - start.X);
			this.Y = start.Y + fraction * (sign * end.Y - start.Y);
			this.Z = start.Z + fraction * (sign * end.Z - start.Z);
			this.W = start.W + fraction * (sign * end.W - start.W);
			this.NormalizeInSteps(3);
		}
	}

	public void Normalize()
	{
		float inverseLength, square;
		square = this.X * this.X + this.Y * this.Y + this.Z * this.Z
			+ this.W * this.W;

		if (square > NumericLimits.DoubleEpsilon)
		{
			inverseLength = (float)(1.0f / MathF.Sqrt(square));
			this.X *= inverseLength;
			this.Y *= inverseLength;
			this.Z *= inverseLength;
			this.W *= inverseLength;
		}
	}

	public void FastNormalize()
	{
		float square;
		square = this.X * this.X + this.Y * this.Y + this.Z * this.Z + this.W * this.W;
		if (MathF.Abs(1.0f - (square)) > NumericLimits.DoubleResolution)
		{
			float factor = 1.5f - 0.5f * square;
			do
			{
				factor += 0.5f * (1.0f - (factor * factor * square));
			} while (MathF.Abs(1.0f - (factor * factor * square)) > NumericLimits.DoubleResolution);
			this.X *= factor;
			this.Y *= factor;
			this.Z *= factor;
			this.W *= factor;
		}
	}

	public void SetUnitInverse(in FloatQuaternion source)
	{
		this.X = -source.X;
		this.Y = -source.Y;
		this.Z = -source.Z;
		this.W = source.W;
	}

	public void SetUnitQuotient(in FloatQuaternion dividend, in FloatQuaternion divisor)
	{
		FloatQuaternion inverseDivisor = default;
		inverseDivisor.SetUnitInverse(in divisor);
		this.SetProduct(in dividend, in inverseDivisor);
	}

	public void SetInverseProduct(in FloatQuaternion first, in FloatQuaternion second)
	{
		FloatQuaternion inverseFirst = default;
		inverseFirst.SetUnitInverse(in first);
		this.SetProduct(in inverseFirst, in second);
	}
}
