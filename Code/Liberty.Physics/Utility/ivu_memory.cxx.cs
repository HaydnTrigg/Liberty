using System.Runtime.InteropServices;

namespace Liberty.Physics;

public static unsafe partial class ivu_types
{
	public static void* p_malloc(uint size)
	{
		return NativeMemory.Alloc(size);
	}

	public static byte* p_calloc(int nelem, int size)
	{
		int s = nelem * size;

		byte* sp = (byte*)NativeMemory.Alloc((nuint)s);

		NativeMemory.Clear(sp, (nuint)s);
		return sp;
	}

	public static void p_free(void* data)
	{
		NativeMemory.Free(data);
	}

	public static void* ivp_malloc_aligned(int size, int alignment)
	{
		return NativeMemory.AlignedAlloc((nuint)size, (nuint)alignment);
	}

	public static void ivp_free_aligned(void* data)
	{
		NativeMemory.AlignedFree(data);
	}
}

public unsafe partial class IVP_U_Memory
{
	public void init_mem_transaction_usage(byte* external_mem = null, int size = 0)
	{
		transaction_in_use = 0;
		if (external_mem != null)
		{
			size_of_external_mem = (ushort)(size - IVU_MEM_ALIGN);
			p_Memory_Elem* memelem = (p_Memory_Elem*)external_mem;
			memelem->next = last_elem;
			last_elem = memelem;
			byte* tmp = (byte*)align_to_next_adress(&memelem->data[0]);
			speicherbeginn = tmp;
			speicherende = tmp + size_of_external_mem;
		}
		else
		{
			size_of_external_mem = 0;
			neuer_sp_block(0);
		}
		first_elem = last_elem;
	}

	private void free_mem_transaction()
	{
		p_Memory_Elem* f, n;
		for (f = last_elem; f != null; f = n)
		{
			n = f->next;
			if (f == first_elem)
			{
				break;
			}
			p_free(f);
		}
		speicherbeginn = (byte*)align_to_next_adress(&first_elem->data[0]);

		nuint ng;
		if (size_of_external_mem != 0)
		{
			ng = size_of_external_mem;
		}
		else
		{
			ng = IVU_MEMORY_BLOCK_SIZE;
		}
		speicherende = speicherbeginn + ng;
		last_elem = first_elem;
	}

	public byte* neuer_sp_block(uint groesse)
	{
		nuint ng = (nuint)(IVU_MEMORY_BLOCK_SIZE - sizeof(p_Memory_Elem));
		groesse += IVU_MEM_ALIGN - 1;
		groesse &= IVU_MEM_MASK;
		if (groesse > ng) ng = groesse;
		p_Memory_Elem* memelem = (p_Memory_Elem*)p_malloc((uint)((nuint)sizeof(p_Memory_Elem) + ng + IVU_MEM_ALIGN));
		memelem->next = last_elem;
		last_elem = memelem;
		byte* tmp = (byte*)align_to_next_adress(&memelem->data[0]);
		speicherbeginn = tmp + groesse;
		speicherende = tmp + ng;
		return tmp;
	}

	public IVP_U_Memory()
	{
		init_mem();
	}

	public void init_mem()
	{
		transaction_in_use = 3;
		size_of_external_mem = 0;
		speicherbeginn = null;
		speicherende = null;
		last_elem = null;
		first_elem = null;
	}

	public void free_mem()
	{
		p_Memory_Elem* f, n;
		for (f = last_elem; f != null; f = n)
		{
			n = f->next;
			if (this.size_of_external_mem != 0 && f == first_elem)
			{
				break;
			}
			p_free(f);
		}
		speicherbeginn = null;
		speicherende = null;
		last_elem = null;
		first_elem = null;
	}
}
