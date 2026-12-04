#include "RPUL_Misc.h"

#include <string.h>

/*
 * RPUL_Misc.cpp
 *
 * The pixel conversion of RPUL_Misc.h (Conquest's RPUL mem_bitblt). The
 * shipped DLL converts with D3DXLoadSurfaceFromMemory instead, which expands a
 * channel to 8 bits by repeating its bits and ignores the separate alpha map.
 */

// The 8 bit value of a channel `width` bits wide: its bits repeated down to
// the low bits (a 1 bit alpha of 1 is 255, a 5 bit channel of 16 is 132).
static U8 expand_channel(U32 value, int width)
{
	if (width <= 0)
	{
		return 0;
	}
	if (width >= 8)
	{
		return static_cast<U8>(value >> (width - 8));
	}

	U32 result = 0;
	for (int position = 8 - width; position > -width; position -= width)
	{
		result |= position >= 0 ? value << position : value >> -position;
	}
	return static_cast<U8>(result);
}

static U32 read_pixel(const U8* pixel, U32 bytes)
{
	U32 value = 0;
	memcpy(&value, pixel, bytes);
	return value;
}

HRESULT mem_bitblt(
	void* dst_bits,
	int dst_width,
	int dst_height,
	int dst_stride,
	const PixelFormat& dst_format,
	const void* src_bits,
	int src_width,
	int src_height,
	int src_stride,
	const PixelFormat& src_format,
	const RGB* src_palette,
	const void* src_alpha)
{
	if (dst_width <= 0 || dst_height <= 0 || src_width <= 0 || src_height <= 0)
	{
		return E_INVALIDARG;
	}

	const U32 dst_bytes = (dst_format.num_bits() + 7) / 8;
	const U32 src_bytes = (src_format.num_bits() + 7) / 8;
	const U8* source = static_cast<const U8*>(src_bits);
	U8* destination = static_cast<U8*>(dst_bits);

	// The same layout and size: copy the rows.
	if (dst_width == src_width && dst_height == src_height && dst_format.is_equal(src_format) && dst_bytes == src_bytes)
	{
		for (int y = 0; y < dst_height; y++)
		{
			memcpy(destination + y * dst_stride, source + y * src_stride, dst_width * dst_bytes);
		}
		return S_OK;
	}

	const bool indexed = src_format.is_indexed();
	if (indexed && src_palette == nullptr)
	{
		return E_INVALIDARG;
	}

	// An 8 bit format with only a red channel is grey: red, green and blue
	// come from it.
	const bool grey = !indexed && src_format.rwidth == 8 && src_format.gwidth == 0 && src_format.bwidth == 0;
	const bool pixel_alpha = !indexed && src_format.get_a_mask() != 0;
	const U8* alpha_map = static_cast<const U8*>(src_alpha);

	for (int y = 0; y < dst_height; y++)
	{
		const int sy = static_cast<int>(static_cast<long long>(y) * src_height / dst_height);
		const U8* source_row = source + sy * src_stride;
		U8* destination_pixel = destination + y * dst_stride;

		for (int x = 0; x < dst_width; x++, destination_pixel += dst_bytes)
		{
			const int sx = static_cast<int>(static_cast<long long>(x) * src_width / dst_width);
			U8 r, g, b;
			U8 a = alpha_map ? alpha_map[sy * src_width + sx] : 0xFF;

			if (indexed)
			{
				const RGB& entry = src_palette[source_row[sx]];
				r = entry.r;
				g = entry.g;
				b = entry.b;
			}
			else
			{
				const U32 pixel = read_pixel(source_row + sx * src_bytes, src_bytes);
				r = expand_channel((pixel & src_format.get_r_mask()) >> src_format.rl, src_format.rwidth);
				if (grey)
				{
					g = b = r;
				}
				else
				{
					g = expand_channel((pixel & src_format.get_g_mask()) >> src_format.gl, src_format.gwidth);
					b = expand_channel((pixel & src_format.get_b_mask()) >> src_format.bl, src_format.bwidth);
				}
				if (pixel_alpha)
				{
					a = expand_channel((pixel & src_format.get_a_mask()) >> src_format.al, src_format.awidth);
				}
			}

			if (dst_bytes == 1)
			{
				*destination_pixel = r;
			}
			else
			{
				const U32 value = dst_format.compute(r, g, b, a);
				memcpy(destination_pixel, &value, dst_bytes);
			}
		}
	}

	return S_OK;
}
