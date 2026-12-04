#pragma once
#ifndef __STATECACHE_H__
#define __STATECACHE_H__

#include "RPVertexBuffer.h"
#include "RPIndexBuffer.h"
#include "RPTexture.h"

#include "D3D8Compat.h"

/*
 * StateCache.h
 *
 * The copies of device state the render pipeline keeps: the pipeline states,
 * the transforms (written to the device when the next primitive is drawn), the
 * viewport, the texture of each stage and the vertex / index buffer selection
 * (also written when the next primitive is drawn).
 */

struct DX9IndexBuffer;

// One pipeline state: its value and whether it may still be set (the profile
// can lock a state).
struct CACHED_PIPELINE_STATE
{
	U32 value = 0;
	bool writable = true;
	bool valid = false;

	void set(U32 new_value)
	{
		if (writable && (!valid || value != new_value))
		{
			valid = true;
			value = new_value;
		}
	}

	float get_float(void) const
	{
		return *reinterpret_cast<const float*>(&value);
	}
};

// A transform: set() stores it, update() writes it to the device unless the
// device has it already.
struct CACHED_MATRIX
{
	D3DMATRIX value = {};
	bool valid = false;

	void invalidate(void)
	{
		valid = false;
	}

	void set(const D3DMATRIX& new_value)
	{
		value = new_value;
		valid = false;
	}

	void set_identity(void);

	HRESULT update(IDirect3DDevice9* device, D3DTRANSFORMSTATETYPE which);
};

struct CACHED_VIEWPORT
{
	D3DVIEWPORT9 value = {};
	bool valid = false;

	void invalidate(void)
	{
		valid = false;
	}

	void get_viewport(IDirect3DDevice9* device, int* out_x, int* out_y, int* out_w, int* out_h);
	HRESULT set_viewport(IDirect3DDevice9* device, U32 x, U32 y, U32 w, U32 h);
	void get_depth_range(IDirect3DDevice9* device, float* out_min, float* out_max);
	HRESULT set_depth_range(IDirect3DDevice9* device, float min, float max);

private:
	void read(IDirect3DDevice9* device);
};

// The texture of one stage.
struct CACHED_TEXTURE
{
	IRP_TEXTUREHANDLE value = nullptr;

	void reset(void)
	{
		value = nullptr;
	}

	HRESULT set(IDirect3DDevice9* device, U32 stage, IRP_TEXTUREHANDLE new_value);
};

// The vertex buffer (or the vertex format of a draw from memory) and the index
// buffer the next primitive is drawn with; flush() selects them on the device.
// The base index of the index buffer is the base vertex of indexed draws: in
// Direct3D 9 an argument of DrawIndexedPrimitive, so flush() keeps the one
// last selected (Direct3D 8 set it with the indices and kept it until the
// next SetIndices).
struct CACHED_GEOMETRY
{
	U32 current_vertex_format = 0;
	IRP_VERTEXBUFFERHANDLE current_vertex_buffer = nullptr;
	DX9IndexBuffer* current_index_buffer = nullptr;
	U32 current_base_index = UINT_MAX;
	bool vertex_dirty = false;
	bool index_dirty = false;
	INT base_vertex_index = 0;		// the base vertex of the indices on the device

	// A vertex buffer, or none and the vertex format of a draw from memory.
	// A zero vertex_format takes the format of the buffer.
	void set_vertex_buffer(IRP_VERTEXBUFFERHANDLE handle, U32 vertex_format)
	{
		if (handle != current_vertex_buffer || vertex_format != current_vertex_format)
		{
			vertex_dirty = true;
			current_vertex_buffer = handle;
			current_vertex_format = vertex_format;
		}
	}

	void set_index_buffer(DX9IndexBuffer* index_buffer, U32 base_index)
	{
		if (index_buffer != current_index_buffer || base_index != current_base_index)
		{
			index_dirty = true;
			current_index_buffer = index_buffer;
			current_base_index = base_index;
		}
	}

	// Forgets the selection: the next draw selects its buffers again. The
	// device keeps its base vertex until indices are selected again.
	void reset(void)
	{
		const INT device_base_vertex_index = base_vertex_index;
		*this = CACHED_GEOMETRY();
		base_vertex_index = device_base_vertex_index;
	}

	void flush(IDirect3DDevice9* device);
};

#endif // __STATECACHE_H__
