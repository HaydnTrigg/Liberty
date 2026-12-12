using System.Runtime.CompilerServices;

namespace Liberty.Physics.Utility;

internal class MinHash
{
	internal uint _bucketCount;
	private MinHashElement[] _minimumTree;
	internal MinHashElement[] _buckets;

	public int ElementCount;

	public object FindMinElement() { if (_minimumTree[1] == null) return null; else return _minimumTree[1].Element; }
	public float FindMinValue() { return _minimumTree[1].Value; }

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

		_buckets = new MinHashElement[_bucketCount];
		_minimumTree = new MinHashElement[_bucketCount * 2];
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
			if (_minimumTree[index] != null && value >= _minimumTree[index].Value)
			{
				break;
			}
			_minimumTree[index] = element;
		}
	}

	private void UpdateTreeForRemovedMinimum(MinHashElement element, int index)
	{
		{
			MinHashElement newMinimum = _buckets[index];
			MinHashElement candidate;
			candidate = newMinimum;
			if (candidate != null)
			{
				for (candidate = candidate.Next; candidate != null; candidate = candidate.Next)
				{
					if (candidate.Value < newMinimum.Value ||
						(candidate.Value == newMinimum.Value && candidate.SortIndex < newMinimum.SortIndex))
					{
						newMinimum = candidate;
					}
				}
			}
			_minimumTree[_bucketCount + index] = newMinimum;
		}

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
			if (_minimumTree[leftChild] == null)
			{
				_minimumTree[index] = _minimumTree[leftChild + 1];
			}
			else if (_minimumTree[leftChild + 1] == null)
			{
				_minimumTree[index] = _minimumTree[leftChild];
			}
			else
			{
				if (_minimumTree[leftChild].Value < _minimumTree[leftChild + 1].Value ||
					(_minimumTree[leftChild].Value == _minimumTree[leftChild + 1].Value && _minimumTree[leftChild].SortIndex < _minimumTree[leftChild + 1].SortIndex))
				{
					_minimumTree[index] = _minimumTree[leftChild];
				}
				else
				{
					_minimumTree[index] = _minimumTree[leftChild + 1];
				}
			}
		}
	}

	public void Add(object element, float value)
	{
		int bucketIndex = BucketIndex(element);
		MinHashElement newElement = new MinHashElement();
		newElement.SortIndex = s_sortCounter++;
		newElement.Element = element;
		newElement.Next = _buckets[bucketIndex];
		_buckets[bucketIndex] = newElement;
		newElement.Value = value;
		ElementCount++;
		if (_minimumTree[_bucketCount + bucketIndex] == null || value < _minimumTree[_bucketCount + bucketIndex].Value)
		{
			this.UpdateTreeForNewMinimum(newElement, bucketIndex);
		}
	}

	public void Remove(object element)
	{
		int bucketIndex = BucketIndex(element);
		MinHashElement current, previous;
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
				current = null;
				ElementCount--;
				return;
			}
			previous = current;
		}
	}

	public void RemoveMin()
	{
		object minimum = this.FindMinElement();
		if (minimum != null)
		{
			this.Remove(minimum);
		}
	}
}
