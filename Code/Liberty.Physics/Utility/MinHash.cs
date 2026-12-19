using System;
using System.Runtime.CompilerServices;

namespace Liberty.Physics.Utility;

internal class MinHash
{
	internal uint _bucketCount;
	private MinHashElement?[] _minimumTree;
	internal MinHashElement?[] _buckets;
	private MinHashElement? _free;

	public int ElementCount;

	public object? FindMinElement() => _minimumTree[1]?.Element;
	private MinHashElement Minimum => _minimumTree[1] ?? throw new InvalidOperationException("The hash is empty.");

	public float FindMinValue() => Minimum.Value;

	private static int s_sortCounter = 1;

	private int BucketIndex(object key)
	{
		int identityHash = RuntimeHelpers.GetHashCode(key);
		uint scaled = (uint)(identityHash * 101);
		uint mixed = (scaled >> 8) + (uint)(identityHash * 1001);
		return (int)(mixed & (_bucketCount - 1));
	}

	public MinHash(int size = 256)
	{
		_bucketCount = (uint)size;

		_buckets = new MinHashElement?[_bucketCount];
		_minimumTree = new MinHashElement?[_bucketCount * 2];
		ElementCount = 0;
	}

	private void UpdateTreeForNewMinimum(MinHashElement element, int index)
	{
		uint height;
		float value = element.Value;
		index += (int)_bucketCount;
		_minimumTree[index] = element;
		for (height = _bucketCount >> 1; height > 0; height >>= 1)
		{
			index = index >> 1;
			if (_minimumTree[index] is { } minimum && value >= minimum.Value)
			{
				break;
			}
			_minimumTree[index] = element;
		}
	}

	private void UpdateTreeForRemovedMinimum(MinHashElement element, int index)
	{
		MinHashElement? newMinimum = _buckets[index];
		if (newMinimum != null)
		{
			for (MinHashElement? candidate = newMinimum.Next; candidate != null; candidate = candidate.Next)
			{
				if (candidate.Value < newMinimum.Value ||
					(candidate.Value == newMinimum.Value && candidate.SortIndex < newMinimum.SortIndex))
				{
					newMinimum = candidate;
				}
			}
		}
		_minimumTree[_bucketCount + index] = newMinimum;

		uint height;
		index += (int)_bucketCount;
		for (height = _bucketCount >> 1; height > 0; height >>= 1)
		{
			index = index >> 1;
			if (element != _minimumTree[index])
			{
				break;
			}
			int leftChild = index * 2;
			MinHashElement? left = _minimumTree[leftChild], right = _minimumTree[leftChild + 1];
			if (left == null)
			{
				_minimumTree[index] = right;
			}
			else if (right == null)
			{
				_minimumTree[index] = left;
			}
			else
			{
				if (left.Value < right.Value || (left.Value == right.Value && left.SortIndex < right.SortIndex))
				{
					_minimumTree[index] = left;
				}
				else
				{
					_minimumTree[index] = right;
				}
			}
		}
	}

	public void Clear()
	{
		for (int bucketIndex = 0; bucketIndex < _bucketCount; bucketIndex++)
		{
			while (_buckets[bucketIndex] is { } element)
			{
				_buckets[bucketIndex] = element.Next;
				Free(element);
			}
		}
		Array.Clear(_minimumTree);
		ElementCount = 0;
	}

	private void Free(MinHashElement element)
	{
		element.Element = null;
		element.Next = _free;
		_free = element;
	}

	public void Add(object element, float value)
	{
		int bucketIndex = BucketIndex(element);
		MinHashElement newElement = _free ?? new MinHashElement();
		_free = newElement.Next;
		newElement.Element = element;
		newElement.SortIndex = s_sortCounter++;
		newElement.Next = _buckets[bucketIndex];
		_buckets[bucketIndex] = newElement;
		newElement.Value = value;
		ElementCount++;
		if (_minimumTree[_bucketCount + bucketIndex] is not { } bucketMinimum || value < bucketMinimum.Value)
		{
			this.UpdateTreeForNewMinimum(newElement, bucketIndex);
		}
	}

	public void Remove(object element)
	{
		int bucketIndex = BucketIndex(element);
		MinHashElement? current, previous;
		previous = null;
		for (current = _buckets[bucketIndex]; current != null; current = current.Next)
		{
			if (current.Element == element)
			{
				if (previous != null)
				{
					previous.Next = current.Next;
				}
				else
				{
					_buckets[bucketIndex] = current.Next;
				}
				if (current == _minimumTree[_bucketCount + bucketIndex])
				{
					UpdateTreeForRemovedMinimum(current, bucketIndex);
				}
				Free(current);
				ElementCount--;
				return;
			}
			previous = current;
		}
	}

	public void RemoveMin()
	{
		object? minimum = this.FindMinElement();
		if (minimum != null)
		{
			this.Remove(minimum);
		}
	}
}
