#pragma once
#ifndef __DX9INDEXBUFFER_H__
#define __DX9INDEXBUFFER_H__

#include "RPIndexBuffer.h"
#include "D3D8Compat.h"

/*
 * DX9IndexBuffer.h
 *
 * What an IRP_INDEXBUFFERHANDLE points to: a Direct3D buffer of 16-bit
 * indices. A dynamic buffer is filled like a ring, as DX9VertexBuffer.
 */

struct DX9IndexBuffer
{
	DWORD usage;
	IDirect3DIndexBuffer9* buffer = nullptr;
	U8* lockptr = nullptr;
	U32 ring_index = 0;			// the index behind the last lock of a dynamic buffer
	U32 element_count = 0;		// indices

	DX9IndexBuffer(DWORD usage = 0);
	DX9IndexBuffer(const DX9IndexBuffer&) = delete;
	DX9IndexBuffer& operator=(const DX9IndexBuffer&) = delete;
	~DX9IndexBuffer();

	bool is_dynamic(void) const
	{
		return (usage & D3DUSAGE_DYNAMIC) != 0;
	}

	// Creates the buffer for num_indices indices (keeps the buffer it has
	// when that is the same size).
	HRESULT create_ib(IDirect3DDevice9* direct3d_device, U32 num_indices);

	// Releases the Direct3D buffer; the object stays and can be created again.
	void dispose();

	// Locks num_indices indices from dst_index (a dynamic buffer picks the
	// place itself); *out_start_index receives the first locked index.
	// use_syslock: lock without D3DLOCK_NOSYSLOCK (the USE_SYSLOCK profile key).
	HRESULT lock_ib(U32 dst_index, U32 num_indices, void*& out_data, U32* out_start_index, bool use_syslock);
	HRESULT unlock_ib();

	// Locks, copies the indices in and unlocks.
	HRESULT copy_indices(U32 dst_index, const U16* indices, U32 num_indices, U32* out_start_index, bool use_syslock);
};

#endif // __DX9INDEXBUFFER_H__
