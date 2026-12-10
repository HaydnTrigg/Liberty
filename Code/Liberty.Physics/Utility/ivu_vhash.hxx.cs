global using static Liberty.Physics.ivu_vhash;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Liberty.Physics;

public static class ivu_vhash
{
	public const uint IVP_VHASH_TOUCH_BIT = 0x80000000;
}

public struct IVP_VHash_Elem
{
	public uint hash_index;
	public object elem;
}

public abstract partial class IVP_VHash
{
	protected int size_mm;
	private uint nelems_bits;

	protected IVP_VHash_Elem[] elems;

	protected uint nelems { get => nelems_bits; set => nelems_bits = value & 0xffffff; }

	protected abstract IVP_BOOL compare(object elem0, object elem1);

	public static int hash_index(ReadOnlySpan<byte> key)
	{
		uint c;
		uint index = 0xffffffff;
		int i;
		int k = 0;
		for (i = key.Length - 1; i >= 0; i--)
		{
			c = key[k++];
			index = IVP_Hash_crctab[((int)index ^ (int)c) & 0xff] ^ (index >> 8);
		}
		return (int)(index | IVP_VHASH_TOUCH_BIT);
	}

	public static int hash_index(int key)
	{
		return hash_index(MemoryMarshal.AsBytes(new ReadOnlySpan<int>(in key)));
	}

	public static int fast_hash_index(int key)
	{
		int index = ((key * 1001) >> 16) + key * 75;
		return (int)((uint)index | IVP_VHASH_TOUCH_BIT);
	}

	public int len() { return size_mm + 1; }
	public object element_at(int i) { return elems[i].elem; }

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		elems = null;
	}
}

public struct IVP_VHash_Store_Elem<TValue>
{
	public uint hash_index;
	public object key_elem;
	public TValue elem;
}

public partial class IVP_VHash_Store<TValue>
{
	protected int size;
	protected int size_mm;
	protected int nelems;
	protected IVP_VHash_Store_Elem<TValue>[] elems_store;

	protected static IVP_BOOL compare_store_hash(object pointer0, object pointer1)
	{
		return ivp_bool(pointer0 == pointer1);
	}

	protected static int void_pointer_to_index(object p)
	{
		int help_pointer = p is IVP_Serial s ? s.ivp_serial : RuntimeHelpers.GetHashCode(p);
		return IVP_VHash.hash_index(help_pointer);
	}

	protected static bool is_empty(TValue elem) => EqualityComparer<TValue>.Default.Equals(elem, default);

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		elems_store = null;
	}
}
