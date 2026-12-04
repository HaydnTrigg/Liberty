#pragma once

#ifndef LANCER_PIXELFORMAT_H
#define LANCER_PIXELFORMAT_H

#include <RP9/RenderPipeline.h>

/*
 * PixelFormat.h
 *
 * The pixel format of a texture as the game describes it: a PFenum (an index
 * into RP9's list of formats, <RP9/Pixel.h>) and a table of descriptors of
 * the first fifteen formats (bits per pixel, the width, mask and shifts of
 * each channel, whether there is alpha). PixelFormat.cpp defines the table.
 *
 * The conversions between a PFenum and a D3DFORMAT are RP9's own exports
 * (d3d_to_pf, pf_to_d3d); the game only ever asked for the format of
 * D3DFMT_UNKNOWN, which is PF_UNKNOWN.
 */

// A format's descriptor.
struct PixelFormatDesc
{
	U32 pf;								// the format this entry describes (its own index)
	U32 bits;							// bits per pixel; 0 if the format is compressed
	U32 rwidth, rmask, rl, rr;			// red: number of bits, bit mask, left shift, right shift
	U32 gwidth, gmask, gl, gr;			// green
	U32 bwidth, bmask, bl, br;			// blue
	U32 awidth, amask, al, ar;			// alpha
	bool has_alpha;						// the format carries alpha (also set for the DXT formats)
};

// A format's descriptor; one out of the table's range gets PF_UNKNOWN's.
const PixelFormatDesc* pf_to_pixel_format(PFenum pf);

struct PixelFormatID
{
	PixelFormatID() : pf(PF_UNKNOWN)
	{
	}

	PixelFormatID(U32 bits, U32 rbits, U32 gbits, U32 bbits, U32 abits)
	{
		init(bits, rbits, gbits, bbits, abits);
	}

	// The uncompressed format of these widths (bits per pixel, red, green,
	// blue, alpha); PF_UNKNOWN and false if there is none.
	bool init(U32 bits, U32 rbits, U32 gbits, U32 bbits, U32 abits);

	U32 get_bits() const
	{
		return pf_to_pixel_format(pf)->bits;
	}

	// The format has alpha; true for the DXT formats too.
	bool has_alpha() const
	{
		return pf_to_pixel_format(pf)->has_alpha;
	}

	bool is_compressed() const
	{
		return pf >= PF_NEW_DXT1 && pf <= PF_NEW_DXT5;
	}

	PFenum pf;
};

#endif // LANCER_PIXELFORMAT_H
