#include "PixelFormat.h"

/*
 * PixelFormat.cpp
 *
 * The game's descriptors of the first fifteen pixel formats of RP9's list
 * (the uncompressed ones and the DXT formats) and the search for the format
 * of given channel widths.
 */

namespace
{
	// Bits per pixel; red, green, blue, alpha (width, mask, left shift, right
	// shift); whether there is alpha.
	const PixelFormatDesc pixelFormats[] =
	{
		{ 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, false },
		{ 1, 8, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, false },
		{ 2, 24, 8, 0xFF0000, 16, 0, 8, 0xFF00, 8, 0, 8, 0xFF, 0, 0, 0, 0x0, 0, 0, false },
		{ 3, 16, 5, 0xF800, 11, 3, 6, 0x7E0, 5, 2, 5, 0x1F, 0, 3, 0, 0x0, 0, 0, false },
		{ 4, 16, 5, 0x7C00, 10, 3, 5, 0x3E0, 5, 3, 5, 0x1F, 0, 3, 0, 0x0, 0, 0, false },
		{ 5, 16, 4, 0xF00, 8, 4, 4, 0xF0, 4, 4, 4, 0xF, 0, 4, 4, 0xF000, 12, 4, true },
		{ 6, 16, 5, 0x7C00, 10, 3, 5, 0x3E0, 5, 3, 5, 0x1F, 0, 3, 1, 0x8000, 15, 7, true },
		{ 7, 32, 8, 0xFF0000, 16, 0, 8, 0xFF00, 8, 0, 8, 0xFF, 0, 0, 8, 0xFF000000, 24, 0, true },
		{ 8, 32, 8, 0xFF0000, 16, 0, 8, 0xFF00, 8, 0, 8, 0xFF, 0, 0, 0, 0x0, 0, 0, false },
		{ 9, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, false },
		{ 10, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 1, 0x0, 0, 0, true },
		{ 11, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, true },
		{ 12, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, true },
		{ 13, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, true },
		{ 14, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, 0, 0x0, 0, 0, true },
	};

	const unsigned int FORMAT_COUNT = sizeof(pixelFormats) / sizeof(pixelFormats[0]);

	// The formats init looks at: the uncompressed ones.
	const unsigned int UNCOMPRESSED_COUNT = 9;
}

const PixelFormatDesc* pf_to_pixel_format(PFenum pf)
{
	if (static_cast<unsigned int>(pf) >= FORMAT_COUNT)
	{
		return &pixelFormats[0];
	}
	return &pixelFormats[pf];
}

bool PixelFormatID::init(U32 bits, U32 rbits, U32 gbits, U32 bbits, U32 abits)
{
	for (unsigned int i = 0; i < UNCOMPRESSED_COUNT; i++)
	{
		const PixelFormatDesc& desc = pixelFormats[i];

		if (desc.bits == bits && (abits != 0) == desc.has_alpha && rbits == desc.rwidth && gbits == desc.gwidth &&
			bbits == desc.bwidth && abits == desc.awidth)
		{
			pf = static_cast<PFenum>(desc.pf);
			return true;
		}
	}
	pf = PF_UNKNOWN;
	return false;
}
