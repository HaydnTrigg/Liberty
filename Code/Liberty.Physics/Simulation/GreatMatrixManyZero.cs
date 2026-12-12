using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class GreatMatrixManyZero
{
	public float MatrixEpsilon;
	public int Columns;
	public int AlignedRowLength;
	public float[] MatrixValues;
	public float[] DesiredVector;
	public float[] ResultVector;

	public void CalculateAlignedRowLength()
	{
		AlignedRowLength = (int)((uint)(Columns + AlignedRowOperations.BlockSize - 1) & AlignedRowOperations.BlockMask);
	}

	public const float StaticFrictionTestEpsilon = 0.00001f;

	public ResultCode CheckInequalityRow(int row)
	{
		int valueIndex = AlignedRowLength * row;
		float leftSide = 0.0f;
		for (int column = 0; column < Columns; column++)
		{
			leftSide += ResultVector[column] * MatrixValues[valueIndex++];
		}
		float tolerance = MathF.Abs(DesiredVector[row] * StaticFrictionTestEpsilon);
		if (leftSide + tolerance >= DesiredVector[row])
		{
			return ResultCode.Success;
		}
		else
		{
			return ResultCode.Fault;
		}
	}

	public void AddMultipleOfRow(int sourceRow, int targetRow, float factor)
	{
		int sourceIndex = sourceRow * this.AlignedRowLength + sourceRow;
		int targetIndex = targetRow * this.AlignedRowLength + sourceRow;

		AlignedRowOperations.AddMultipleRow(MatrixValues, targetIndex, MatrixValues, sourceIndex, factor, Columns - sourceRow, false);
		DesiredVector[targetRow] += DesiredVector[sourceRow] * factor;
	}

	public ResultCode Solve()
	{
		TransformToUpperTriangle();
		ResultCode result = SolveUpperTriangle();
		return result;
	}

	public void FindPivotInColumn(int column)
	{
		float bestValue = MathF.Abs(MatrixValues[column * AlignedRowLength + column]);
		int pivotRow = -1;
		for (int row = Columns - 1; row > column; row--)
		{
			float value = MatrixValues[row * AlignedRowLength + column];
			if (MathF.Abs(value) > bestValue)
			{
				bestValue = MathF.Abs(value);
				pivotRow = row;
			}
		}
		if (pivotRow >= 0)
		{
			ExchangeRows(column, pivotRow);
		}
	}

	public void ExchangeRows(int firstRow, int secondRow)
	{
		float swapped;
		AlignedRowOperations.ExchangeRows(MatrixValues, secondRow * AlignedRowLength, MatrixValues, firstRow * AlignedRowLength, Columns, true);

		swapped = DesiredVector[firstRow];
		DesiredVector[firstRow] = DesiredVector[secondRow];
		DesiredVector[secondRow] = swapped;
	}

	public void TransformToUpperTriangle()
	{
		int row, column;

		for (column = 0; column < Columns; column++)
		{
			float diagonal, negativeInverseDiagonal;
			FindPivotInColumn(column);
			diagonal = MatrixValues[column * AlignedRowLength + column];
			if (MathF.Abs(diagonal) < MatrixEpsilon)
			{
				continue;
			}

			negativeInverseDiagonal = -1.0f / diagonal;
			for (row = column + 1; row < Columns; row++)
			{
				float belowDiagonal = MatrixValues[row * AlignedRowLength + column];
				if (MathF.Abs(belowDiagonal) > MatrixEpsilon)
				{
					AddMultipleOfRow(column, row, belowDiagonal * negativeInverseDiagonal);
				}
			}
		}
	}

	public ResultCode SolveUpperTriangle()
	{
		int row;
		for (row = Columns - 1; row >= 0; row--)
		{
			int valueIndex = row * AlignedRowLength + Columns - 1;

			float rightSide = DesiredVector[row];
			for (int column = Columns - 1; column > row; column--)
			{
				rightSide -= DesiredVector[column] * MatrixValues[valueIndex];
				valueIndex--;
			}
			float leftSide = MatrixValues[valueIndex];
			if (MathF.Abs(leftSide) < MatrixEpsilon)
			{
				if (MathF.Abs(rightSide) < MatrixEpsilon * 1000.0f)
				{
					DesiredVector[row] = 0.0f;
				}
				else
				{
					row = Columns - 1;
					while (row >= 0)
					{
						ResultVector[row] = 0.0f;
						row--;
					}
					return ResultCode.Fault;
				}
			}
			else
			{
				DesiredVector[row] = rightSide / leftSide;
			}
		}

		for (row = 0; row < Columns; row++)
		{
			ResultVector[row] = DesiredVector[row];
		}

		return ResultCode.Success;
	}

	public GreatMatrixManyZero()
	{
		MatrixEpsilon = 1.0f / 10E8f;
		MatrixValues = null;
		DesiredVector = null;
		ResultVector = null;
		Columns = 0;
	}

	public void FillFromBiggerMatrix(GreatMatrixManyZero bigMatrix, int[] originalIndices, int columnCount)
	{
		if (columnCount == 0) return;
		if (originalIndices[columnCount - 1] == columnCount - 1)
		{
			for (int row = 0; row < columnCount; row++)
			{
				int sourceStart = originalIndices[row] * bigMatrix.AlignedRowLength;
				int targetStart = row * AlignedRowLength;
				AlignedRowOperations.CopyRow(MatrixValues, targetStart, bigMatrix.MatrixValues, sourceStart, AlignedRowLength, true);
				this.DesiredVector[row] = bigMatrix.DesiredVector[originalIndices[row]];
			}
		}
		else
		{
			for (int row = 0; row < columnCount; row++)
			{
				int targetStart = row * AlignedRowLength;

				int sourceStart = originalIndices[row] * bigMatrix.AlignedRowLength;
				for (int column = 0; column < columnCount; column++)
				{
					MatrixValues[targetStart + column] = bigMatrix.MatrixValues[sourceStart + originalIndices[column]];
				}
				this.DesiredVector[row] = bigMatrix.DesiredVector[originalIndices[row]];
			}
		}
	}

	public void MultiplyAligned()
	{
		int row;
		for (row = 0; row < Columns; row++)
		{
			int column;
			float leftSide = 0.0f;
			int rowStart = row * AlignedRowLength;
			for (column = 0; column < Columns; column++)
			{
				leftSide += MatrixValues[rowStart + column] * DesiredVector[column];
			}
			ResultVector[row] = leftSide;
		}
	}
}
