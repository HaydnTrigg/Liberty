#pragma once

#ifndef IBIGIMAGE_H
#define IBIGIMAGE_H

#include <DACOM.h>

#include <RP9/Pixel.h>			// PFenum
#include <RP9/RPTexture.h>		// IRP_TEXTUREHANDLE

/*
 * IBigImage.h
 *
 * Public DACOM interfaces of ximage.dll's BigImage component (dalibs
 * include/BigImage.h).
 *
 * A BigImage takes a bitmap of any size and breaks it into textures of a size
 * the video card can handle (tiles, in row major order). Any rectangle of the
 * image can then be drawn onto a destination rectangle: RenderRects works out
 * which part of which tile goes where and hands every piece to the render
 * callback the image was created with.
 *
 * To create one, fill in a BIGIMAGEDESC with either an IImageSource or a
 * pointer to the image bits and pass it to CreateInstance.
 */

struct IRenderPipeline8B;
struct IImageSource;
class Vector;

// One texture coordinate pair. Each tile has four of them, in the order top
// left, top right, bottom left, bottom right.
struct BIGIMAGEUV
{
	float u;
	float v;
};

// The destination rectangle of one tile, as handed to the render callback.
struct BIGIMAGERECT
{
	float left;
	float bottom;
	float right;
	float top;
};

// Draws one tile; called by RenderRects for every tile the source rectangle
// touches. uv points at the tile's four texture coordinate pairs.
typedef void (__cdecl* BIGIMAGERENDERPROC)(IRP_TEXTUREHANDLE htexture, U32 color, BIGIMAGERECT* dst, BIGIMAGEUV* uv);

#define CLSID_BigImage "BigImage"

// Describes the image to the BigImage factory.
struct BIGIMAGEDESC : public DACOMDESC
{
	IRenderPipeline8B*	PIPE;			// pipe to create the textures with
	IImageSource*		SrcImage;		// image to chop up; NULL when using a memory buffer
	PFenum*				DstFmt;			// format wanted for the textures
	PFenum*				SrcFmt;			// format of the bits in the memory buffer
	U8*					pBits;			// memory buffer; unused with an IImageSource
	int					Width;			// size of the image in the memory buffer
	int					Height;
	int					Stride;			// bytes per line of the memory buffer
	BIGIMAGERENDERPROC	RenderProc;		// draws the tiles for RenderRects

	// From an IImageSource.
	BIGIMAGEDESC(IRenderPipeline8B* pipe, IImageSource* source, PFenum* dst_format, BIGIMAGERENDERPROC render_proc) :
		DACOMDESC(CLSID_BigImage),
		PIPE(pipe),
		SrcImage(source),
		DstFmt(dst_format),
		SrcFmt(nullptr),
		pBits(nullptr),
		Width(0),
		Height(0),
		Stride(0),
		RenderProc(render_proc)
	{
		size = sizeof(*this);
	}

	// From raw bits.
	BIGIMAGEDESC(IRenderPipeline8B* pipe, PFenum* dst_format, U8* bits, PFenum* src_format, int width, int height, int stride, BIGIMAGERENDERPROC render_proc) :
		DACOMDESC(CLSID_BigImage),
		PIPE(pipe),
		SrcImage(nullptr),
		DstFmt(dst_format),
		SrcFmt(src_format),
		pBits(bits),
		Width(width),
		Height(height),
		Stride(stride),
		RenderProc(render_proc)
	{
		size = sizeof(*this);
	}
};

#define IID_IBigImage DACOM_MAKE_IID("IBigImage")
DACOM_INTERFACE(IBigImage, IID_IBigImage);

struct DACOM_NO_VTABLE IBigImage : public IDAComponent
{
	// Draws the image onto four points of a plane. Does nothing in the
	// shipped component.
	virtual void DACOM_API RenderSquare(RECT* src, Vector* pnts) = 0;

	// Draws the part of the image src names (the whole image when NULL or
	// empty) onto dst. src is treated as normalized; dst may be reversed or
	// flipped to mirror the image.
	virtual void DACOM_API RenderRects(RECT* src, RECT* dst) = 0;

	// Size of the image in pixels.
	virtual void DACOM_API GetDimensions(U32& out_width, U32& out_height) const = 0;

	// Alpha and colour handed to the render callback with every tile.
	virtual void DACOM_API SetAlpha(float alpha) = 0;
	virtual void DACOM_API SetColor(Vector* color) = 0;
};

#define IID_IBigImage2 DACOM_MAKE_IID("IBigImage2")
DACOM_INTERFACE(IBigImage2, IID_IBigImage2);

struct DACOM_NO_VTABLE IBigImage2 : public IBigImage
{
	// The tiles the image was broken into. As shipped, GetTexture reports the
	// rectangle of the whole image for every tile.
	virtual U32 DACOM_API GetNumTextures(void) = 0;
	DEFMETHOD(GetTexture)(int index, IRP_TEXTUREHANDLE* out_htexture, RECT* out_rect) = 0;

	// Refreshes the tiles from bits holding an image of the same size.
	DEFMETHOD(UpdateTextures)(U8* bits, PFenum* format, U32 width, U32 height, int stride) = 0;

	// Not implemented in the shipped component.
	DEFMETHOD(Reserved)(void* arg) = 0;
};

#endif // IBIGIMAGE_H
