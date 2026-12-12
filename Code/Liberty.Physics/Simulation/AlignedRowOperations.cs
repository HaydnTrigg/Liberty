namespace Liberty.Physics.Simulation;

internal static class AlignedRowOperations
{
	public const int BlockSize = 4;
	public const uint BlockMask = 0xfffffffc;

	public static void AddMultipleRow(float[] target, int targetIndex, float[] source, int sourceIndex, float factor, int size, bool addressAligned)
	{
		if (!addressAligned)
		{
			int alignedSourceIndex = sourceIndex & ~(BlockSize - 1);
			targetIndex &= ~(BlockSize - 1);
			size += sourceIndex - alignedSourceIndex;
			sourceIndex = alignedSourceIndex;
		}

		for (int remaining = size; remaining > 0; remaining -= BlockSize)
		{
			float firstValue = source[sourceIndex + 0] * factor;
			float secondValue = source[sourceIndex + 1] * factor;
			float thirdValue = source[sourceIndex + 2] * factor;
			float fourthValue = source[sourceIndex + 3] * factor;
			firstValue += target[targetIndex + 0];
			secondValue += target[targetIndex + 1];
			thirdValue += target[targetIndex + 2];
			fourthValue += target[targetIndex + 3];
			target[targetIndex + 0] = firstValue;
			target[targetIndex + 1] = secondValue;
			target[targetIndex + 2] = thirdValue;
			target[targetIndex + 3] = fourthValue;
			targetIndex += BlockSize;
			sourceIndex += BlockSize;
		}
	}

	public static float LargeDotProduct(float[] firstVector, int firstIndex, float[] secondVector, int secondIndex, int size, bool addressAligned)
	{
		if (!addressAligned)
		{
			int alignedFirstIndex = firstIndex & ~(BlockSize - 1);
			secondIndex &= ~(BlockSize - 1);
			size += firstIndex - alignedFirstIndex;
			firstIndex = alignedFirstIndex;
		}
		float sum = 0.0f;
		for (int elementIndex = size - 1; elementIndex >= 0; elementIndex--)
		{
			sum += firstVector[firstIndex + elementIndex] * secondVector[secondIndex + elementIndex];
		}
		return sum;
	}

	public static void MultiplyRow(float[] target, int targetIndex, float factor, int size, bool addressAligned)
	{
		if (!addressAligned)
		{
			int alignedIndex = targetIndex & ~(BlockSize - 1);
			size += targetIndex - alignedIndex;
			targetIndex = alignedIndex;
		}
		for (int remaining = size; remaining > 0; remaining -= BlockSize)
		{
			float firstValue = target[targetIndex + 0] * factor;
			float secondValue = target[targetIndex + 1] * factor;
			float thirdValue = target[targetIndex + 2] * factor;
			float fourthValue = target[targetIndex + 3] * factor;
			target[targetIndex + 0] = firstValue;
			target[targetIndex + 1] = secondValue;
			target[targetIndex + 2] = thirdValue;
			target[targetIndex + 3] = fourthValue;
			targetIndex += BlockSize;
		}
	}

	public static void ExchangeRows(float[] firstTarget, int firstTargetIndex, float[] secondTarget, int secondTargetIndex, int size, bool addressAligned)
	{
		if (!addressAligned)
		{
			int alignedIndex = firstTargetIndex & ~(BlockSize - 1);
			size += firstTargetIndex - alignedIndex;
			firstTargetIndex = alignedIndex;
			secondTargetIndex &= ~(BlockSize - 1);
		}
		for (int remaining = size; remaining > 0; remaining -= BlockSize)
		{
			for (int lane = 0; lane < BlockSize; lane++)
			{
				float swapped = firstTarget[firstTargetIndex + lane];
				firstTarget[firstTargetIndex + lane] = secondTarget[secondTargetIndex + lane];
				secondTarget[secondTargetIndex + lane] = swapped;
			}
			firstTargetIndex += BlockSize;
			secondTargetIndex += BlockSize;
		}
	}

	public static void CopyRow(float[] target, int targetIndex, float[] source, int sourceIndex, int size, bool addressAligned)
	{
		if (!addressAligned)
		{
			int alignedSourceIndex = sourceIndex & ~(BlockSize - 1);
			size += sourceIndex - alignedSourceIndex;
			sourceIndex = alignedSourceIndex;
			targetIndex &= ~(BlockSize - 1);
		}
		for (int remaining = size - 1; remaining >= 0; remaining -= BlockSize)
		{
			for (int lane = 0; lane < BlockSize; lane++)
			{
				target[targetIndex + lane] = source[sourceIndex + lane];
			}
			targetIndex += BlockSize;
			sourceIndex += BlockSize;
		}
	}

	public static void SetRowToZero(float[] target, int targetIndex, int size, bool addressAligned)
	{
		if (!addressAligned)
		{
			int alignedIndex = targetIndex & ~(BlockSize - 1);
			size += targetIndex - alignedIndex;
			targetIndex = alignedIndex;
		}
		for (int remaining = size - 1; remaining >= 0; remaining -= BlockSize)
		{
			for (int lane = 0; lane < BlockSize; lane++)
			{
				target[targetIndex + lane] = 0.0f;
			}
			targetIndex += BlockSize;
		}
	}
}
