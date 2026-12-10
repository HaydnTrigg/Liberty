global using static Liberty.Physics.ivu_memory;

namespace Liberty.Physics;

public static class ivu_memory
{
	public const int IVU_MEM_ALIGN = 0x20;
	public const uint IVU_MEM_MASK = 0xffffffe0;
	public const int IVU_MEMORY_BLOCK_SIZE = 0x8000 - IVU_MEM_ALIGN;
}

public unsafe struct p_Memory_Elem
{
	public p_Memory_Elem* next;
	public fixed byte data[4];
}

public unsafe partial class IVP_U_Memory
{
	private p_Memory_Elem* first_elem;
	private p_Memory_Elem* last_elem;
	private byte* speicherbeginn;
	private byte* speicherende;

	private short transaction_in_use;
	private ushort size_of_external_mem;

	public void start_memory_transaction()
	{
		transaction_in_use++;
	}

	public void end_memory_transaction()
	{
		transaction_in_use--;
		free_mem_transaction();
	}

	private static void* align_to_next_adress(void* p)
	{
		nint adress = (nint)p;
		adress += IVU_MEM_ALIGN - 1;
		adress = adress & ~(nint)(IVU_MEM_ALIGN - 1);
		return (void*)adress;
	}

	public void* get_mem(uint groesse)
	{
		byte* p = speicherbeginn;
		byte* op = p;
		p += groesse;
		p = (byte*)align_to_next_adress(p);

		if (p >= speicherende)
		{
			return (void*)this.neuer_sp_block(groesse);
		}
		else
		{
			speicherbeginn = p;
			return (void*)op;
		}
	}

	public void* get_mem_transaction(uint groesse)
	{
		return get_mem(groesse);
	}

	public void Delete() => Destruct();

	protected virtual void Destruct()
	{
		free_mem();
	}
}
