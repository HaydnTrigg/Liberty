#include "TextureFile.h"

#include <Core.h>
#include <TempStr.h>
#include "DDS.h"

#include <stdio.h>
#include <string.h>
#include <algorithm>
#include <vector>

/*
 * TextureFile.cpp
 *
 * The image files of IRPTexture (TextureFile.h). The shipped DLL reads and
 * writes them with the static D3DX library (D3DXGetImageInfoFromFileInMemory,
 * D3DXCreate[Cube]TextureFromFileInMemory, D3DXSaveSurfaceToFile), which is
 * not available here; the game's textures and cube maps are all DDS files,
 * its screen shots BMP files.
 */

using namespace DirectX;

// D3DX's value for a DDS file in DDSInfo::ImageFileFormat.
static constexpr DWORD D3DXIFF_DDS = 4;

static const DDS_HEADER* dds_header(const void* data, U32 size)
{
	if (data == nullptr || size < sizeof(U32) + sizeof(DDS_HEADER))
	{
		return nullptr;
	}
	if (*static_cast<const U32*>(data) != DDS_MAGIC)
	{
		return nullptr;
	}
	return reinterpret_cast<const DDS_HEADER*>(static_cast<const U8*>(data) + sizeof(U32));
}

// The D3DFORMAT of a DDS pixel format (D3DFMT_UNKNOWN: none the pipeline reads).
static D3DFORMAT dds_format(const DDS_PIXELFORMAT& pf)
{
	if (pf.flags & DDS_FOURCC)
	{
		switch (pf.fourCC)
		{
		case MAKEFOURCC('D', 'X', 'T', '1'): return D3DFMT_DXT1;
		case MAKEFOURCC('D', 'X', 'T', '2'): return D3DFMT_DXT2;
		case MAKEFOURCC('D', 'X', 'T', '3'): return D3DFMT_DXT3;
		case MAKEFOURCC('D', 'X', 'T', '4'): return D3DFMT_DXT4;
		case MAKEFOURCC('D', 'X', 'T', '5'): return D3DFMT_DXT5;
		default: return D3DFMT_UNKNOWN;
		}
	}

	if (pf.flags & DDS_RGB)
	{
		switch (pf.RGBBitCount)
		{
		case 32:
			if (pf.RBitMask == 0x00FF0000 && pf.GBitMask == 0x0000FF00 && pf.BBitMask == 0x000000FF)
			{
				return (pf.flags & DDS_ALPHAPIXELS) && pf.ABitMask == 0xFF000000 ? D3DFMT_A8R8G8B8 : D3DFMT_X8R8G8B8;
			}
			break;
		case 24:
			if (pf.RBitMask == 0x00FF0000 && pf.GBitMask == 0x0000FF00 && pf.BBitMask == 0x000000FF)
			{
				return D3DFMT_R8G8B8;
			}
			break;
		case 16:
			if (pf.RBitMask == 0xF800 && pf.GBitMask == 0x07E0 && pf.BBitMask == 0x001F)
			{
				return D3DFMT_R5G6B5;
			}
			if (pf.RBitMask == 0x7C00 && pf.GBitMask == 0x03E0 && pf.BBitMask == 0x001F)
			{
				return (pf.flags & DDS_ALPHAPIXELS) && pf.ABitMask == 0x8000 ? D3DFMT_A1R5G5B5 : D3DFMT_X1R5G5B5;
			}
			if (pf.RBitMask == 0x0F00 && pf.GBitMask == 0x00F0 && pf.BBitMask == 0x000F)
			{
				return (pf.flags & DDS_ALPHAPIXELS) && pf.ABitMask == 0xF000 ? D3DFMT_A4R4G4B4 : D3DFMT_X4R4G4B4;
			}
			break;
		}
		return D3DFMT_UNKNOWN;
	}

	if ((pf.flags & DDS_ALPHA) && pf.RGBBitCount == 8)
	{
		return D3DFMT_A8;
	}

	if (pf.flags & DDS_LUMINANCE)
	{
		if (pf.RGBBitCount == 8)
			return D3DFMT_L8;
		if (pf.RGBBitCount == 16)
			return D3DFMT_A8L8;
	}

	return D3DFMT_UNKNOWN;
}

// The block size of a compressed format (0: uncompressed).
static U32 dds_block_size(D3DFORMAT format)
{
	switch (format)
	{
	case D3DFMT_DXT1:
		return 8;
	case D3DFMT_DXT2:
	case D3DFMT_DXT3:
	case D3DFMT_DXT4:
	case D3DFMT_DXT5:
		return 16;
	default:
		return 0;
	}
}

