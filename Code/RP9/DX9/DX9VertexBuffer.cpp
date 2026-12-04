#include "DX9VertexBuffer.h"
#include "FVF.h"

#include <Core.h>
#include <TempStr.h>

/*
 * DX9VertexBuffer.cpp
 *
 * The vertex buffer of an IRP_VERTEXBUFFERHANDLE (DX9VertexBuffer.h).
 */

DX9VertexBuffer::DX9VertexBuffer(DWORD _usage) :
	usage(_usage | D3DUSAGE_WRITEONLY)
{
}

DX9VertexBuffer::~DX9VertexBuffer()
{
	dispose();
}

HRESULT DX9VertexBuffer::create_vb(IDirect3DDevice9* direct3d_device, U32 format, U32 num_verts)
{
	if (buffer != nullptr && num_verts == element_count && format == vertex_format)
	{
		return S_OK;
	}

	dispose();

	vertex_format = format;
	element_count = num_verts;
	ring_index = 0;

	const U32 length = fvf_vertex_size(vertex_format) * num_verts;
	HRESULT hr = direct3d_device->CreateVertexBuffer(length, usage, format, D3DPOOL_DEFAULT, &buffer, nullptr);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("create_vb: %s (%u bytes)", HRESULT_TO_STRING(hr), length));
		buffer = nullptr;
	}
	return hr;
}

void DX9VertexBuffer::dispose()
{
	if (buffer != nullptr)
	{
		if (lockptr != nullptr)
		{
			lockptr = nullptr;
			buffer->Unlock();
		}

		const U32 refcount = buffer->Release();
		if (refcount > 0)
		{
			GENERAL_WARNING(TEMPSTR("vertex buffer released with %u references", refcount));
		}
		buffer = nullptr;
	}
}

HRESULT DX9VertexBuffer::lock_vb(U32 dst_index, U32 num_verts, void*& out_data, U32* out_start_index, bool use_syslock)
{
	if (buffer == nullptr || lockptr != nullptr)
	{
		return E_FAIL;
	}

	if (num_verts > element_count)
	{
		GENERAL_WARNING(TEMPSTR("vertex buffer at %u verts too small to hold requested locked verts %u", element_count, num_verts));
		return E_FAIL;
	}

	DWORD lock_flags = use_syslock ? 0 : D3DLOCK_NOSYSLOCK;
	if (is_dynamic())
	{
		if (ring_index + num_verts <= element_count)
		{
			lock_flags |= D3DLOCK_NOOVERWRITE;
			dst_index = ring_index;
		}
		else
		{
			lock_flags |= D3DLOCK_DISCARD;
			dst_index = 0;
		}
	}

	const U32 stride = fvf_vertex_size(vertex_format);
	void* data = nullptr;
	HRESULT hr = buffer->Lock(stride * dst_index, stride * num_verts, &data, lock_flags);
	if (SUCCEEDED(hr))
	{
		lockptr = static_cast<U8*>(data);
		if (out_start_index)
		{
			*out_start_index = dst_index;
		}
		out_data = lockptr;
		ring_index = dst_index + num_verts;
	}
	else
	{
		lockptr = nullptr;
	}
	return hr;
}

HRESULT DX9VertexBuffer::unlock_vb()
{
	if (buffer == nullptr)
	{
		return E_FAIL;
	}

	lockptr = nullptr;
	return buffer->Unlock();
}
