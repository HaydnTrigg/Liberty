#include "VertexBufferDesc.h"

#include "D3D8Compat.h"
#include <FVF.h>
#include <Vector.h>

#include <string.h>

/*
 * VertexBufferDesc.cpp
 *
 * copy_vertex_data: writes the vertices a VertexBufferDesc describes (separate,
 * optionally indexed arrays of positions, normals, colours and map coordinates,
 * or one array of whole vertices) into a vertex buffer in the interleaved layout
 * of a flexible vertex format. The vertex buffer manager and copy_vertices of the
 * render pipeline use it (Conquest: CopyVertexBufferDesc.cpp of the vertex
 * buffer manager).
 *
 * The common format pairs have fixed-layout copiers; everything else goes
 * through the slow generic copiers. The fixed-layout copiers read the source
 * arrays as tightly packed Vectors / 2-float map coordinates and ignore the
 * strides, as the shipped DLL does.
 *
 * Differences from the shipped DLL: the generic copiers skip the specular
 * colour and the whole position (XYZRHW, blend weights) of the destination
 * vertex instead of writing the following items over them, copy at most the
 * destination's map coordinate size and read at most VBD_NUM_MC_CHANNELS map
 * coordinate sets of the source; the indexed conversion of P/N/C/U vertices to
 * P/N/C/U/U advances the colour index for every vertex (the shipped one does not
 * in its last 0-3 vertices).
 */

typedef void (*cvbd_copier)(void* dst_buffer, U32 dst_vertex_format, VertexBufferDesc* src_vb_desc, U32 start_vertex, U32 num_vertices);

struct cvbd_entry
{
	cvbd_copier	vertex_copier;
	U32			vertex_format;
};

// A 2-float map coordinate.
struct MCVector
{
	float u, v;
};

// The destination vertices of the fixed-layout copiers (named by their items:
// P = position, N = normal, C = diffuse colour, U = 2-float map coordinate set).
struct VtxPN		// D3DFVF_XYZ | D3DFVF_NORMAL
{
	Vector p;
	Vector n;
};

struct VtxPNU		// D3DFVF_XYZ | D3DFVF_NORMAL | D3DFVF_TEX1
{
	Vector p;
	Vector n;
	MCVector uv0;
};

struct VtxPNCU		// D3DFVF_XYZ | D3DFVF_NORMAL | D3DFVF_DIFFUSE | D3DFVF_TEX1
{
	Vector p;
	Vector n;
	U32 c0;
	MCVector uv0;
};

struct VtxPNUU		// D3DFVF_XYZ | D3DFVF_NORMAL | D3DFVF_TEX2
{
	Vector p;
	Vector n;
	MCVector uv0;
	MCVector uv1;
};

struct VtxPNCUU		// D3DFVF_XYZ | D3DFVF_NORMAL | D3DFVF_DIFFUSE | D3DFVF_TEX2
{
	Vector p;
	Vector n;
	U32 c0;
	MCVector uv0;
	MCVector uv1;
};

// The vertex formats of the fixed-layout conversions.
constexpr U32 FVF_PN = D3DFVF_XYZ | D3DFVF_NORMAL;
constexpr U32 FVF_PNU = D3DFVF_XYZ | D3DFVF_NORMAL | D3DFVF_TEX1;
constexpr U32 FVF_PNCU = D3DFVF_XYZ | D3DFVF_NORMAL | D3DFVF_DIFFUSE | D3DFVF_TEX1;
constexpr U32 FVF_PNUU = D3DFVF_XYZ | D3DFVF_NORMAL | D3DFVF_TEX2;
constexpr U32 FVF_PNCUU = D3DFVF_XYZ | D3DFVF_NORMAL | D3DFVF_DIFFUSE | D3DFVF_TEX2;

//--------------------------------------------------------------------------//
// Fixed-layout copiers
//--------------------------------------------------------------------------//

// Item `vertex` of a source array: through the index array when the source is indexed.
template <typename T, bool Indexed>
static const T& source_item(const VertexBufferItemDesc& item, U32 vertex)
{
	return static_cast<const T*>(item.data)[Indexed ? item.indices[vertex] : vertex];
}

