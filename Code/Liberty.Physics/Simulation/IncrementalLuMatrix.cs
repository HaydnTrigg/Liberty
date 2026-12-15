using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class IncrementalLuMatrix
{
	public float MatrixEpsilon;
	public float[] LMatrix = [];
	public float[] UMatrix = [];
	public float[] InputVector = [];
	public float[] OutputVector = [];
	public float[] TemporaryVector = [];
	public float[] MultiplicandVector = [];
	public int AlignedRowLength;
	public int SubSize;

	public ResultCode NormalizeRowL(int row)
	{
		int rowStart = row * AlignedRowLength;
		float diagonal = LMatrix[rowStart + row];
		if (MathF.Abs(diagonal) < MatrixEpsilon)
		{
			return ResultCode.Fault;
		}
		float inverseDiagonal = 1.0f / diagonal;

		AlignedRowOperations.MultiplyRow(LMatrix, rowStart, inverseDiagonal, SubSize, false);

		LMatrix[rowStart + row] = 1.0f;
		return ResultCode.Success;
	}

	public ResultCode NormalizeRow(int row)
	{
		int rowStart = row * AlignedRowLength;
		float diagonal = UMatrix[rowStart + row];
		if (MathF.Abs(diagonal) < MatrixEpsilon)
		{
			return ResultCode.Fault;
		}
		float inverseDiagonal = 1.0f / diagonal;
		AlignedRowOperations.MultiplyRow(LMatrix, rowStart, inverseDiagonal, SubSize, false);
		AlignedRowOperations.MultiplyRow(UMatrix, rowStart + row + 1, inverseDiagonal, SubSize - row - 1, false);

		UMatrix[rowStart + row] = 1.0f;
		return ResultCode.Success;
	}

	public void ExchangeRowsLU(int pivotColumn, int otherRow)
	{
		int pivotRowStart = pivotColumn * AlignedRowLength;
		int otherRowStart = otherRow * AlignedRowLength;

		AlignedRowOperations.ExchangeRows(UMatrix, pivotRowStart + pivotColumn, UMatrix, otherRowStart + pivotColumn, SubSize - pivotColumn, false);
		AlignedRowOperations.ExchangeRows(LMatrix, pivotRowStart, LMatrix, otherRowStart, SubSize, false);
	}

	public void PivotSearchLU(int column)
	{
		float biggest = MathF.Abs(UMatrix[column * AlignedRowLength + column]);
		int pivotRow = column;

		for (int row = SubSize - 1; row > column; row--)
		{
			float value = MathF.Abs(UMatrix[row * AlignedRowLength + column]);
			if (value > biggest)
			{
				pivotRow = row;
				biggest = value;
			}
		}

		if (pivotRow != column)
		{
			ExchangeRowsLU(column, pivotRow);
		}
	}

	public void AddNegativeRowToRowLU(int pivotRow, int targetRow, float factor)
	{
		int pivotRowStart = pivotRow * AlignedRowLength;
		int targetRowStart = targetRow * AlignedRowLength;

		AlignedRowOperations.AddMultipleRow(UMatrix, targetRowStart + pivotRow + 1, UMatrix, pivotRowStart + pivotRow + 1, -factor, SubSize - pivotRow - 1, false);
		AlignedRowOperations.AddMultipleRow(LMatrix, targetRowStart, LMatrix, pivotRowStart, -factor, SubSize, false);
		UMatrix[targetRowStart + pivotRow] = 0.0f;
	}

	public void SubtractRowL(int sourceRow, int targetRow, float factor)
	{
		int sourceRowStart = sourceRow * AlignedRowLength;
		int targetRowStart = targetRow * AlignedRowLength;
		AlignedRowOperations.AddMultipleRow(LMatrix, targetRowStart, LMatrix, sourceRowStart, -factor, SubSize, false);

		LMatrix[targetRowStart + sourceRow] = 0.0f;
	}

	public ResultCode LUDecompositionWithPivoting()
	{
		if (SubSize == 0)
		{
			return ResultCode.Success;
		}

		int row;
		for (row = SubSize - 1; row >= 0; row--)
		{
			int rowStart = row * AlignedRowLength;
			AlignedRowOperations.SetRowToZero(LMatrix, rowStart, SubSize, false);
			LMatrix[rowStart + row] = 1.0f;
		}

		int nextRow;
		for (nextRow = 1; nextRow < SubSize; nextRow++)
		{
			int pivotIndex = nextRow - 1;
			PivotSearchLU(pivotIndex);
			if (NormalizeRow(pivotIndex) == ResultCode.Fault)
			{
				return ResultCode.Fault;
			}

			for (int eliminatedRow = SubSize - 1; eliminatedRow >= nextRow; eliminatedRow--)
			{
				float factor = UMatrix[eliminatedRow * AlignedRowLength + pivotIndex];
				if (factor != 0.0f)
				{
					AddNegativeRowToRowLU(pivotIndex, eliminatedRow, factor);
				}
			}
		}
		if (NormalizeRow(SubSize - 1) == ResultCode.Fault)
		{
			return ResultCode.Fault;
		}
		return ResultCode.Success;
	}

	public ResultCode IncrementLU()
	{
		int row;
		for (row = SubSize - 1; row >= 0; row--)
		{
			int originalIndex = row;
			MultiplicandVector[row] = InputVector[originalIndex];
		}

		MultiplyVectorWithL();

		for (row = SubSize - 1; row >= 0; row--)
		{
			UMatrix[row * AlignedRowLength + SubSize] = TemporaryVector[row];
		}

		for (row = SubSize - 1; row >= 0; row--)
		{
			LMatrix[row * AlignedRowLength + SubSize] = 0.0f;
		}
		AlignedRowOperations.SetRowToZero(LMatrix, SubSize * AlignedRowLength, SubSize, false);

		LMatrix[SubSize * AlignedRowLength + SubSize] = 1.0f;

		int lastRowStart = SubSize * AlignedRowLength;

		SubSize++;
		for (row = 0; row < SubSize - 1; row++)
		{
			float factor = UMatrix[lastRowStart + row];
			AddNegativeRowToRowLU(row, SubSize - 1, factor);
		}

		ResultCode result = NormalizeRow(SubSize - 1);
		return result;
	}

	public ResultCode DecrementLU(int deletedIndex)
	{
		int row;
		ExchangeColumnsL(deletedIndex, SubSize - 1);
		ExchangeColumnsU(deletedIndex, SubSize - 1);

		for (row = SubSize - 2; row > deletedIndex; row--)
		{
			float factor = UMatrix[row * AlignedRowLength + deletedIndex];
			if (factor != 0.0f)
			{
				AddNegativeRowL(SubSize - 1, row, factor);
			}
			UMatrix[row * AlignedRowLength + deletedIndex] = 0.0f;
		}
		if (NormalizeRow(deletedIndex) != ResultCode.Success)
		{
			AddNegativeRowL(SubSize - 1, deletedIndex, -1.0f);
			UMatrix[deletedIndex * AlignedRowLength + deletedIndex] = 1.0f;
		}

		for (row = deletedIndex; row < SubSize - 1; row++)
		{
			float factor = UMatrix[(SubSize - 1) * AlignedRowLength + row];
			if (factor != 0.0f)
			{
				AddNegativeRowToRowLU(row, SubSize - 1, factor);
			}
		}

		if (NormalizeRowL(SubSize - 1) != ResultCode.Success)
		{
			SubSize--;
			return ResultCode.Fault;
		}

		deletedIndex = SubSize - 1;
		for (row = deletedIndex - 1; row >= 0; row--)
		{
			float factor = LMatrix[row * AlignedRowLength + deletedIndex];
			if (factor != 0.0f)
			{
				SubtractRowL(deletedIndex, row, factor);
			}
		}

		SubSize--;
		return ResultCode.Success;
	}

	public void ExchangeColumnsL(int firstColumn, int secondColumn)
	{
		int row;
		for (row = 0; row < SubSize; row++)
		{
			float swapped;

			swapped = LMatrix[row * AlignedRowLength + firstColumn];
			LMatrix[row * AlignedRowLength + firstColumn] = LMatrix[row * AlignedRowLength + secondColumn];
			LMatrix[row * AlignedRowLength + secondColumn] = swapped;
		}
	}

	public void ExchangeColumnsU(int firstColumn, int secondColumn)
	{
		int row;
		for (row = 0; row < SubSize; row++)
		{
			float swapped;

			swapped = UMatrix[row * AlignedRowLength + firstColumn];
			UMatrix[row * AlignedRowLength + firstColumn] = UMatrix[row * AlignedRowLength + secondColumn];
			UMatrix[row * AlignedRowLength + secondColumn] = swapped;
		}
	}

	public void MultiplyVectorWithL()
	{
		int row;
		for (row = SubSize - 1; row >= 0; row--)
		{
			float sum = AlignedRowOperations.LargeDotProduct(LMatrix, row * AlignedRowLength, MultiplicandVector, 0, SubSize, true);
			TemporaryVector[row] = sum;
		}
	}

	public void SolveVectorWithU()
	{
		int row;
		for (row = SubSize - 1; row >= 0; row--)
		{
			float leftSum = 0.0f;
			int column;
			for (column = SubSize - 1; column > row; column--)
			{
				leftSum += UMatrix[row * AlignedRowLength + column] * TemporaryVector[column];
			}
			float result = TemporaryVector[row] - leftSum;
			TemporaryVector[row] = result;
			OutputVector[row] = result;
		}
	}

	public void SolveLinearEquation()
	{
		int row;
		for (row = SubSize - 1; row >= 0; row--)
		{
			MultiplicandVector[row] = InputVector[row];
		}
		MultiplyVectorWithL();
		SolveVectorWithU();
	}

	public void AddNegativeRowL(int sourceRow, int targetRow, float factor)
	{
		int sourceRowStart = sourceRow * AlignedRowLength;
		int targetRowStart = targetRow * AlignedRowLength;

		AlignedRowOperations.AddMultipleRow(LMatrix, targetRowStart, LMatrix, sourceRowStart, -factor, SubSize, false);
	}
}