static U32 dds_bits_per_pixel(D3DFORMAT format)
{
	switch (format)
	{
	case D3DFMT_A8R8G8B8:
	case D3DFMT_X8R8G8B8:
		return 32;
	case D3DFMT_R8G8B8:
		return 24;
	case D3DFMT_R5G6B5:
	case D3DFMT_X1R5G5B5:
	case D3DFMT_A1R5G5B5:
	case D3DFMT_A4R4G4B4:
	case D3DFMT_X4R4G4B4:
	case D3DFMT_A8L8:
		return 16;
	default:
		return 8;
	}
}

// The layout of one mip level in the file: bytes per row (of blocks for a
// compressed format) and rows.
struct DDSLevel
{
	U32 row_bytes;
	U32 rows;

	DDSLevel(D3DFORMAT format, U32 width, U32 height)
	{
		if (U32 block_size = dds_block_size(format))
		{
			row_bytes = (std::max)(1u, (width + 3) / 4) * block_size;
			rows = (std::max)(1u, (height + 3) / 4);
		}
		else
		{
			row_bytes = width * dds_bits_per_pixel(format) / 8;
			rows = height;
		}
	}

	U32 size(void) const
	{
		return row_bytes * rows;
	}
};

U32 level_size(D3DFORMAT format, U32 width, U32 height)
{
	return DDSLevel(format, width, height).size();
}

GENRESULT dds_get_info(const void* data, U32 size, DDSInfo* out_info)
{
	if (size < sizeof(U32) + sizeof(DDS_HEADER))
	{
		return GR_FILE_ERROR;
	}

	const DDS_HEADER* header = dds_header(data, size);
	if (header == nullptr)
	{
		return GR_GENERIC;
	}

	const bool cube_map = (header->caps2 & DDS_CUBEMAP) != 0;
	*out_info =
	{
		.Width = header->width,
		.Height = header->height,
		.Depth = (std::max)(1u, header->depth),
		.MipMapCount = (header->flags & DDS_HEADER_FLAGS_MIPMAP) ? (std::max)(1u, header->mipMapCount) : 1,
		.Format = dds_format(header->ddspf),
		.ResourceType = DWORD(cube_map ? D3DRTYPE_CUBETEXTURE : D3DRTYPE_TEXTURE),
		.ImageFileFormat = D3DXIFF_DDS,
	};
	return GR_OK;
}

// Copies one mip level of the file into a locked surface; 24 bit pixels are
// widened to the X8R8G8B8 of the texture.
static void copy_level(const D3DLOCKED_RECT& locked, const U8* source, const DDSLevel& level, D3DFORMAT file_format)
{
	U8* destination = static_cast<U8*>(locked.pBits);
	for (U32 row = 0; row < level.rows; row++)
	{
		if (file_format == D3DFMT_R8G8B8)
		{
			const U32 pixels = level.row_bytes / 3;
			for (U32 x = 0; x < pixels; x++)
			{
				destination[x * 4 + 0] = source[x * 3 + 0];
				destination[x * 4 + 1] = source[x * 3 + 1];
				destination[x * 4 + 2] = source[x * 3 + 2];
				destination[x * 4 + 3] = 0xFF;
			}
		}
		else
		{
			memcpy(destination, source, level.row_bytes);
		}
		source += level.row_bytes;
		destination += locked.Pitch;
	}
}

// Makes a mip level of a 32 bit format from the one above it with a 2x2 box
// filter (per byte channel).
static void box_filter(const D3DLOCKED_RECT& source, U32 source_width, U32 source_height, const D3DLOCKED_RECT& destination, U32 width, U32 height)
{
	for (U32 y = 0; y < height; y++)
	{
		const U32 y0 = (std::min)(y * 2, source_height - 1);
		const U32 y1 = (std::min)(y * 2 + 1, source_height - 1);
		const U8* row0 = static_cast<const U8*>(source.pBits) + y0 * source.Pitch;
		const U8* row1 = static_cast<const U8*>(source.pBits) + y1 * source.Pitch;
		U8* out = static_cast<U8*>(destination.pBits) + y * destination.Pitch;

		for (U32 x = 0; x < width; x++)
		{
			const U32 x0 = (std::min)(x * 2, source_width - 1) * 4;
			const U32 x1 = (std::min)(x * 2 + 1, source_width - 1) * 4;
			for (U32 channel = 0; channel < 4; channel++)
			{
				out[x * 4 + channel] = static_cast<U8>((row0[x0 + channel] + row0[x1 + channel] + row1[x0 + channel] + row1[x1 + channel] + 2) / 4);
			}
		}
	}
}