// Copies position and normal, the diffuse colour when C0 and the first UVs 2-float
// map coordinate sets into the vertex layout Vtx. Destination items the source does
// not provide are left as they are.
template <typename Vtx, bool Indexed, bool C0, int UVs>
static void copy_fixed(void* dst_buffer, U32, VertexBufferDesc* src, U32 start_vertex, U32 num_vertices)
{
	Vtx* dst = static_cast<Vtx*>(dst_buffer) + start_vertex;
	for (U32 vertex = start_vertex; vertex < start_vertex + num_vertices; vertex++, dst++)
	{
		dst->p = source_item<Vector, Indexed>(src->Ps, vertex);
		dst->n = source_item<Vector, Indexed>(src->Ns, vertex);
		if constexpr (C0)
			dst->c0 = source_item<U32, Indexed>(src->C0s, vertex);
		if constexpr (UVs >= 1)
			dst->uv0 = source_item<MCVector, Indexed>(src->MCs[0], vertex);
		if constexpr (UVs >= 2)
			dst->uv1 = source_item<MCVector, Indexed>(src->MCs[1], vertex);
	}
}

// Same format, indexed source.
static constexpr cvbd_copier cvbd_i_n_p = copy_fixed<VtxPN, true, false, 0>;
static constexpr cvbd_copier cvbd_i_uv0_n_p = copy_fixed<VtxPNU, true, false, 1>;
static constexpr cvbd_copier cvbd_i_uv0_c0_n_p = copy_fixed<VtxPNCU, true, true, 1>;
static constexpr cvbd_copier cvbd_i_uv1_uv0_n_p = copy_fixed<VtxPNUU, true, false, 2>;

// Same format, packed source.
static constexpr cvbd_copier cvbd_uv0_n_p = copy_fixed<VtxPNU, false, false, 1>;

// Format conversions, indexed source.
static constexpr cvbd_copier cvbd_i_fmt012_to_fmt112 = copy_fixed<VtxPNU, true, false, 0>;
static constexpr cvbd_copier cvbd_i_fmt012_to_fmt212 = copy_fixed<VtxPNUU, true, false, 0>;
static constexpr cvbd_copier cvbd_i_fmt012_to_fmt252 = copy_fixed<VtxPNCUU, true, false, 0>;
static constexpr cvbd_copier cvbd_i_fmt112_to_fmt212 = copy_fixed<VtxPNUU, true, false, 1>;
static constexpr cvbd_copier cvbd_i_fmt112_to_fmt252 = copy_fixed<VtxPNCUU, true, false, 1>;
static constexpr cvbd_copier cvbd_i_fmt152_to_fmt252 = copy_fixed<VtxPNCUU, true, true, 1>;
static constexpr cvbd_copier cvbd_i_fmt212_to_fmt252 = copy_fixed<VtxPNCUU, true, false, 2>;

// Format conversions, packed source.
static constexpr cvbd_copier cvbd_fmt112_to_fmt212 = copy_fixed<VtxPNUU, false, false, 1>;
static constexpr cvbd_copier cvbd_fmt112_to_fmt252 = copy_fixed<VtxPNCUU, false, false, 1>;
static constexpr cvbd_copier cvbd_fmt212_to_fmt252 = copy_fixed<VtxPNCUU, false, false, 2>;

//--------------------------------------------------------------------------//
// Generic copiers
//--------------------------------------------------------------------------//

