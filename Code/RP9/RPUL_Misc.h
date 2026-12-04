#pragma once
#ifndef __RPUL_MISC_H__
#define __RPUL_MISC_H__

#include "RenderPipeline.h"
#include "Pixel.h"

/*
 * RPUL_Misc.h
 *
 * Pixel conversion of the render pipeline (the "RPUL" utility library of the
 * Digital Anvil libraries): set_texture_level_data and blit_texture write
 * client pixels into texture levels with it.
 */

// Converts src_width x src_height pixels of src_format (an 8 bit palette
// index with src_palette, or a 16 / 24 / 32 bit layout) into dst_width x
// dst_height pixels of dst_format, stretching or shrinking with the nearest
// source pixel. Without an alpha channel in the source the alpha comes from
// src_alpha (one byte per source pixel) if it is given, else it is 255.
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
	const void* src_alpha);

#endif // __RPUL_MISC_H__
