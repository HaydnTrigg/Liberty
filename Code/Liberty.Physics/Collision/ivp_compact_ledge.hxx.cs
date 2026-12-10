global using static Liberty.Physics.ivp_compact_ledge;

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Liberty.Physics;

public static class ivp_compact_ledge
{
	public const int IVP_MAX_TRIANGLES_PER_LEDGE = 8192;
	public const float IVP_COMPACT_BOUNDINGBOX_STEP_SIZE = (1.0f / 250.0f);
	public const int IVP_CLT_N_DIRECTIONS = 3;
}

public partial struct IVP_U_Float_Point
{

	public void set_client_data(uint cl)
	{
		hesse_val = BitConverter.UInt32BitsToSingle(cl);
	}

	public readonly uint get_client_data()
	{
		return BitConverter.SingleToUInt32Bits(hesse_val);
	}
}

[StructLayout(LayoutKind.Sequential, Size = 4)]
public unsafe partial struct IVP_Compact_Edge
{
	internal static readonly int[] next_table = { 0, 1 * sizeof(IVP_Compact_Edge), 1 * sizeof(IVP_Compact_Edge), -2 * sizeof(IVP_Compact_Edge) };
	internal static readonly int[] prev_table = { 0, 2 * sizeof(IVP_Compact_Edge), -1 * sizeof(IVP_Compact_Edge), -1 * sizeof(IVP_Compact_Edge) };

	private uint bits;

	private readonly IVP_Compact_Edge* self => (IVP_Compact_Edge*)Unsafe.AsPointer(ref Unsafe.AsRef(in this));

	public void set_start_point_index(int val) { bits = (bits & ~0xffffu) | ((uint)val & 0xffff); }
	public void set_opposite_index(int val) { bits = (bits & ~(0x7fffu << 16)) | (((uint)val & 0x7fff) << 16); }
	public void set_is_virtual(uint val) { bits = (bits & 0x7fffffffu) | ((val & 1) << 31); }

	public readonly int get_start_point_index() { return (int)(bits & 0xffff); }
	public readonly int get_opposite_index() { return ((int)(bits << 1)) >> 17; }
	public readonly int get_is_virtual() { return (int)(bits >> 31); }

	public readonly IVP_Compact_Poly_Point* get_start_point(IVP_Compact_Ledge* c_ledge)
	{
		return &c_ledge->get_point_array()[this.get_start_point_index()];
	}

	public readonly IVP_Compact_Triangle* get_triangle()
	{
		return (IVP_Compact_Triangle*)(((nuint)self) & ~(nuint)0x0f);
	}

	public readonly int get_edge_index()
	{
		int idx = (((int)(((nuint)self) & 0x0c)) >> 2) - 1;
		return idx;
	}

	public readonly IVP_Compact_Edge* get_opposite()
	{
		int idx = get_opposite_index();
		return (IVP_Compact_Edge*)(self + idx);
	}

	public readonly IVP_Compact_Edge* get_next()
	{
		int idx = (int)(((nuint)self) & 0x0c);
		return (IVP_Compact_Edge*)(((byte*)self) + next_table[idx >> 2]);
	}

	public readonly IVP_Compact_Edge* get_prev()
	{
		int idx = (int)(((nuint)self) & 0x0c);
		return (IVP_Compact_Edge*)(((byte*)self) + prev_table[idx >> 2]);
	}

	public readonly IVP_Compact_Ledge* get_compact_ledge()
	{
		IVP_Compact_Triangle* c_tri = this.get_triangle();
		c_tri -= c_tri->get_tri_index();
		return (IVP_Compact_Ledge*)(((byte*)c_tri) - sizeof(IVP_Compact_Ledge));
	}
}

[StructLayout(LayoutKind.Sequential, Size = 16)]
public unsafe partial struct IVP_Compact_Triangle
{
	private uint bits;

	public IVP_Array3<IVP_Compact_Edge> c_three_edges;

	private readonly IVP_Compact_Triangle* self => (IVP_Compact_Triangle*)Unsafe.AsPointer(ref Unsafe.AsRef(in this));

	public void set_tri_index(int val) { bits = (bits & ~0xfffu) | ((uint)val & 0xfff); }
	public void set_pierce_index(int val) { bits = (bits & ~(0xfffu << 12)) | (((uint)val & 0xfff) << 12); }
	public void set_material_index(int val) { bits = (bits & ~(0x7fu << 24)) | (((uint)val & 0x7f) << 24); }
	public void set_is_virtual(uint val) { bits = (bits & 0x7fffffffu) | ((val & 1) << 31); }

	public readonly int get_tri_index() { return (int)(bits & 0xfff); }
	public readonly int get_pierce_index() { return (int)((bits >> 12) & 0xfff); }
	public readonly int get_material_index() { return (int)((bits >> 24) & 0x7f); }
	public readonly int get_is_virtual() { return (int)(bits >> 31); }