// Any source format to any destination format, item by item, honouring the
// source strides and item sizes. Destination items the source does not provide
// are left as they are.
static void generic_copy(void* dst_buffer, U32 dst_fmt, const VertexBufferDesc* src, U32 start_vertex, U32 num_vertices, bool indexed)
{
	const U32 src_fmt = src->vertex_format;
	const bool src_normal = (src_fmt & D3DFVF_NORMAL) != 0;
	const bool src_diffuse = (src_fmt & D3DFVF_DIFFUSE) != 0;
	U32 src_sets = fvf_texcoord_count(src_fmt);
	if (src_sets > VBD_NUM_MC_CHANNELS)
		src_sets = VBD_NUM_MC_CHANNELS;		// (the shipped copiers read past the two channels)

	const U32 dst_position_size = fvf_position_size(dst_fmt);
	const bool dst_normal = (dst_fmt & D3DFVF_NORMAL) != 0;
	const bool dst_diffuse = (dst_fmt & D3DFVF_DIFFUSE) != 0;
	const bool dst_specular = (dst_fmt & D3DFVF_SPECULAR) != 0;
	const U32 dst_sets = fvf_texcoord_count(dst_fmt);
	const U32 vertex_size = fvf_vertex_size(dst_fmt);

	auto item = [indexed](const VertexBufferItemDesc& desc, U32 vertex) -> const char*
	{
		U32 element = indexed ? desc.indices[vertex] : vertex;
		return static_cast<const char*>(desc.data) + element * desc.stride;
	};

	char* dst = static_cast<char*>(dst_buffer) + start_vertex * vertex_size;
	for (U32 vertex = start_vertex; vertex < start_vertex + num_vertices; vertex++, dst += vertex_size)
	{
		// Only the xyz of the position comes from the source (the shipped copiers
		// wrote the following items from offset 12 on whatever the position size).
		char* out = dst;
		memcpy(out, item(src->Ps, vertex), sizeof(Vector));
		out += dst_position_size;

		if (dst_normal)
		{
			if (src_normal)
				memcpy(out, item(src->Ns, vertex), sizeof(Vector));
			out += sizeof(Vector);
		}

		if (dst_diffuse)
		{
			if (src_diffuse)
				memcpy(out, item(src->C0s, vertex), sizeof(U32));
			out += sizeof(U32);
		}

		// The source has no specular colour (the shipped copiers did not skip it
		// and wrote the map coordinates over it).
		if (dst_specular)
			out += sizeof(U32);

		for (U32 set = 0; set < dst_sets; set++)
		{
			U32 slot_size = fvf_texcoord_size(dst_fmt, set);
			if (set < src_sets)
			{
				U32 size = src->MCs[set].size < slot_size ? src->MCs[set].size : slot_size;
				memcpy(out, item(src->MCs[set], vertex), size);
			}
			out += slot_size;
		}
	}
}

static void indexed_copy(void* dst_buffer, U32 dst_fmt, VertexBufferDesc* src_buffer, U32 start_vertex, U32 num_vertices)
{
	generic_copy(dst_buffer, dst_fmt, src_buffer, start_vertex, num_vertices, true);
}

static void unindexed_copy(void* dst_buffer, U32 dst_fmt, VertexBufferDesc* src_buffer, U32 start_vertex, U32 num_vertices)
{
	generic_copy(dst_buffer, dst_fmt, src_buffer, start_vertex, num_vertices, false);
}

// A destination format no copier handles (XYZRHW, a specular colour without a
// diffuse one): nothing is copied, as shipped.
static void cvbd_assert(void*, U32, VertexBufferDesc*, U32, U32)
{
}

//--------------------------------------------------------------------------//
// Copier selection
//--------------------------------------------------------------------------//

const U32 RHW = (1 << 0);
const U32 N = (1 << 1);
const U32 C0 = (1 << 2);
const U32 C1 = (1 << 3);
const U32 UV0 = (1 << 4);
const U32 UV1 = (1 << 5);

const U32 _RHW = 0;
const U32 _N = 0;
const U32 _C0 = 0;
const U32 _C1 = 0;
const U32 _UV0 = 0;
const U32 _UV1 = 0;

