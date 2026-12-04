#pragma once
#ifndef __COPYVERTEXBUFFERDESC_H__
#define __COPYVERTEXBUFFERDESC_H__

#include "typedefs.h"

/*
 * VertexBufferDesc.h
 *
 * The description of a client's vertex data (one array per vertex item, each
 * optionally indexed) that IVertexBufferManager::copy_vertex_data and
 * IRPVertexBuffer::copy_vertices turn into the interleaved layout of a
 * flexible vertex format. The struct crosses the DLL boundary (RendComp,
 * Lancer and the shipped modules fill it in).
 */

#define VBD_NUM_MC_CHANNELS 2

typedef U32 VertexBufferFlag;

constexpr VertexBufferFlag VBD_F_BIT_ZERO = (1 << 0);	// This bit is reserved.
constexpr VertexBufferFlag VBD_F_AOS = (1 << 1);		// VBD describes an array-of-structures, if
														// this flag is not set, the data is assumed to be interleaved.
constexpr VertexBufferFlag VBD_F_INDEXED = (1 << 2);	// Use the VertexBufferItemDesc indices values.

struct VertexBufferItemDesc
{
	void* data;		// Pointer to database of values
	U32 size;		// Size in bytes of each individual item
	U32 stride;		// Stride in bytes from start of one item to the start of the next item
	U32* indices;	// Indices for the given item.
	U32 count;		// Number of elements in 'data'
};

struct VertexBufferDesc
{
	VertexBufferFlag flags;							// VBD_F_* flags
	VertexBufferItemDesc Ps;						// Vertex Points		(Vector)
	VertexBufferItemDesc Ns;						// Vertex Normals		(Vector)
	VertexBufferItemDesc C0s;						// Vertex Color 0		(PACKEDARGB)
	VertexBufferItemDesc MCs[VBD_NUM_MC_CHANNELS];	// Vertex Map Coord 0	(n-floats, where n is 1,2,3,4)

	// Flexible Vertex Format Flags
	// This determines which of the above vertex items are
	// actually accessed.  Enabling a vertex item (via some
	// FVF flag) when the item is not available (the above
	// pointers are NULL) will caused undefined behavior.
	U32 vertex_format;

	// Total number of vertices.  This is also the number
	// of entries in the 'indices' arrays for each item.
	// i.e. VertexCount == length(Ps.indices)
	//
	// When an 'indices' array is NULL, VertexCount specifies
	// the length of the 'data' arrays for the item.
	// i.e. VertexCount == length(Ps.data)
	U32 num_vertices;
};

// Writes vertices [start_vertex, start_vertex + num_vertices) of vb_desc into dst_buffer
// in the layout of dst_vertex_format (dst_buffer points at vertex 0 of that layout).
void copy_vertex_data(void* dst_buffer, U32 dst_vertex_format, VertexBufferDesc* vb_desc, U32 start_vertex, U32 num_vertices);

#endif // __COPYVERTEXBUFFERDESC_H__
