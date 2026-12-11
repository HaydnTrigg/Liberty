using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace Liberty.Physics;

internal sealed class IVP_Compact_Surface_Reader
{
	private const int NODE_SIZE = 28;
	private const int LEDGE_SIZE = 16;
	private const int TRIANGLE_SIZE = 16;
	private const int EDGE_SIZE = 4;
	private const int POINT_SIZE = 16;

	private readonly byte[] image;
	private readonly List<(IVP_Compact_Ledgetree_Node node, int ledge_offset)> node_ledges = new();
	private readonly Dictionary<int, IVP_Compact_Ledgetree_Node> nodes = new();
	private readonly Dictionary<int, IVP_Compact_Ledge> ledges = new();

	private IVP_Compact_Surface_Reader(byte[] image)
	{
		this.image = image;
	}

	public static IVP_Compact_Surface read(ReadOnlySpan<byte> image)
	{
		return new IVP_Compact_Surface_Reader(image.ToArray()).read_surface();
	}

	private int read_int(int offset) => BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(offset));
	private uint read_uint(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(offset));
	private float read_float(int offset) => BinaryPrimitives.ReadSingleLittleEndian(image.AsSpan(offset));

	private IVP_U_Float_Point3 read_point3(int offset)
	{
		IVP_U_Float_Point3 p = default;
		p.k[0] = read_float(offset);
		p.k[1] = read_float(offset + 4);
		p.k[2] = read_float(offset + 8);
		return p;
	}

	private IVP_Compact_Surface read_surface()
	{
		IVP_Compact_Surface surface = new IVP_Compact_Surface();
		surface.mass_center = read_point3(0);
		surface.rotation_inertia = read_point3(12);
		surface.upper_limit_radius = read_float(24);
		surface.max_factor_surface_deviation = read_uint(28) & 0xff;
		surface.set_compact_ledge_tree_root(read_node(read_int(32)));

		IVP_Compact_Poly_Point[] points = read_points(out int first_point_offset);
		foreach ((IVP_Compact_Ledgetree_Node node, int ledge_offset) in node_ledges)
		{
			node.set_compact_ledge(read_ledge(ledge_offset, points, first_point_offset));
		}
		return surface;
	}

	private IVP_Compact_Ledgetree_Node read_node(int offset)
	{
		IVP_Compact_Ledgetree_Node node = new IVP_Compact_Ledgetree_Node();
		nodes.Add(offset, node);
		int offset_right_node = read_int(offset);
		int offset_compact_ledge = read_int(offset + 4);
		node.center = read_point3(offset + 8);
		node.radius = read_float(offset + 20);
		for (int i = 0; i < IVP_CLT_N_DIRECTIONS; i++)
		{
			node.box_sizes[i] = image[offset + 24 + i];
		}
		if (offset_compact_ledge != 0)
		{
			node_ledges.Add((node, offset + offset_compact_ledge));
		}
		if (offset_right_node != 0)
		{
			node.set_sons(read_node(offset + NODE_SIZE), read_node(offset + offset_right_node));
		}
		return node;
	}

	private IVP_Compact_Poly_Point[] read_points(out int first_point_offset)
	{
		int start = int.MaxValue, end = int.MinValue;
		foreach ((_, int ledge_offset) in node_ledges)
		{
			int count = count_points(ledge_offset);
			if (count == 0) continue;
			int first = ledge_offset + read_int(ledge_offset);
			start = Math.Min(start, first);
			end = Math.Max(end, first + count * POINT_SIZE);
		}
		first_point_offset = start;
		if (start > end)
		{
			return Array.Empty<IVP_Compact_Poly_Point>();
		}

		IVP_Compact_Poly_Point[] points = new IVP_Compact_Poly_Point[(end - start) / POINT_SIZE];
		foreach ((_, int ledge_offset) in node_ledges)
		{
			int count = count_points(ledge_offset);
			int first = ledge_offset + read_int(ledge_offset);
			if (count != 0 && (first - start) % POINT_SIZE != 0)
			{
				throw new InvalidDataException("compact surface: misaligned ledge points");
			}
			for (int i = 0; i < count; i++)
			{
				int offset = first + i * POINT_SIZE;
				ref IVP_Compact_Poly_Point p = ref points[(offset - start) / POINT_SIZE];
				p.k[0] = read_float(offset);
				p.k[1] = read_float(offset + 4);
				p.k[2] = read_float(offset + 8);
				p.hesse_val = read_float(offset + 12);
			}
		}
		return points;
	}

	private int count_points(int ledge_offset)
	{
		int n_triangles = read_n_triangles(ledge_offset);
		int count = 0;
		for (int t = 0; t < n_triangles; t++)
		{
			for (int e = 0; e < 3; e++)
			{
				uint bits = read_uint(edge_offset(ledge_offset, t, e));
				count = Math.Max(count, (int)(bits & 0xffff) + 1);
			}
		}
		return count;
	}

	private int read_n_triangles(int ledge_offset) => BinaryPrimitives.ReadInt16LittleEndian(image.AsSpan(ledge_offset + 12));

	private static int edge_offset(int ledge_offset, int triangle, int edge) => ledge_offset + LEDGE_SIZE + triangle * TRIANGLE_SIZE + (edge + 1) * EDGE_SIZE;

	private IVP_Compact_Ledge read_ledge(int offset, IVP_Compact_Poly_Point[] points, int first_point_offset)
	{
		if (ledges.TryGetValue(offset, out IVP_Compact_Ledge known))
		{
			return known;
		}

		int n_triangles = read_n_triangles(offset);
		int first_point = n_triangles == 0 ? 0 : (offset + read_int(offset) - first_point_offset) / POINT_SIZE;
		IVP_Compact_Ledge ledge = new IVP_Compact_Ledge(n_triangles, points, first_point);
		ledges.Add(offset, ledge);

		int client_data = read_int(offset + 4);
		ledge.has_chilren_flag = (read_uint(offset + 8) & 0x3) != 0;
		if (ledge.has_chilren_flag)
		{
			ledge.set_ledgetree_node(nodes[offset + client_data], client_data);
		}
		else
		{
			ledge.set_client_data(client_data);
		}

		for (int t = 0; t < n_triangles; t++)
		{
			IVP_Compact_Triangle tri = ledge.get_triangle(t);
			uint bits = read_uint(offset + LEDGE_SIZE + t * TRIANGLE_SIZE);
			if ((bits & 0xfff) != t)
			{
				throw new InvalidDataException("compact surface: a triangle's index is not its position");
			}
			tri.set_pierce_index((int)((bits >> 12) & 0xfff));
			tri.set_material_index((int)((bits >> 24) & 0x7f));
			tri.set_is_virtual((bits >> 31) != 0);
			for (int e = 0; e < 3; e++)
			{
				IVP_Compact_Edge edge = tri.get_edge(e);
				uint edge_bits = read_uint(edge_offset(offset, t, e));
				edge.set_start_point_index((int)(edge_bits & 0xffff));
				edge.set_is_virtual((edge_bits >> 31) != 0);

				int slot = t * 4 + 1 + e + (((int)(edge_bits << 1)) >> 17);
				int opposite_triangle = slot >> 2;
				int opposite_edge = (slot & 3) - 1;
				if (slot >= 0 && opposite_edge >= 0 && opposite_triangle < n_triangles)
				{
					edge.set_opposite(ledge.get_triangle(opposite_triangle).get_edge(opposite_edge));
				}
			}
		}
		return ledge;
	}
}