//
// This is the lookup table for the indexed SOA copiers of the same format.
//
// NOTE: An underscore before an item signifies that that
// item does NOT exist in the vertex format.  An item WITHOUT
// an underscore signifies that the item DOES exist.
//
// Note that some entries in the table are invalid and map
// to an assert.
//
static const cvbd_entry indexed_lookup[] =
{
	/*	0	*/	{	indexed_copy,		_UV1 | _UV0 | _C1 | _C0 | _N | _RHW },
	/*	1	*/	{	cvbd_assert,		_UV1 | _UV0 | _C1 | _C0 | _N | RHW },
	/*	2	*/	{	cvbd_i_n_p,			_UV1 | _UV0 | _C1 | _C0 | N | _RHW },
	/*	3	*/	{	cvbd_assert,		_UV1 | _UV0 | _C1 | _C0 | N | RHW },
	/*	4	*/	{	indexed_copy,		_UV1 | _UV0 | _C1 | C0 | _N | _RHW },
	/*	5	*/	{	cvbd_assert,		_UV1 | _UV0 | _C1 | C0 | _N | RHW },
	/*	6	*/	{	indexed_copy,		_UV1 | _UV0 | _C1 | C0 | N | _RHW },
	/*	7	*/	{	cvbd_assert,		_UV1 | _UV0 | _C1 | C0 | N | RHW },
	/*	8	*/	{	cvbd_assert,		_UV1 | _UV0 | C1 | _C0 | _N | _RHW },
	/*	9	*/	{	cvbd_assert,		_UV1 | _UV0 | C1 | _C0 | _N | RHW },
	/*	10	*/	{	cvbd_assert,		_UV1 | _UV0 | C1 | _C0 | N | _RHW },
	/*	11	*/	{	cvbd_assert,		_UV1 | _UV0 | C1 | _C0 | N | RHW },
	/*	12	*/	{	indexed_copy,		_UV1 | _UV0 | C1 | C0 | _N | _RHW },
	/*	13	*/	{	cvbd_assert,		_UV1 | _UV0 | C1 | C0 | _N | RHW },
	/*	14	*/	{	indexed_copy,		_UV1 | _UV0 | C1 | C0 | N | _RHW },
	/*	15	*/	{	cvbd_assert,		_UV1 | _UV0 | C1 | C0 | N | RHW },
	/*	16	*/	{	indexed_copy,		_UV1 | UV0 | _C1 | _C0 | _N | _RHW },
	/*	17	*/	{	cvbd_assert,		_UV1 | UV0 | _C1 | _C0 | _N | RHW },
	/*	18	*/	{	cvbd_i_uv0_n_p,		_UV1 | UV0 | _C1 | _C0 | N | _RHW },
	/*	19	*/	{	cvbd_assert,		_UV1 | UV0 | _C1 | _C0 | N | RHW },
	/*	20	*/	{	indexed_copy,		_UV1 | UV0 | _C1 | C0 | _N | _RHW },
	/*	21	*/	{	cvbd_assert,		_UV1 | UV0 | _C1 | C0 | _N | RHW },
	/*	22	*/	{	cvbd_i_uv0_c0_n_p,	_UV1 | UV0 | _C1 | C0 | N | _RHW },
	/*	23	*/	{	cvbd_assert,		_UV1 | UV0 | _C1 | C0 | N | RHW },
	/*	24	*/	{	cvbd_assert,		_UV1 | UV0 | C1 | _C0 | _N | _RHW },
	/*	25	*/	{	cvbd_assert,		_UV1 | UV0 | C1 | _C0 | _N | RHW },
	/*	26	*/	{	cvbd_assert,		_UV1 | UV0 | C1 | _C0 | N | _RHW },
	/*	27	*/	{	cvbd_assert,		_UV1 | UV0 | C1 | _C0 | N | RHW },
	/*	28	*/	{	indexed_copy,		_UV1 | UV0 | C1 | C0 | _N | _RHW },
	/*	29	*/	{	cvbd_assert,		_UV1 | UV0 | C1 | C0 | _N | RHW },
	/*	30	*/	{	indexed_copy,		_UV1 | UV0 | C1 | C0 | N | _RHW },
	/*	31	*/	{	cvbd_assert,		_UV1 | UV0 | C1 | C0 | N | RHW },
	/*	32	*/	{	cvbd_assert,		 UV1 | _UV0 | _C1 | _C0 | _N | _RHW },
	/*	33	*/	{	cvbd_assert,		 UV1 | _UV0 | _C1 | _C0 | _N | RHW },
	/*	34	*/	{	cvbd_assert,		 UV1 | _UV0 | _C1 | _C0 | N | _RHW },
	/*	35	*/	{	cvbd_assert,		 UV1 | _UV0 | _C1 | _C0 | N | RHW },
	/*	36	*/	{	cvbd_assert,		 UV1 | _UV0 | _C1 | C0 | _N | _RHW },
	/*	37	*/	{	cvbd_assert,		 UV1 | _UV0 | _C1 | C0 | _N | RHW },
	/*	38	*/	{	cvbd_assert,		 UV1 | _UV0 | _C1 | C0 | N | _RHW },
	/*	39	*/	{	cvbd_assert,		 UV1 | _UV0 | _C1 | C0 | N | RHW },
	/*	40	*/	{	cvbd_assert,		 UV1 | _UV0 | C1 | _C0 | _N | _RHW },
	/*	41	*/	{	cvbd_assert,		 UV1 | _UV0 | C1 | _C0 | _N | RHW },
	/*	42	*/	{	cvbd_assert,		 UV1 | _UV0 | C1 | _C0 | N | _RHW },
	/*	43	*/	{	cvbd_assert,		 UV1 | _UV0 | C1 | _C0 | N | RHW },
	/*	44	*/	{	cvbd_assert,		 UV1 | _UV0 | C1 | C0 | _N | _RHW },
	/*	45	*/	{	cvbd_assert,		 UV1 | _UV0 | C1 | C0 | _N | RHW },
	/*	46	*/	{	cvbd_assert,		 UV1 | _UV0 | C1 | C0 | N | _RHW },
	/*	47	*/	{	cvbd_assert,		 UV1 | _UV0 | C1 | C0 | N | RHW },
	/*	48	*/	{	indexed_copy,		 UV1 | UV0 | _C1 | _C0 | _N | _RHW },
	/*	49	*/	{	cvbd_assert,		 UV1 | UV0 | _C1 | _C0 | _N | RHW },
	/*	50	*/	{	cvbd_i_uv1_uv0_n_p,	 UV1 | UV0 | _C1 | _C0 | N | _RHW },
	/*	51	*/	{	cvbd_assert,		 UV1 | UV0 | _C1 | _C0 | N | RHW },
	/*	52	*/	{	indexed_copy,		 UV1 | UV0 | _C1 | C0 | _N | _RHW },
	/*	53	*/	{	cvbd_assert,		 UV1 | UV0 | _C1 | C0 | _N | RHW },
	/*	54	*/	{	indexed_copy,		 UV1 | UV0 | _C1 | C0 | N | _RHW },
	/*	55	*/	{	cvbd_assert,		 UV1 | UV0 | _C1 | C0 | N | RHW },
	/*	56	*/	{	cvbd_assert,		 UV1 | UV0 | C1 | _C0 | _N | _RHW },
	/*	57	*/	{	cvbd_assert,		 UV1 | UV0 | C1 | _C0 | _N | RHW },
	/*	58	*/	{	cvbd_assert,		 UV1 | UV0 | C1 | _C0 | N | _RHW },
	/*	59	*/	{	cvbd_assert,		 UV1 | UV0 | C1 | _C0 | N | RHW },
	/*	60	*/	{	indexed_copy,		 UV1 | UV0 | C1 | C0 | _N | _RHW },
	/*	61	*/	{	cvbd_assert,		 UV1 | UV0 | C1 | C0 | _N | RHW },
	/*	62	*/	{	indexed_copy,		 UV1 | UV0 | C1 | C0 | N | _RHW },
	/*	63	*/	{	cvbd_assert,		 UV1 | UV0 | C1 | C0 | N | RHW },
	/*	64	*/	{	indexed_copy,		 0 }
};

