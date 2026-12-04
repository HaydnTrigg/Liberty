#pragma once
#ifndef FVF_H
#define FVF_H

#include "typedefs.h"
#include "D3D8Compat.h"

/*
 * FVF.h
 *
 * The sizes of the items of a Direct3D flexible vertex format (FVF): the
 * position (with blend weights), the normal, point size and colours, and the
 * map coordinate sets, each of which has its own size (D3DFVF_TEXCOORDSIZEn).
 * The render pipeline uses them for vertex strides and buffer lengths, the
 * vertex copiers (VertexBufferDesc.cpp) for the layout of a vertex.
 */

// The size of the position item, indexed by (D3DFVF_POSITION_MASK >> 1) |
// (D3DFVF_LASTBETA_UBYTE4 >> 9): XYZ, XYZRHW and XYZB1 - XYZB5, the last blend
// weight being a UBYTE4 or a float makes no difference to the size.
inline constexpr U32 FVF_POSITION_SIZE[16] =
{
	0 * 4,	// none
	3 * 4,	// D3DFVF_XYZ
	4 * 4,	// D3DFVF_XYZRHW
	4 * 4,	// D3DFVF_XYZB1
	5 * 4,	// D3DFVF_XYZB2
	6 * 4,	// D3DFVF_XYZB3
	7 * 4,	// D3DFVF_XYZB4
	8 * 4,	// D3DFVF_XYZB5
	0 * 4,	// D3DFVF_LASTBETA_UBYTE4 (invalid without blend weights)
	3 * 4,	// D3DFVF_LASTBETA_UBYTE4 | D3DFVF_XYZ (invalid)
	4 * 4,	// D3DFVF_LASTBETA_UBYTE4 | D3DFVF_XYZRHW (invalid)
	4 * 4,	// D3DFVF_LASTBETA_UBYTE4 | D3DFVF_XYZB1
	5 * 4,	// D3DFVF_LASTBETA_UBYTE4 | D3DFVF_XYZB2
	6 * 4,	// D3DFVF_LASTBETA_UBYTE4 | D3DFVF_XYZB3
	7 * 4,	// D3DFVF_LASTBETA_UBYTE4 | D3DFVF_XYZB4
	8 * 4,	// D3DFVF_LASTBETA_UBYTE4 | D3DFVF_XYZB5
};

inline U32 fvf_position_size(U32 fvf)
{
	return FVF_POSITION_SIZE[((fvf & D3DFVF_POSITION_MASK) >> 1) | ((fvf & D3DFVF_LASTBETA_UBYTE4) >> 9)];
}

// The bytes of the normal, point size, diffuse and specular items.
inline U32 fvf_other_size(U32 fvf)
{
	U32 size = 0;
	if (fvf & D3DFVF_NORMAL)
		size += 3 * sizeof(float);
	if (fvf & D3DFVF_PSIZE)
		size += sizeof(float);
	if (fvf & D3DFVF_DIFFUSE)
		size += sizeof(U32);
	if (fvf & D3DFVF_SPECULAR)
		size += sizeof(U32);
	return size;
}

inline U32 fvf_texcoord_count(U32 fvf)
{
	return (fvf & D3DFVF_TEXCOUNT_MASK) >> D3DFVF_TEXCOUNT_SHIFT;
}

// The size of map coordinate set `set` (D3DFVF_TEXCOORDSIZEn).
inline U32 fvf_texcoord_size(U32 fvf, U32 set)
{
	switch ((fvf >> (set * 2 + 16)) & 3)
	{
	case D3DFVF_TEXTUREFORMAT1:
		return 1 * sizeof(float);
	case D3DFVF_TEXTUREFORMAT2:
		return 2 * sizeof(float);
	case D3DFVF_TEXTUREFORMAT3:
		return 3 * sizeof(float);
	default:
		return 4 * sizeof(float);
	}
}

inline U32 fvf_texcoords_size(U32 fvf)
{
	U32 size = 0;
	const U32 sets = fvf_texcoord_count(fvf);
	for (U32 set = 0; set < sets; set++)
		size += fvf_texcoord_size(fvf, set);
	return size;
}

// The size of one vertex of the format (the stride of a vertex buffer).
inline U32 fvf_vertex_size(U32 fvf)
{
	return fvf_position_size(fvf) + fvf_other_size(fvf) + fvf_texcoords_size(fvf);
}

#endif // FVF_H
