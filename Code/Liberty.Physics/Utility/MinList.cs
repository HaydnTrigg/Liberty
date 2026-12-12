namespace Liberty.Physics.Utility;

internal class MinList
{
	public const float MaxValue = 1e10f;
	public const int Unused = (1 << 16) - 1;
	public const int NoSkip = (1 << 16) - 2;

	internal ushort _capacity;
	internal ushort _firstFree;
	internal MinListElement[] _elements;

	public float MinValue;
	public ushort FirstSkip;
	public ushort FirstElement;
	public ushort ElementCount;

	public object FindMinElement()
	{
		return _elements[FirstElement].Element;
	}

	public bool HasElements()
	{
		return (ElementCount > 0);
	}

	public float FindMinValue()
	{
		return MinValue;
	}

	public MinList(int initialSize = 4)
	{
		_capacity = (ushort)initialSize;
		ElementCount = 0;
		_elements = new MinListElement[_capacity];
		uint index = 0;
		_firstFree = (ushort)index;
		for (; index < _capacity; index++)
		{
			_elements[index].Next = (ushort)(index + 1);
		}

		_elements[_capacity - 1].Next = Unused;
		FirstElement = Unused;

		FirstSkip = Unused;
		MinValue = MaxValue;
	}

	public uint Add(object element, float value)
	{
		uint newIndex;
		ElementCount += 1;
		int slot;

		if (_firstFree != Unused)
		{
			newIndex = _firstFree;
			slot = _firstFree;
			_firstFree = _elements[slot].Next;
		}
		else
		{
			uint index;
			MinListElement[] newElements = new MinListElement[2 * (_capacity + 1)];

			for (index = 0; index < _capacity; index++)
			{
				newElements[index] = _elements[index];
			}

			_capacity = (ushort)(_capacity * 2 + 1);

			_elements = newElements;
			newIndex = index;
			slot = (int)index++;
			_firstFree = (ushort)index;

			for (; index < _capacity; index++)
			{
				_elements[index].Next = (ushort)(index + 1);
			}

			_elements[_capacity - 1].Next = Unused;
		}

		_elements[slot].Element = element;
		_elements[slot].Value = value;

		_elements[slot].SkipNext = NoSkip;

		if (value <= MinValue)
		{
			MinValue = value;
			_elements[slot].Next = FirstElement;
			if (FirstElement != Unused)
			{
				_elements[FirstElement].Previous = (ushort)newIndex;
			}
			FirstElement = (ushort)newIndex;

			_elements[slot].Previous = Unused;

			return newIndex;
		}

		int insertAfter = FirstElement;

		int skipIndex = FirstSkip;
		int maxComparisons = 3;
		while (skipIndex != Unused)
		{
			ref MinListElement skipElement = ref _elements[skipIndex];
			if (skipElement.Value >= value)
			{
				break;
			}
			maxComparisons++;
			insertAfter = skipIndex;
			skipIndex = skipElement.SkipNext;
		}

		int skipStart = insertAfter;
		int comparisonCount = 0;

		int current = insertAfter;
		int next;
		bool inserted = false;
		for (next = _elements[current].Next; next != Unused; next = _elements[current].Next)
		{
			current = next;

			comparisonCount++;
			if (value > _elements[current].Value)
			{
				insertAfter = next;
				continue;
			}
			int previous = insertAfter;
			_elements[slot].Next = _elements[previous].Next;
			_elements[next].Previous = (ushort)newIndex;
			_elements[slot].Previous = (ushort)insertAfter;
			_elements[previous].Next = (ushort)newIndex;
			inserted = true;
			break;
		}
		if (!inserted)
		{
			_elements[slot].Next = (ushort)next;
			_elements[slot].Previous = (ushort)insertAfter;
			_elements[current].Next = (ushort)newIndex;
		}

		if (comparisonCount > maxComparisons)
		{
			int newSkipIndex = skipStart;

			for (int step = 2; step < maxComparisons; step++)
			{
				newSkipIndex = _elements[newSkipIndex].Next;
			}

			int skipNextOfStart = _elements[skipStart].SkipNext;
			ref MinListElement newSkip = ref _elements[newSkipIndex];

			if (skipNextOfStart != NoSkip)
			{
				newSkip.SkipNext = (ushort)skipNextOfStart;
				newSkip.SkipPrevious = (ushort)skipStart;
				if (skipNextOfStart != Unused)
				{
					_elements[skipNextOfStart].SkipPrevious = (ushort)newSkipIndex;
				}
				_elements[skipStart].SkipNext = (ushort)newSkipIndex;
			}
			else
			{
				newSkip.SkipNext = FirstSkip;
				newSkip.SkipPrevious = Unused;
				if (FirstSkip != Unused)
				{
					_elements[FirstSkip].SkipPrevious = (ushort)newSkipIndex;
				}
				FirstSkip = (ushort)newSkipIndex;
			}
		}

		return newIndex;
	}

	public void RemoveElement(uint index)
	{
		ref MinListElement element = ref _elements[index];
		uint previous = element.Previous;
		uint next = element.Next;
		if (previous != Unused)
		{
			_elements[previous].Next = (ushort)next;
			if (next != Unused)
			{
				_elements[next].Previous = (ushort)previous;
			}
		}
		else
		{
			FirstElement = (ushort)next;
			if (next != Unused)
			{
				_elements[next].Previous = (ushort)previous;
				MinValue = _elements[next].Value;
			}
			else
			{
				MinValue = MaxValue;
			}
		}

		uint skipNext = element.SkipNext;
		if (skipNext != NoSkip)
		{
			uint skipPrevious = element.SkipPrevious;
			if (skipNext != Unused)
			{
				_elements[skipNext].SkipPrevious = (ushort)skipPrevious;
			}

			if (skipPrevious == Unused)
			{
				FirstSkip = (ushort)skipNext;
			}
			else
			{
				_elements[skipPrevious].SkipNext = (ushort)skipNext;
			}
		}

		ElementCount -= 1;
		element.Next = _firstFree;
		_firstFree = (ushort)index;
	}
}