//
// This is the lookup table for the non-indexed SOA copiers of the same format.
//
// NOTE: An underscore before an item signifies that that
// item does NOT exist in the vertex format.  An item WITHOUT
// an underscore signifies that the item DOES exist.
//
// Note that some entries in the table are invalid and map
// to an assert.
//
static const cvbd_entry nonindexed_lookup[] =
{
	/*	0	*/	{	unindexed_copy,	_UV1 | _UV0 | _C1 | _C0 | _N | _RHW },
	/*	1	*/	{	cvbd_assert,	_UV1 | _UV0 | _C1 | _C0 | _N | RHW },
	/*	2	*/	{	unindexed_copy,	_UV1 | _UV0 | _C1 | _C0 | N | _RHW },
	/*	3	*/	{	cvbd_assert,	_UV1 | _UV0 | _C1 | _C0 | N | RHW },
	/*	4	*/	{	unindexed_copy,	_UV1 | _UV0 | _C1 | C0 | _N | _RHW },
	/*	5	*/	{	cvbd_assert,	_UV1 | _UV0 | _C1 | C0 | _N | RHW },
	/*	6	*/	{	unindexed_copy,	_UV1 | _UV0 | _C1 | C0 | N | _RHW },
	/*	7	*/	{	cvbd_assert,	_UV1 | _UV0 | _C1 | C0 | N | RHW },
	/*	8	*/	{	cvbd_assert,	_UV1 | _UV0 | C1 | _C0 | _N | _RHW },
	/*	9	*/	{	cvbd_assert,	_UV1 | _UV0 | C1 | _C0 | _N | RHW },
	/*	10	*/	{	cvbd_assert,	_UV1 | _UV0 | C1 | _C0 | N | _RHW },
	/*	11	*/	{	cvbd_assert,	_UV1 | _UV0 | C1 | _C0 | N | RHW },
	/*	12	*/	{	unindexed_copy,	_UV1 | _UV0 | C1 | C0 | _N | _RHW },
	/*	13	*/	{	cvbd_assert,	_UV1 | _UV0 | C1 | C0 | _N | RHW },
	/*	14	*/	{	unindexed_copy,	_UV1 | _UV0 | C1 | C0 | N | _RHW },
	/*	15	*/	{	cvbd_assert,	_UV1 | _UV0 | C1 | C0 | N | RHW },
	/*	16	*/	{	unindexed_copy,	_UV1 | UV0 | _C1 | _C0 | _N | _RHW },
	/*	17	*/	{	cvbd_assert,	_UV1 | UV0 | _C1 | _C0 | _N | RHW },
	/*	18	*/	{	cvbd_uv0_n_p,	_UV1 | UV0 | _C1 | _C0 | N | _RHW },
	/*	19	*/	{	cvbd_assert,	_UV1 | UV0 | _C1 | _C0 | N | RHW },
	/*	20	*/	{	unindexed_copy,	_UV1 | UV0 | _C1 | C0 | _N | _RHW },
	/*	21	*/	{	cvbd_assert,	_UV1 | UV0 | _C1 | C0 | _N | RHW },
	/*	22	*/	{	unindexed_copy,	_UV1 | UV0 | _C1 | C0 | N | _RHW },
	/*	23	*/	{	cvbd_assert,	_UV1 | UV0 | _C1 | C0 | N | RHW },
	/*	24	*/	{	cvbd_assert,	_UV1 | UV0 | C1 | _C0 | _N | _RHW },
	/*	25	*/	{	cvbd_assert,	_UV1 | UV0 | C1 | _C0 | _N | RHW },
	/*	26	*/	{	cvbd_assert,	_UV1 | UV0 | C1 | _C0 | N | _RHW },
	/*	27	*/	{	cvbd_assert,	_UV1 | UV0 | C1 | _C0 | N | RHW },
	/*	28	*/	{	unindexed_copy,	_UV1 | UV0 | C1 | C0 | _N | _RHW },
	/*	29	*/	{	cvbd_assert,	_UV1 | UV0 | C1 | C0 | _N | RHW },
	/*	30	*/	{	unindexed_copy,	_UV1 | UV0 | C1 | C0 | N | _RHW },
	/*	31	*/	{	cvbd_assert,	_UV1 | UV0 | C1 | C0 | N | RHW },
	/*	32	*/	{	cvbd_assert,	 UV1 | _UV0 | _C1 | _C0 | _N | _RHW },
	/*	33	*/	{	cvbd_assert,	 UV1 | _UV0 | _C1 | _C0 | _N | RHW },
	/*	34	*/	{	cvbd_assert,	 UV1 | _UV0 | _C1 | _C0 | N | _RHW },
	/*	35	*/	{	cvbd_assert,	 UV1 | _UV0 | _C1 | _C0 | N | RHW },
	/*	36	*/	{	cvbd_assert,	 UV1 | _UV0 | _C1 | C0 | _N | _RHW },
	/*	37	*/	{	cvbd_assert,	 UV1 | _UV0 | _C1 | C0 | _N | RHW },
	/*	38	*/	{	cvbd_assert,	 UV1 | _UV0 | _C1 | C0 | N | _RHW },
	/*	39	*/	{	cvbd_assert,	 UV1 | _UV0 | _C1 | C0 | N | RHW },
	/*	40	*/	{	cvbd_assert,	 UV1 | _UV0 | C1 | _C0 | _N | _RHW },
	/*	41	*/	{	cvbd_assert,	 UV1 | _UV0 | C1 | _C0 | _N | RHW },
	/*	42	*/	{	cvbd_assert,	 UV1 | _UV0 | C1 | _C0 | N | _RHW },
	/*	43	*/	{	cvbd_assert,	 UV1 | _UV0 | C1 | _C0 | N | RHW },
	/*	44	*/	{	cvbd_assert,	 UV1 | _UV0 | C1 | C0 | _N | _RHW },
	/*	45	*/	{	cvbd_assert,	 UV1 | _UV0 | C1 | C0 | _N | RHW },
	/*	46	*/	{	cvbd_assert,	 UV1 | _UV0 | C1 | C0 | N | _RHW },
	/*	47	*/	{	cvbd_assert,	 UV1 | _UV0 | C1 | C0 | N | RHW },
	/*	48	*/	{	unindexed_copy,	 UV1 | UV0 | _C1 | _C0 | _N | _RHW },
	/*	49	*/	{	cvbd_assert,	 UV1 | UV0 | _C1 | _C0 | _N | RHW },
	/*	50	*/	{	unindexed_copy,	 UV1 | UV0 | _C1 | _C0 | N | _RHW },
	/*	51	*/	{	cvbd_assert,	 UV1 | UV0 | _C1 | _C0 | N | RHW },
	/*	52	*/	{	unindexed_copy,	 UV1 | UV0 | _C1 | C0 | _N | _RHW },
	/*	53	*/	{	cvbd_assert,	 UV1 | UV0 | _C1 | C0 | _N | RHW },
	/*	54	*/	{	unindexed_copy,	 UV1 | UV0 | _C1 | C0 | N | _RHW },
	/*	55	*/	{	cvbd_assert,	 UV1 | UV0 | _C1 | C0 | N | RHW },
	/*	56	*/	{	cvbd_assert,	 UV1 | UV0 | C1 | _C0 | _N | _RHW },
	/*	57	*/	{	cvbd_assert,	 UV1 | UV0 | C1 | _C0 | _N | RHW },
	/*	58	*/	{	cvbd_assert,	 UV1 | UV0 | C1 | _C0 | N | _RHW },
	/*	59	*/	{	cvbd_assert,	 UV1 | UV0 | C1 | _C0 | N | RHW },
	/*	60	*/	{	unindexed_copy,	 UV1 | UV0 | C1 | C0 | _N | _RHW },
	/*	61	*/	{	cvbd_assert,	 UV1 | UV0 | C1 | C0 | _N | RHW },
	/*	62	*/	{	unindexed_copy,	 UV1 | UV0 | C1 | C0 | N | _RHW },
	/*	63	*/	{	cvbd_assert,	 UV1 | UV0 | C1 | C0 | N | RHW },
	/*	64	*/	{	unindexed_copy,	 0 }
};

