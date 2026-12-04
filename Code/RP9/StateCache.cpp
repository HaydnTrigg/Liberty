#include "StateCache.h"
#include "RenderDebugger.h"
#include "FVF.h"
#include "DX9/DX9IndexBuffer.h"
#include "DX9/DX9Texture.h"
#include "DX9/DX9VertexBuffer.h"

#include <Core.h>
#include <TempStr.h>

/*
 * StateCache.cpp
 *
 * The device state copies of StateCache.h.
 */

void CACHED_MATRIX::set_identity(void)
{
	value = {};
	value._11 = value._22 = value._33 = value._44 = 1.0f;
	valid = false;
}

HRESULT CACHED_MATRIX::update(IDirect3DDevice9* device, D3DTRANSFORMSTATETYPE which)
{
	HRESULT hr = S_OK;
	if (!valid)
	{
		hr = device->SetTransform(which, &value);
		valid = SUCCEEDED(hr);
		if (valid)
		{
			rp_rd_transform(which, &value);
		}
	}
	return hr;
}

void CACHED_VIEWPORT::read(IDirect3DDevice9* device)
{
	if (!valid)
	{
		if (SUCCEEDED(device->GetViewport(&value)))
		{
			valid = true;
		}
		else
		{
			value = {};
		}
	}
}

void CACHED_VIEWPORT::get_viewport(IDirect3DDevice9* device, int* out_x, int* out_y, int* out_w, int* out_h)
{
	read(device);
	*out_x = value.X;
	*out_y = value.Y;
	*out_w = value.Width;
	*out_h = value.Height;
}

HRESULT CACHED_VIEWPORT::set_viewport(IDirect3DDevice9* device, U32 x, U32 y, U32 w, U32 h)
{
	read(device);
	value.X = x;
	value.Y = y;
	value.Width = w;
	value.Height = h;

	HRESULT hr = device->SetViewport(&value);
	valid = SUCCEEDED(hr);
	if (valid)
	{
		rp_rd_viewport(&value);
	}
	return hr;
}

void CACHED_VIEWPORT::get_depth_range(IDirect3DDevice9* device, float* out_min, float* out_max)
{
	read(device);
	*out_min = value.MinZ;
	*out_max = value.MaxZ;
}

HRESULT CACHED_VIEWPORT::set_depth_range(IDirect3DDevice9* device, float min, float max)
{
	read(device);
	value.MinZ = min;
	value.MaxZ = max;

	HRESULT hr = device->SetViewport(&value);
	valid = SUCCEEDED(hr);
	if (valid)
	{
		rp_rd_viewport(&value);
	}
	return hr;
}

HRESULT CACHED_TEXTURE::set(IDirect3DDevice9* device, U32 stage, IRP_TEXTUREHANDLE new_value)
{
	if (new_value == IRP_INVALID_TEXURE_HANDLE)
	{
		new_value = nullptr;
	}

	IDirect3DBaseTexture9* texture = nullptr;
	if (new_value != nullptr)
	{
		texture = reinterpret_cast<DX9Texture*>(new_value)->texture;
	}

	HRESULT hr = device->SetTexture(stage, texture);
	if (SUCCEEDED(hr))
	{
		value = new_value;
		rp_rd_texture(stage, texture);
	}
	else
	{
		GENERAL_WARNING(TEMPSTR("SetTexture( %u ): %s", stage, HRESULT_TO_STRING(hr)));
	}
	return hr;
}

void CACHED_GEOMETRY::flush(IDirect3DDevice9* device)
{
	HRESULT hr;
	if (index_dirty)
	{
		index_dirty = false;
		IDirect3DIndexBuffer9* buffer = current_index_buffer ? current_index_buffer->buffer : nullptr;
		if (FAILED(hr = device->SetIndices(buffer)))
		{
			GENERAL_WARNING(TEMPSTR("flush_indices: %s", HRESULT_TO_STRING(hr)));
			return;
		}
		base_vertex_index = INT(current_base_index);
	}

	if (vertex_dirty)
	{
		vertex_dirty = false;

		IDirect3DVertexBuffer9* buffer = nullptr;
		U32 vertex_format = current_vertex_format;
		if (current_vertex_buffer != nullptr)
		{
			DX9VertexBuffer* vertex_buffer = reinterpret_cast<DX9VertexBuffer*>(current_vertex_buffer);
			buffer = vertex_buffer->buffer;
			if (vertex_format == 0)
			{
				vertex_format = vertex_buffer->vertex_format;
			}
		}

		if (vertex_format != 0 && FAILED(hr = device->SetFVF(vertex_format)))
		{
			GENERAL_WARNING(TEMPSTR("flush_fvf: %s", HRESULT_TO_STRING(hr)));
			return;
		}

		if (FAILED(hr = device->SetStreamSource(0, buffer, 0, fvf_vertex_size(vertex_format))))
		{
			GENERAL_WARNING(TEMPSTR("flush_stream_source: %s", HRESULT_TO_STRING(hr)));
		}
	}
}
