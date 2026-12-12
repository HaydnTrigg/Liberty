using System.Diagnostics.CodeAnalysis;

namespace Liberty.Physics.Utility;

internal struct TransformMatrix
{
	public FixedArray3<FloatPoint> Rows;
	public FloatPoint Translation;

	public readonly float GetElement(int row, int column) { return Rows[row].Coordinates[column]; }
	public void SetElement(int row, int column, float value) { Rows[row].Coordinates[column] = value; }

	[UnscopedRef]
	public readonly ref readonly FloatPoint GetPosition() { return ref Translation; }

	public readonly void InverseTransformPoint(in FloatPoint point, ref FloatPoint result)
	{
		float offsetX = point.Coordinates[0] - Translation.Coordinates[0];
		float offsetY = point.Coordinates[1] - Translation.Coordinates[1];
		float offsetZ = point.Coordinates[2] - Translation.Coordinates[2];

		result.Coordinates[0] = GetElement(0, 0) * offsetX + GetElement(1, 0) * offsetY + GetElement(2, 0) * offsetZ;
		result.Coordinates[1] = GetElement(0, 1) * offsetX + GetElement(1, 1) * offsetY + GetElement(2, 1) * offsetZ;
		result.Coordinates[2] = GetElement(0, 2) * offsetX + GetElement(1, 2) * offsetY + GetElement(2, 2) * offsetZ;
	}

	public readonly void TransformVector(in FloatPoint vector, ref FloatPoint result)
	{
		float x = GetElement(0, 0) * vector.Coordinates[0] + GetElement(0, 1) * vector.Coordinates[1] + GetElement(0, 2) * vector.Coordinates[2];
		float y = GetElement(1, 0) * vector.Coordinates[0] + GetElement(1, 1) * vector.Coordinates[1] + GetElement(1, 2) * vector.Coordinates[2];
		float z = GetElement(2, 0) * vector.Coordinates[0] + GetElement(2, 1) * vector.Coordinates[1] + GetElement(2, 2) * vector.Coordinates[2];
		result.Coordinates[0] = (float)x; result.Coordinates[1] = (float)y; result.Coordinates[2] = (float)z;
	}

	public readonly void InverseTransformVector(in FloatPoint vector, ref FloatPoint result)
	{
		float x = GetElement(0, 0) * vector.Coordinates[0] + GetElement(1, 0) * vector.Coordinates[1] + GetElement(2, 0) * vector.Coordinates[2];
		float y = GetElement(0, 1) * vector.Coordinates[0] + GetElement(1, 1) * vector.Coordinates[1] + GetElement(2, 1) * vector.Coordinates[2];
		float z = GetElement(0, 2) * vector.Coordinates[0] + GetElement(1, 2) * vector.Coordinates[1] + GetElement(2, 2) * vector.Coordinates[2];
		result.Coordinates[0] = (float)x; result.Coordinates[1] = (float)y; result.Coordinates[2] = (float)z;
	}

	public readonly void TransformPoint(in FloatPoint point, ref FloatPoint result)
	{
		float component = point.Coordinates[0];
		float resultX = component * GetElement(0, 0);
		float resultY = component * GetElement(1, 0);
		float resultZ = component * GetElement(2, 0);
		float product, yProduct;
		component = point.Coordinates[1]; product = component * GetElement(0, 1); yProduct = component * GetElement(1, 1); resultX += product; product = component * GetElement(2, 1); resultY += yProduct; resultZ += product;
		component = point.Coordinates[2]; product = component * GetElement(0, 2); yProduct = component * GetElement(1, 2); resultX += product; product = component * GetElement(2, 2); resultY += yProduct; resultZ += product;
		resultX += Translation.Coordinates[0]; resultY += Translation.Coordinates[1]; resultZ += Translation.Coordinates[2];
		result.Coordinates[0] = (float)resultX; result.Coordinates[1] = (float)resultY; result.Coordinates[2] = (float)resultZ;
	}

	public readonly void InverseMultiplyRotation(in TransformMatrix other, ref TransformMatrix result)
	{
		FixedArray3<FloatPoint> columns = default;
		this.GetColumn(CoordinateIndex.X, ref columns[0]);
		this.GetColumn(CoordinateIndex.Y, ref columns[1]);
		this.GetColumn(CoordinateIndex.Z, ref columns[2]);
		for (int columnIndex = 0; columnIndex < 3; columnIndex++)
		{
			other.InverseTransformVector(in columns[columnIndex], ref columns[columnIndex]);
		}
		result.Rows[0].Set(in columns[0]);
		result.Rows[1].Set(in columns[1]);
		result.Rows[2].Set(in columns[2]);
	}

	public readonly void MultiplyRotation(in TransformMatrix other, ref TransformMatrix result)
	{
		FixedArray3<FloatPoint> rows = default;
		for (int rowIndex = 0; rowIndex < 3; rowIndex++)
		{
			other.InverseTransformVector(in Rows[rowIndex], ref rows[rowIndex]);
		}
		result.Rows[0].Set(in rows[0]);
		result.Rows[1].Set(in rows[1]);
		result.Rows[2].Set(in rows[2]);
	}

	public readonly void MultiplyTransform(in TransformMatrix other, ref TransformMatrix result)
	{
		FloatPoint rotatedTranslation = default;
		this.TransformVector(in other.Translation, ref rotatedTranslation);
		MultiplyRotation(in other, ref result);
		result.Translation.Add(in this.Translation, in rotatedTranslation);
	}

	public readonly void InverseMultiplyTransform(in TransformMatrix other, ref TransformMatrix result)
	{
		FloatPoint translationDifference = default;
		translationDifference.Subtract(in other.Translation, in this.Translation);
		this.InverseTransformVector(in translationDifference, ref result.Translation);
		this.InverseMultiplyRotation(in other, ref result);
	}

	public readonly void GetColumn(CoordinateIndex axis, ref FloatPoint column)
	{
		column.Coordinates[0] = GetElement(0, (int)axis);
		column.Coordinates[1] = GetElement(1, (int)axis);
		column.Coordinates[2] = GetElement(2, (int)axis);
	}

	public void SetIdentity()
	{
		this = default;
		SetElement(0, 0, 1.0f);
		SetElement(1, 1, 1.0f);
		SetElement(2, 2, 1.0f);
	}

	public void SetOrthonormalInverse(in TransformMatrix source)
	{
		SetElement(0, 0, source.GetElement(0, 0));
		SetElement(1, 1, source.GetElement(1, 1));
		SetElement(2, 2, source.GetElement(2, 2));
		for (int row = 1; row < 3; row++)
		{
			for (int column = 0; column < row; column++)
			{
				float lowerElement = source.GetElement(row, column);
				SetElement(row, column, source.GetElement(column, row));
				SetElement(column, row, lowerElement);
			}
		}

		FloatPoint rotatedTranslation = default;
		this.TransformVector(in source.Translation, ref rotatedTranslation);
		Translation.SetNegative(in rotatedTranslation);
	}
}