// Locks level `level` of face `face` (a plain texture has face 0).
static HRESULT lock_level(IDirect3DBaseTexture9* texture, bool cube_map, U32 face, U32 level, D3DLOCKED_RECT* locked, DWORD flags)
{
	if (cube_map)
	{
		return static_cast<IDirect3DCubeTexture9*>(texture)->LockRect(static_cast<D3DCUBEMAP_FACES>(face), level, locked, nullptr, flags);
	}
	return static_cast<IDirect3DTexture9*>(texture)->LockRect(level, locked, nullptr, flags);
}

static void unlock_level(IDirect3DBaseTexture9* texture, bool cube_map, U32 face, U32 level)
{
	if (cube_map)
	{
		static_cast<IDirect3DCubeTexture9*>(texture)->UnlockRect(static_cast<D3DCUBEMAP_FACES>(face), level);
	}
	else
	{
		static_cast<IDirect3DTexture9*>(texture)->UnlockRect(level);
	}
}

HRESULT dds_create_texture(IDirect3DDevice9* device, const void* data, U32 size, bool cube_map, IDirect3DBaseTexture9** out_texture)
{
	*out_texture = nullptr;

	const DDS_HEADER* header = dds_header(data, size);
	if (header == nullptr)
	{
		return D3DERR_INVALIDCALL;
	}

	const D3DFORMAT file_format = dds_format(header->ddspf);
	if (file_format == D3DFMT_UNKNOWN)
	{
		return D3DERR_INVALIDCALL;
	}
	if (cube_map != ((header->caps2 & DDS_CUBEMAP) != 0))
	{
		return D3DERR_INVALIDCALL;
	}

	const D3DFORMAT format = file_format == D3DFMT_R8G8B8 ? D3DFMT_X8R8G8B8 : file_format;
	const U32 width = header->width;
	const U32 height = cube_map ? header->width : header->height;
	const U32 file_levels = (header->flags & DDS_HEADER_FLAGS_MIPMAP) ? (std::max)(1u, header->mipMapCount) : 1;
	const U32 faces = cube_map ? 6 : 1;

	// Check that the file holds every level of every face.
	U32 data_size = 0;
	for (U32 level = 0; level < file_levels; level++)
	{
		data_size += DDSLevel(file_format, (std::max)(1u, width >> level), (std::max)(1u, height >> level)).size();
	}
	if (size < sizeof(U32) + sizeof(DDS_HEADER) + data_size * faces)
	{
		return D3DERR_INVALIDCALL;
	}

	U32 levels = file_levels;
	const bool make_mips = file_levels == 1 && (format == D3DFMT_A8R8G8B8 || format == D3DFMT_X8R8G8B8) && cube_map;
	if (make_mips)
	{
		levels = 0;	// the whole chain
	}

	HRESULT hr;
	IDirect3DBaseTexture9* texture = nullptr;
	if (cube_map)
	{
		IDirect3DCubeTexture9* cube_texture = nullptr;
		hr = device->CreateCubeTexture(width, levels, 0, format, D3DPOOL_MANAGED, &cube_texture, nullptr);
		texture = cube_texture;
	}
	else
	{
		IDirect3DTexture9* plain_texture = nullptr;
		hr = device->CreateTexture(width, height, levels, 0, format, D3DPOOL_MANAGED, &plain_texture, nullptr);
		texture = plain_texture;
	}
	if (FAILED(hr))
	{
		return hr;
	}

	const U32 texture_levels = texture->GetLevelCount();
	const U8* source = static_cast<const U8*>(data) + sizeof(U32) + sizeof(DDS_HEADER);
	for (U32 face = 0; face < faces && SUCCEEDED(hr); face++)
	{
		for (U32 level = 0; level < file_levels; level++)
		{
			const DDSLevel layout(file_format, (std::max)(1u, width >> level), (std::max)(1u, height >> level));
			if (level < texture_levels && SUCCEEDED(hr))
			{
				D3DLOCKED_RECT locked;
				if (SUCCEEDED(hr = lock_level(texture, cube_map, face, level, &locked, 0)))
				{
					copy_level(locked, source, layout, file_format);
					unlock_level(texture, cube_map, face, level);
				}
			}
			source += layout.size();
		}

		for (U32 level = 1; make_mips && level < texture_levels && SUCCEEDED(hr); level++)
		{
			D3DLOCKED_RECT upper, lower;
			if (SUCCEEDED(hr = lock_level(texture, cube_map, face, level - 1, &upper, D3DLOCK_READONLY)))
			{
				if (SUCCEEDED(hr = lock_level(texture, cube_map, face, level, &lower, 0)))
				{
					box_filter(upper, (std::max)(1u, width >> (level - 1)), (std::max)(1u, height >> (level - 1)), lower, (std::max)(1u, width >> level), (std::max)(1u, height >> level));
					unlock_level(texture, cube_map, face, level);
				}
				unlock_level(texture, cube_map, face, level - 1);
			}
		}
	}

	if (FAILED(hr))
	{
		texture->Release();
		return hr;
	}

	*out_texture = texture;
	return S_OK;
}