//
// This creates a 6-bit index that serves as a lookup
// into the copier tables.  The resulting 6-bits are
// from the _XYZRHW, _NORMAL, _DIFFUSE, _SPECULAR, and
// the number of map coordinate sets (one set: UV0, two
// or three: UV0 | UV1). More than two sets without
// XYZRHW use the generic copier of entry 64.
//
static U32 cvbd_fvf_to_index(U32 vertex_format)
{
	if (fvf_texcoord_count(vertex_format) > 2 && (vertex_format & D3DFVF_XYZRHW) == 0)
	{
		return 64;
	}

	U32 index = ((vertex_format >> 8) & 0x03) << 4;	// uv0 and uv1 bits
	if (index == UV1)
	{
		index = UV1 | UV0;
	}
	index |= ((vertex_format >> 6) & 0x03) << 2;	// c0 and c1 bits
	index |= ((vertex_format >> 4) & 0x01) << 1;	// normal bit
	index |= ((vertex_format >> 2) & 0x01) << 0;	// rhw bit

	return index;
}

// The fixed-layout copiers for a source format different from the destination
// format; any other pair takes the generic copier.
struct cvbd_conversion
{
	U32			src_format;
	U32			dst_format;
	cvbd_copier	vertex_copier;
};

static const cvbd_conversion indexed_conversions[] =
{
	{ FVF_PN, FVF_PNCUU, cvbd_i_fmt012_to_fmt252 },
	{ FVF_PN, FVF_PNUU, cvbd_i_fmt012_to_fmt212 },
	{ FVF_PN, FVF_PNU, cvbd_i_fmt012_to_fmt112 },
	{ FVF_PNU, FVF_PNCUU, cvbd_i_fmt112_to_fmt252 },
	{ FVF_PNU, FVF_PNUU, cvbd_i_fmt112_to_fmt212 },
	{ FVF_PNCU, FVF_PNCUU, cvbd_i_fmt152_to_fmt252 },
	{ FVF_PNUU, FVF_PNCUU, cvbd_i_fmt212_to_fmt252 },
};

