#pragma once

#ifndef TRIMESH_VERTEXBUFFERDESCUTIL_H
#define TRIMESH_VERTEXBUFFERDESCUTIL_H

#include <string.h>

#include <RP9/VertexBufferDesc.h>

#include "IMesh.h"		// IM_ELEMENT

/*
 * VertexBufferDescUtil.h
 *
 * VertexBufferDescs that own what they point to: how the TriMesh component
 * allocates, copies and frees the data and the index lists of the vertex
 * buffer descriptions it keeps (dalibs Src/RendComp/TriMesh/
 * VertexBufferDescUtil.h).
 *
 * Whatever an item holds, its data is owned as an array of bytes and its
 * index list as an array of U32.
 */

//--------------------------------------------------------------------------//
// Item data
//--------------------------------------------------------------------------//

static inline void* AllocVertexBufferItemData(U32 num_bytes)
{
	return new U8[num_bytes];
}

static inline void FreeVertexBufferItemData(void* data)
{
	delete[] static_cast<U8*>(data);
}

//--------------------------------------------------------------------------//
// Copies
//--------------------------------------------------------------------------//

// Makes dest a copy of src with data and an index list of its own. idx_cnt is
// the length of the index list. Whatever dest pointed to is not freed.
static inline void CopyVertexBufferItemDesc(const VertexBufferItemDesc& src, VertexBufferItemDesc& dest, const U32 idx_cnt)
{
	dest.size = src.size;
	dest.stride = src.stride;
	dest.count = src.count;

	if (src.data)
	{
		dest.data = AllocVertexBufferItemData(src.count * src.stride);
		memcpy(dest.data, src.data, src.count * src.stride);
	}
	else
	{
		dest.data = NULL;
	}

	if (src.indices)
	{
		dest.indices = new U32[idx_cnt];
		memcpy(dest.indices, src.indices, idx_cnt * sizeof(U32));
	}
	else
	{
		dest.indices = NULL;
	}
}

static inline void CopyVertexBufferDesc(const VertexBufferDesc& src, VertexBufferDesc& dest)
{
	dest.flags = src.flags;
	dest.vertex_format = src.vertex_format;
	dest.num_vertices = src.num_vertices;

	CopyVertexBufferItemDesc(src.Ps, dest.Ps, src.num_vertices);
	CopyVertexBufferItemDesc(src.Ns, dest.Ns, src.num_vertices);
	CopyVertexBufferItemDesc(src.C0s, dest.C0s, src.num_vertices);
	CopyVertexBufferItemDesc(src.MCs[0], dest.MCs[0], src.num_vertices);
	CopyVertexBufferItemDesc(src.MCs[1], dest.MCs[1], src.num_vertices);
}

//--------------------------------------------------------------------------//
// Cleanup
//--------------------------------------------------------------------------//

// Frees the data and the index list of an item and clears it.
static inline void FreeVertexBufferItemDesc(VertexBufferItemDesc& item)
{
	FreeVertexBufferItemData(item.data);
	delete[] item.indices;
	memset(&item, 0, sizeof(VertexBufferItemDesc));
}

static inline void FreeVertexBufferDesc(VertexBufferDesc& desc)
{
	FreeVertexBufferItemDesc(desc.Ps);
	FreeVertexBufferItemDesc(desc.Ns);
	FreeVertexBufferItemDesc(desc.C0s);
	FreeVertexBufferItemDesc(desc.MCs[0]);
	FreeVertexBufferItemDesc(desc.MCs[1]);

	memset(&desc, 0, sizeof(VertexBufferDesc));
}

//--------------------------------------------------------------------------//
// Queries
//--------------------------------------------------------------------------//

// Whether the description holds (an index list for) every vertex element of
// the mask. Only IM_E_POINTS, IM_E_NORMALS, IM_E_UV0S, IM_E_UV1S and
// IM_E_COLOR0S are looked at.
static inline bool HasElements(const VertexBufferDesc& desc, IM_ELEMENT element_mask)
{
	if ((element_mask & IM_E_POINTS) && (desc.Ps.indices == NULL))
		return false;

	if ((element_mask & IM_E_NORMALS) && (desc.Ns.indices == NULL))
		return false;

	if ((element_mask & IM_E_UV0S) && (desc.MCs[0].indices == NULL))
		return false;

	if ((element_mask & IM_E_UV1S) && (desc.MCs[1].indices == NULL))
		return false;

	if ((element_mask & IM_E_COLOR0S) && (desc.C0s.indices == NULL))
		return false;

	return true;
}

#endif // TRIMESH_VERTEXBUFFERDESCUTIL_H
