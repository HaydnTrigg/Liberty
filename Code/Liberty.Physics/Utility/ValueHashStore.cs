using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Liberty.Physics.Utility;

internal class ValueHashStore<TValue>
{
	protected int Size;
	protected int SizeMask;
	protected int ElementCount;
	protected ValueHashStoreElement<TValue>[] Elements;

	protected static bool AreSameKey(object? first, object second)
	{
		return (first == second);
	}

	protected static int KeyToHashIndex(object key)
	{
		int keyNumber = key is ISerialNumbered numbered ? numbered.SerialNumber : RuntimeHelpers.GetHashCode(key);
		return ValueHash.HashIndex(keyNumber);
	}

	protected static bool IsEmpty(TValue? value) => EqualityComparer<TValue>.Default.Equals(value, default);

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		Elements = [];
	}

	public ValueHashStore(int size)
	{
		Size = size;
		SizeMask = size - 1;
		ElementCount = 0;
		Elements = new ValueHashStoreElement<TValue>[size];
	}

	private void Rehash(int newSize)
	{
		ValueHashStoreElement<TValue>[] oldElements = Elements;
		int oldSize = Size;

		Size = newSize;
		SizeMask = newSize - 1;
		Elements = new ValueHashStoreElement<TValue>[newSize];

		int oldSlot = 0;
		int oldElementCount = ElementCount;
		for (int remaining = oldSize - 1; remaining >= 0; remaining--)
		{
			if (!IsEmpty(oldElements[oldSlot].Value))
			{
				this.Add(oldElements[oldSlot].Key, oldElements[oldSlot].Value, (int)oldElements[oldSlot].HashIndex);
			}
			oldSlot++;
		}
		ElementCount = oldElementCount;
	}

	public void Add(object key, TValue value)
	{
		int hashIndex = KeyToHashIndex(key);
		Add(key, value, hashIndex);
	}

	public void Add(object? key, TValue value, int hashIndex)
	{
		if (ElementCount + ElementCount >= Size)
		{
			this.Rehash(Size + Size);
		}

		int idealSlot = hashIndex & SizeMask;
		int slot = idealSlot;
		ElementCount++;
		for (; ; slot = (slot + 1) & SizeMask)
		{
			ref ValueHashStoreElement<TValue> entry = ref Elements[slot];
			if (entry.Key == null) break;
			int entryIdealSlot = (int)(entry.HashIndex & (uint)SizeMask);
			if (idealSlot >= entryIdealSlot) continue;

			object? displacedKey = entry.Key;
			TValue displacedValue = entry.Value;
			int displacedHashIndex = (int)entry.HashIndex;
			entry.Key = key;
			entry.Value = value;
			entry.HashIndex = (uint)hashIndex;
			key = displacedKey;
			value = displacedValue;
			hashIndex = displacedHashIndex;
			idealSlot = entryIdealSlot;
		}
		Elements[slot].Key = key;
		Elements[slot].Value = value;
		Elements[slot].HashIndex = (uint)hashIndex;
	}

	public TValue Remove(object key)
	{
		int hashIndex = KeyToHashIndex(key);
		return Remove(key, (uint)hashIndex);
	}

	public TValue Remove(object key, uint hashIndex)
	{
		int index = (int)(hashIndex & (uint)SizeMask);
		int slot = index;

		for (; ; slot = (slot + 1) & SizeMask)
		{
			ref ValueHashStoreElement<TValue> entry = ref Elements[slot];
			if ((entry.HashIndex | ValueHash.TouchBit) != hashIndex) continue;
			if (AreSameKey(entry.Key, key))
			{
				break;
			}
		}
		TValue removedValue;
		removedValue = Elements[slot].Value;
		ElementCount--;
		int freeSlot = slot;

		int idealSlotOfLastElement = SizeMask;
		if (Elements[SizeMask].Key != null)
		{
			idealSlotOfLastElement = (int)(Elements[SizeMask].HashIndex & (uint)SizeMask);
		}

		for (slot = (slot + 1) & SizeMask; ; slot = (slot + 1) & SizeMask)
		{
			ref ValueHashStoreElement<TValue> nextEntry = ref Elements[slot];
			if (nextEntry.Key == null) break;
			int idealSlot = (int)(nextEntry.HashIndex & (uint)SizeMask);

			if (slot > freeSlot)
			{
				if (idealSlot < idealSlotOfLastElement)
				{
					if (idealSlot > freeSlot) continue;
				}
				else if (idealSlot == idealSlotOfLastElement)
				{
					if (idealSlot <= slot)
					{
						if (idealSlot > freeSlot) continue;
					}
				}
			}
			else
			{
				if (freeSlot != SizeMask) break;
				if (idealSlot < idealSlotOfLastElement) continue;
			}

			Elements[freeSlot] = nextEntry;
			freeSlot = slot;
		}
		Elements[freeSlot].Key = null;
		Elements[freeSlot].HashIndex = 0;

		return removedValue;
	}

	public TValue? Find(object key)
	{
		uint hashIndex = (uint)KeyToHashIndex(key);
		return Find(key, hashIndex);
	}

	public TValue? Find(object key, uint hashIndex)
	{
		int slot = (int)(hashIndex & (uint)SizeMask);
		int searchedSoFar = 0;

		for (; ; slot = (slot + 1) & SizeMask)
		{
			if (searchedSoFar >= Size) break;
			searchedSoFar++;
			ref ValueHashStoreElement<TValue> entry = ref Elements[slot];
			if (IsEmpty(entry.Value)) break;
			if ((entry.HashIndex | ValueHash.TouchBit) != hashIndex) continue;
			if (!AreSameKey(entry.Key, key))
			{
				continue;
			}
			return entry.Value;
		}
		return default;
	}

	public void ChangeValue(object key, TValue newValue)
	{
		uint hashIndex = (uint)KeyToHashIndex(key);
		int slot = (int)(hashIndex & (uint)SizeMask);
		int searchedSoFar = 0;

		for (; ; slot = (slot + 1) & SizeMask)
		{
			if (searchedSoFar >= Size) break;
			searchedSoFar++;
			ref ValueHashStoreElement<TValue> entry = ref Elements[slot];
			if (IsEmpty(entry.Value)) break;
			if ((entry.HashIndex | ValueHash.TouchBit) != hashIndex) continue;
			if (!AreSameKey(entry.Key, key))
			{
				continue;
			}
			entry.Value = newValue;
			return;
		}
		return;
	}
}
