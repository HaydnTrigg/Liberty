#include "DX9Texture.h"

#include <Core.h>
#include <TempStr.h>

/*
 * DX9Texture.cpp
 *
 * The texture of an IRP_TEXTUREHANDLE (DX9Texture.h).
 */

void DX9Texture::dispose()
{
	if (texture != nullptr)
	{
		const U32 refcount = texture->Release();
		if (refcount > 0)
		{
			GENERAL_WARNING(TEMPSTR("direct3d_texture released with %u references", refcount));
		}
		texture = nullptr;
	}
}

HRESULT DX9Texture::get_desc(U32 level, D3DSURFACE_DESC* out_desc) const
{
	if (texture == nullptr)
	{
		return E_FAIL;
	}

	HRESULT hr;
	if (cube_map)
	{
		hr = static_cast<IDirect3DCubeTexture9*>(texture)->GetLevelDesc(level, out_desc);
	}
	else
	{
		hr = static_cast<IDirect3DTexture9*>(texture)->GetLevelDesc(level, out_desc);
	}

	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("get_desc: %s", HRESULT_TO_STRING(hr)));
	}
	return hr;
}

U32 DX9Texture::get_level_count(void) const
{
	return texture != nullptr ? texture->GetLevelCount() : 0;
}

HRESULT DX9Texture::get_subsurface(U32 subsurface, IDirect3DSurface9** out_surface) const
{
	*out_surface = nullptr;
	if (texture == nullptr)
	{
		return E_FAIL;
	}

	HRESULT hr;
	if (cube_map)
	{
		hr = static_cast<IDirect3DCubeTexture9*>(texture)->GetCubeMapSurface(static_cast<D3DCUBEMAP_FACES>(subsurface), 0, out_surface);
	}
	else
	{
		hr = static_cast<IDirect3DTexture9*>(texture)->GetSurfaceLevel(subsurface, out_surface);
	}

	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("get_subsurface( %u ): %s", subsurface, HRESULT_TO_STRING(hr)));
	}
	return hr;
}
