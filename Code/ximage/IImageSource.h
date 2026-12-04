#pragma once

#ifndef IIMAGESOURCE_H
#define IIMAGESOURCE_H

#include <DACOM.h>

#include <RP9/Pixel.h>			// PFenum

/*
 * IImageSource.h
 *
 * Public DACOM interface of anything that can expose bitmap data (dalibs
 * include/IImageSource.h). BigImage can be created from one.
 */

#define IID_IImageSource DACOM_MAKE_IID("IImageSource")
DACOM_INTERFACE(IImageSource, IID_IImageSource);

struct DACOM_NO_VTABLE IImageSource : public IDAComponent
{
	// Writes the image, or the part of it rect names, into buffer in the
	// desired format. buffer_stride is the size of a buffer line in bytes.
	// Palettized images are converted to other formats, but not the other way
	// around.
	DEFMETHOD(GetImage)(PFenum desired_format, void* buffer, int buffer_stride, const RECT* rect = nullptr) = 0;

	// Palettized images: writes the palette and the number of colours in it.
	DEFMETHOD(GetColorTable)(U32* out_num_colors, U32* out_packed_argb) = 0;

	// Size of the image in pixels.
	DEFMETHOD(GetDimensions)(U32& out_width, U32& out_height) const = 0;

	// The format GetImage returns most efficiently.
	DEFMETHOD(GetPreferredFormat)(PFenum* out_format) = 0;
};

#endif // IIMAGESOURCE_H
