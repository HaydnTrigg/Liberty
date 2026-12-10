global using static Liberty.Physics.ivp_compact_surface;

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Liberty.Physics;

public static class ivp_compact_surface
{
	public const float IVP_COMPACT_SURFACE_DEVIATION_STEP_SIZE = (1.0f / 250.0f);
}

[StructLayout(LayoutKind.Sequential, Size = 48)]
public unsafe partial struct IVP_Compact_Surface
{
	public IVP_U_Float_Point3 mass_center;
	public IVP_U_Float_Point3 rotation_inertia;
	public IVP_FLOAT upper_limit_radius;
	private uint bits;
	public int offset_ledgetree_root;
	public IVP_Array3<int> dummy;

	public uint max_factor_surface_deviation
	{
		readonly get => bits & 0xff;
		set => bits = (bits & ~0xffu) | (value & 0xff);
	}

	public int byte_size
	{
		readonly get => ((int)bits) >> 8;
		set => bits = (bits & 0xffu) | (((uint)value & 0xffffff) << 8);
	}

	public readonly int get_size() { return byte_size; }

	public readonly IVP_Compact_Ledgetree_Node* get_compact_ledge_tree_root()
	{
		byte* @base = (byte*)Unsafe.AsPointer(ref Unsafe.AsRef(in this)) + this.offset_ledgetree_root;
		return (IVP_Compact_Ledgetree_Node*)@base;
	}
}
