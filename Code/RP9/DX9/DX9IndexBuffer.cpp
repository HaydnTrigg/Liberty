#include "DX9IndexBuffer.h"

#include <Core.h>
#include <TempStr.h>

#include <string.h>

/*
 * DX9IndexBuffer.cpp
 *
 * The index buffer of an IRP_INDEXBUFFERHANDLE (DX9IndexBuffer.h).
 */

DX9IndexBuffer::DX9IndexBuffer(DWORD _usage) :
	usage(_usage | D3DUSAGE_WRITEONLY)
{
}

DX9IndexBuffer::~DX9IndexBuffer()
{
	dispose();
}

HRESULT DX9IndexBuffer::create_ib(IDirect3DDevice9* direct3d_device, U32 num_indices)
{
	if (buffer != nullptr && num_indices == element_count)
	{
		return S_OK;
	}

	dispose();

	element_count = num_indices;
	ring_index = 0;

	const U32 length = sizeof(U16) * num_indices;
	HRESULT hr = direct3d_device->CreateIndexBuffer(length, usage, D3DFMT_INDEX16, D3DPOOL_DEFAULT, &buffer, nullptr);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("create_ib: %s (%u bytes)", HRESULT_TO_STRING(hr), length));
		buffer = nullptr;
	}
	return hr;
}

void DX9IndexBuffer::dispose()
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
			GENERAL_WARNING(TEMPSTR("index buffer released with %u references", refcount));
		}
		buffer = nullptr;
	}
}

HRESULT DX9IndexBuffer::lock_ib(U32 dst_index, U32 num_indices, void*& out_data, U32* out_start_index, bool use_syslock)
{
	if (buffer == nullptr || lockptr != nullptr)
	{
		return E_FAIL;
	}

	if (num_indices > element_count)
	{
		GENERAL_WARNING(TEMPSTR("index buffer at %u indices too small to hold requested locked indices %u", element_count, num_indices));
		return E_FAIL;
	}

	DWORD lock_flags = use_syslock ? 0 : D3DLOCK_NOSYSLOCK;
	if (is_dynamic())
	{
		if (ring_index + num_indices <= element_count)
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

	void* data = nullptr;
	HRESULT hr = buffer->Lock(sizeof(U16) * dst_index, sizeof(U16) * num_indices, &data, lock_flags);
	if (SUCCEEDED(hr))
	{
		lockptr = static_cast<U8*>(data);
		if (out_start_index)
		{
			*out_start_index = dst_index;
		}
		out_data = lockptr;
		ring_index = dst_index + num_indices;
	}
	else
	{
		lockptr = nullptr;
	}
	return hr;
}

HRESULT DX9IndexBuffer::unlock_ib()
{
	if (buffer == nullptr)
	{
		return E_FAIL;
	}

	lockptr = nullptr;
	return buffer->Unlock();
}

HRESULT DX9IndexBuffer::copy_indices(U32 dst_index, const U16* indices, U32 num_indices, U32* out_start_index, bool use_syslock)
{
	void* data;
	HRESULT hr = lock_ib(dst_index, num_indices, data, out_start_index, use_syslock);
	if (SUCCEEDED(hr))
	{
		memcpy(data, indices, sizeof(U16) * num_indices);
		hr = unlock_ib();
	}
	return hr;
}