	public readonly IVP_Compact_Edge* get_first_edge() { return (IVP_Compact_Edge*)Unsafe.AsPointer(ref self->c_three_edges[0]); }

	public readonly IVP_Compact_Edge* get_edge(int index) { return (IVP_Compact_Edge*)Unsafe.AsPointer(ref self->c_three_edges[index]); }

	public readonly IVP_Compact_Ledge* get_compact_ledge()
	{
		IVP_Compact_Triangle* c_tri = self;
		c_tri -= c_tri->get_tri_index();
		return (IVP_Compact_Ledge*)(((byte*)c_tri) - sizeof(IVP_Compact_Ledge));
	}

	public readonly IVP_Compact_Triangle* get_next_tri() { return self + 1; }
}

[StructLayout(LayoutKind.Sequential, Size = 16)]
public unsafe partial struct IVP_Compact_Ledge
{
	internal int c_point_offset;
	internal int ledgetree_node_offset;
	private uint bits;
	internal short n_triangles;
	internal short for_future_use;

	internal uint has_chilren_flag
	{
		readonly get => bits & 0x3;
		set => bits = (bits & ~0x3u) | (value & 0x3);
	}

	internal IVP_BOOL is_compact_flag
	{
		readonly get => (IVP_BOOL)(((int)(bits << 28)) >> 30);
		set => bits = (bits & ~(0x3u << 2)) | (((uint)value & 0x3) << 2);
	}

	internal uint dummy
	{
		readonly get => (bits >> 4) & 0xf;
		set => bits = (bits & ~(0xfu << 4)) | ((value & 0xf) << 4);
	}

	internal uint size_div_16
	{
		readonly get => bits >> 8;
		set => bits = (bits & 0xffu) | ((value & 0xffffff) << 8);
	}

	private readonly IVP_Compact_Ledge* self => (IVP_Compact_Ledge*)Unsafe.AsPointer(ref Unsafe.AsRef(in this));

	internal void set_offset_ledge_points(int offset)
	{
		c_point_offset = offset;
	}

	internal void set_size(int size) { size_div_16 = (uint)(size >> 4); }
	internal void set_is_compact(IVP_BOOL x) { is_compact_flag = x; }

	public readonly IVP_Compact_Poly_Point* get_point_array() { return (IVP_Compact_Poly_Point*)(((byte*)self) + c_point_offset); }

	public readonly IVP_Compact_Triangle* get_first_triangle() { return (IVP_Compact_Triangle*)(self + 1); }
	public readonly IVP_BOOL is_terminal() { return ivp_bool(has_chilren_flag == 0); }

	public readonly IVP_Compact_Ledgetree_Node* get_ledgetree_node() { return (IVP_Compact_Ledgetree_Node*)(((byte*)self) + ledgetree_node_offset); }

	public readonly int get_n_triangles() { return n_triangles; }

	public readonly int get_size() { return (int)size_div_16 * 16; }
	public readonly IVP_BOOL is_compact() { return is_compact_flag; }
	public readonly int get_client_data() { return ledgetree_node_offset; }
	public void set_client_data(uint x) { if (is_terminal() != IVP_FALSE) ledgetree_node_offset = (int)x; }
}

[StructLayout(LayoutKind.Sequential, Size = 28)]
public unsafe partial struct IVP_Compact_Ledgetree_Node
{
	public int offset_right_node;
	public int offset_compact_ledge;
	public IVP_U_Float_Point3 center;
	public IVP_FLOAT radius;
	public IVP_Array3<byte> box_sizes;
	public byte free_0;

	private readonly IVP_Compact_Ledgetree_Node* self => (IVP_Compact_Ledgetree_Node*)Unsafe.AsPointer(ref Unsafe.AsRef(in this));

	public readonly IVP_Compact_Ledge* get_compact_ledge()
	{
		byte* @base = (byte*)self;
		@base += this.offset_compact_ledge;
		return (IVP_Compact_Ledge*)@base;
	}

	public readonly IVP_Compact_Ledgetree_Node* left_son()
	{
		return self + 1;
	}

	public readonly IVP_Compact_Ledgetree_Node* right_son()
	{
		return (IVP_Compact_Ledgetree_Node*)(((byte*)self) + this.offset_right_node);
	}

	public readonly IVP_BOOL is_terminal()
	{
		if (offset_right_node == 0) return IVP_TRUE;
		else return IVP_FALSE;
	}

	public readonly IVP_Compact_Ledge* get_compact_hull()
	{
		if (this.offset_compact_ledge != 0)
		{
			return (IVP_Compact_Ledge*)(((byte*)self) + this.offset_compact_ledge);
		}
		else
		{
			return null;
		}
	}
}
