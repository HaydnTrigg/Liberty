#pragma once

#ifndef LANCER_CMN_VERTEXFORMAT_H
#define LANCER_CMN_VERTEXFORMAT_H

#include <windows.h>

#include <Core/typedefs.h>
#include <RP9/D3D8Compat.h>

/*
 * cmn/VertexFormat.h
 *
 * The size of a vertex of a Direct3D flexible vertex format, by part: the
 * position, the normal, the colours and the texture coordinates (each set of
 * them as wide as its D3DFVF_TEXTUREFORMATn says). RP9's FVF.h macros count
 * two floats for every set; these read the texture formats.
 */

inline U32 fvf_sizeof_position(U32 fvf)
{
	if ((fvf & D3DFVF_XYZB4) == D3DFVF_XYZB4)
		return 28;
	if ((fvf & D3DFVF_XYZRHW) == D3DFVF_XYZRHW)
		return 16;
	if ((fvf & D3DFVF_XYZ) == D3DFVF_XYZ)
		return 12;
	return 0;
}

inline U32 fvf_sizeof_normal(U32 fvf)
{
	return (fvf & D3DFVF_NORMAL) ? 12 : 0;
}

inline U32 fvf_sizeof_color(U32 fvf)
{
	U32 result = 0;
	if (fvf & D3DFVF_DIFFUSE)
		result += 4;
	if (fvf & D3DFVF_SPECULAR)
		result += 4;
	return result;
}

inline U32 fvf_sizeof_texcoords(U32 fvf)
{
	U32 result = 0;
	int count = (fvf & D3DFVF_TEXCOUNT_MASK) >> D3DFVF_TEXCOUNT_SHIFT;

	for (int i = 0; i < count; i++)
	{
		switch ((fvf >> (16 + i * 2)) & 3)
		{
		case D3DFVF_TEXTUREFORMAT1:
			result += 4;
			break;
		case D3DFVF_TEXTUREFORMAT2:
			result += 8;
			break;
		case D3DFVF_TEXTUREFORMAT3:
			result += 12;
			break;
		case D3DFVF_TEXTUREFORMAT4:
			result += 16;
			break;
		}
	}

	return result;
}

inline U32 fvf_sizeof(U32 fvf)
{
	return fvf_sizeof_position(fvf) + fvf_sizeof_normal(fvf) + fvf_sizeof_color(fvf) + fvf_sizeof_texcoords(fvf);
}

#endif // LANCER_CMN_VERTEXFORMAT_H
