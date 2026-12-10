global using static Liberty.Physics.ivu_hash;

using System;

namespace Liberty.Physics;

public class IVP_Hash_Elem
{
	public IVP_Hash_Elem next;
	public nint value;
	public byte[] key;
}

public partial class IVP_Hash
{
	private int key_size;
	private int size;
	private nint not_found_value;
	private IVP_Hash_Elem[] elems;
}