static const cvbd_conversion nonindexed_conversions[] =
{
	{ FVF_PNU, FVF_PNCUU, cvbd_fmt112_to_fmt252 },
	{ FVF_PNU, FVF_PNUU, cvbd_fmt112_to_fmt212 },
	{ FVF_PNUU, FVF_PNCUU, cvbd_fmt212_to_fmt252 },
};

template <size_t Count>
static cvbd_copier find_conversion(const cvbd_conversion (&conversions)[Count], U32 src_format, U32 dst_format, cvbd_copier generic)
{
	for (const cvbd_conversion& conversion : conversions)
	{
		if (conversion.src_format == src_format && conversion.dst_format == dst_format)
		{
			return conversion.vertex_copier;
		}
	}
	return generic;
}

//--------------------------------------------------------------------------//
// copy_vertex_data
//--------------------------------------------------------------------------//

void copy_vertex_data(void* dst_buffer, U32 dst_vertex_format, VertexBufferDesc* src_vb_desc, U32 start_vertex, U32 num_vertices)
{
	// create a copier index that will tell us which copy path to take
	// this is based on the vertex format similarity, whether the source is indexed,
	// and whether the source is AOS or SOA
	U32 copier_index = (src_vb_desc->vertex_format == dst_vertex_format) ? VBD_F_BIT_ZERO : 0;
	copier_index |= (src_vb_desc->flags & (VBD_F_AOS | VBD_F_INDEXED));

	switch (copier_index)
	{
	case 0:	// non-indexed, soa, diff format
	{
		cvbd_copier copier = find_conversion(nonindexed_conversions, src_vb_desc->vertex_format, dst_vertex_format, unindexed_copy);
		copier(dst_buffer, dst_vertex_format, src_vb_desc, start_vertex, num_vertices);
		break;
	}

	case 1:	// non-indexed, soa, same format
	{
		const cvbd_entry& entry = nonindexed_lookup[cvbd_fvf_to_index(dst_vertex_format)];
		entry.vertex_copier(dst_buffer, dst_vertex_format, src_vb_desc, start_vertex, num_vertices);
		break;
	}

	case 2:	// non-indexed, aos, diff format
		unindexed_copy(dst_buffer, dst_vertex_format, src_vb_desc, start_vertex, num_vertices);
		break;

	case 3:	// non-indexed, aos, same format
	{
		U32 vertex_size = fvf_vertex_size(dst_vertex_format);
		memcpy(
			static_cast<char*>(dst_buffer) + start_vertex * vertex_size,
			static_cast<const char*>(src_vb_desc->Ps.data) + start_vertex * src_vb_desc->Ps.stride,
			num_vertices * vertex_size);
		break;
	}

	case 4:	//     indexed, soa, diff format
	{
		cvbd_copier copier = find_conversion(indexed_conversions, src_vb_desc->vertex_format, dst_vertex_format, indexed_copy);
		copier(dst_buffer, dst_vertex_format, src_vb_desc, start_vertex, num_vertices);
		break;
	}

	case 5:	//     indexed, soa, same format
	{
		const cvbd_entry& entry = indexed_lookup[cvbd_fvf_to_index(dst_vertex_format)];
		entry.vertex_copier(dst_buffer, dst_vertex_format, src_vb_desc, start_vertex, num_vertices);
		break;
	}

	case 7:	//     indexed, aos, same format
		indexed_copy(dst_buffer, dst_vertex_format, src_vb_desc, start_vertex, num_vertices);
		break;

	default:
		// indexed, aos, diff format: not supported, nothing is copied (as shipped)
		break;
	}
}