#pragma pack(push, 1)
struct TGAHeader
{
	U8 id_length;
	U8 colour_map_type;
	U8 image_type;
	U16 colour_map_first;
	U16 colour_map_length;
	U8 colour_map_bits;
	U16 x_origin;
	U16 y_origin;
	U16 width;
	U16 height;
	U8 bits;
	U8 descriptor;
};
#pragma pack(pop)

HRESULT save_surface(const char* filename, IDirect3DSurface9* surface, const RECT* rect)
{
	const char* extension = strrchr(filename, '.');
	const bool bmp = extension != nullptr && _stricmp(extension, ".bmp") == 0;
	const bool tga = extension != nullptr && _stricmp(extension, ".tga") == 0;
	if (!bmp && !tga)
	{
		return D3DERR_INVALIDCALL;
	}

	D3DSURFACE_DESC desc;
	HRESULT hr = surface->GetDesc(&desc);
	if (FAILED(hr))
	{
		return hr;
	}
	if (desc.Format != D3DFMT_A8R8G8B8 && desc.Format != D3DFMT_X8R8G8B8)
	{
		return D3DERR_INVALIDCALL;
	}

	RECT area = { 0, 0, static_cast<LONG>(desc.Width), static_cast<LONG>(desc.Height) };
	if (rect != nullptr)
	{
		IntersectRect(&area, &area, rect);
	}
	const U32 width = area.right > area.left ? area.right - area.left : 0;
	const U32 height = area.bottom > area.top ? area.bottom - area.top : 0;
	if (width == 0 || height == 0)
	{
		return D3DERR_INVALIDCALL;
	}

	D3DLOCKED_RECT locked;
	if (FAILED(hr = surface->LockRect(&locked, &area, D3DLOCK_READONLY)))
	{
		return hr;
	}

	// Both formats are stored bottom up: BMP as 24 bit BGR rows padded to four
	// bytes, TGA as 32 bit BGRA.
	const U32 bytes_per_pixel = bmp ? 3 : 4;
	const U32 row_bytes = bmp ? (width * 3 + 3) & ~3u : width * 4;
	std::vector<U8> pixels(row_bytes * height);
	for (U32 y = 0; y < height; y++)
	{
		const U8* source = static_cast<const U8*>(locked.pBits) + (height - 1 - y) * locked.Pitch;
		U8* destination = pixels.data() + y * row_bytes;
		for (U32 x = 0; x < width; x++)
		{
			memcpy(destination + x * bytes_per_pixel, source + x * 4, bytes_per_pixel);
		}
	}
	surface->UnlockRect();

	FILE* file = fopen(filename, "wb");
	if (file == nullptr)
	{
		return E_FAIL;
	}

	bool written;
	if (bmp)
	{
		BITMAPFILEHEADER file_header = {};
		BITMAPINFOHEADER info_header = {};
		file_header.bfType = 0x4D42;
		file_header.bfOffBits = sizeof(file_header) + sizeof(info_header);
		file_header.bfSize = file_header.bfOffBits + static_cast<DWORD>(pixels.size());
		info_header.biSize = sizeof(info_header);
		info_header.biWidth = width;
		info_header.biHeight = height;
		info_header.biPlanes = 1;
		info_header.biBitCount = 24;
		info_header.biCompression = BI_RGB;
		info_header.biSizeImage = static_cast<DWORD>(pixels.size());
		written = fwrite(&file_header, sizeof(file_header), 1, file) == 1 && fwrite(&info_header, sizeof(info_header), 1, file) == 1;
	}
	else
	{
		TGAHeader header = {};
		header.image_type = 2;
		header.width = static_cast<U16>(width);
		header.height = static_cast<U16>(height);
		header.bits = 32;
		header.descriptor = 8;
		written = fwrite(&header, sizeof(header), 1, file) == 1;
	}
	written = written && fwrite(pixels.data(), 1, pixels.size(), file) == pixels.size();
	fclose(file);

	return written ? S_OK : E_FAIL;
}
