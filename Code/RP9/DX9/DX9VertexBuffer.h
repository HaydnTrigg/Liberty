#pragma once
#ifndef __DX9VERTEXBUFFER_H__
#define __DX9VERTEXBUFFER_H__

#include "RPVertexBuffer.h"
#include "D3D8Compat.h"

/*
 * DX9VertexBuffer.h
 *
 * What an IRP_VERTEXBUFFERHANDLE points to: a Direct3D vertex buffer of one
 * flexible vertex format. A dynamic buffer is filled like a ring: each lock
 * appends behind the previous one and the buffer is discarded when the next
 * lock does not fit any more.
 */

struct DX9VertexBuffer
{
	DWORD usage;
	U32 vertex_format = 0;
	U32 element_count = 0;		// vertices
	U32 ring_index = 0;			// the vertex behind the last lock of a dynamic buffer
	U8* lockptr = nullptr;
	IDirect3DVertexBuffer9* buffer = nullptr;

	DX9VertexBuffer(DWORD usage = 0);
	DX9VertexBuffer(const DX9VertexBuffer&) = delete;
	DX9VertexBuffer& operator=(const DX9VertexBuffer&) = delete;
	~DX9VertexBuffer();

	bool is_dynamic(void) const
	{
		return (usage & D3DUSAGE_DYNAMIC) != 0;
	}

	// Creates the buffer for num_verts vertices of the format (keeps the
	// buffer it has when that is the same).
	HRESULT create_vb(IDirect3DDevice9* direct3d_device, U32 format, U32 num_verts);

	// Releases the Direct3D buffer; the object stays and can be created again.
	void dispose();

	// Locks num_verts vertices from dst_index (a dynamic buffer picks the
	// place itself); *out_start_index receives the first locked vertex.
	// use_syslock: lock without D3DLOCK_NOSYSLOCK (the USE_SYSLOCK profile key).
	HRESULT lock_vb(U32 dst_index, U32 num_verts, void*& out_data, U32* out_start_index, bool use_syslock);
	HRESULT unlock_vb();
};

#endif // __DX9VERTEXBUFFER_H__
