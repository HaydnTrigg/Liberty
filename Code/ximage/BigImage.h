#pragma once

#ifndef BIGIMAGE_H
#define BIGIMAGE_H

#include <vector>

#include "IBigImage.h"

#include <DACOM/TSmartPointer.h>	// COMPTR
#include <RP9/RenderPipeline.h>		// IRenderPipeline8B
#include <Shading/ITextureLibrary.h>	// ITextureLibrary2

/*
 * BigImage.h
 *
 * The DACOM "BigImage" component, implementing IBigImage2 (and thus
 * IBigImage). A plain DACOM component (the IDAComponent plumbing is supplied
 * by the DAComponent<> wrapper); the registration hooks are the hand-written
 * Register_/Shutdown_BigImage in BigImage.cpp.
 *
 * The image is cut into a grid of tiles. Every column is as wide as the
 * largest texture the device takes except the last, which holds what is left
 * of the image width; the rows work the same way. A tile that is not full
 * size gets a texture of the next power of two, and the image data is
 * stretched over all of it.
 */
struct BigImage : public IBigImage2
{
	BEGIN_DACOM_MAP_INBOUND(BigImage)
	DACOM_INTERFACE_ENTRY2(IID_IBigImage2, IBigImage2)
	DACOM_INTERFACE_ENTRY2(IID_IBigImage, IBigImage)
	END_DACOM_MAP()

	BigImage();
	~BigImage();

	// Called by the DACOM factory immediately after construction. Any failure
	// makes the factory delete the object again.
	GENRESULT init(BIGIMAGEDESC* desc);

	// *** IBigImage methods ***

	void DACOM_API RenderSquare(RECT* src, Vector* pnts) override;
	void DACOM_API RenderRects(RECT* src, RECT* dst) override;
	void DACOM_API GetDimensions(U32& out_width, U32& out_height) const override;
	void DACOM_API SetAlpha(float alpha) override;
	void DACOM_API SetColor(Vector* color) override;

	// *** IBigImage2 methods ***

	U32 DACOM_API GetNumTextures(void) override;
	DEFMETHOD(GetTexture)(int index, IRP_TEXTUREHANDLE* out_htexture, RECT* out_rect) override;
	DEFMETHOD(UpdateTextures)(U8* bits, PFenum* format, U32 width, U32 height, int stride) override;
	DEFMETHOD(Reserved)(void* arg) override;

protected:

	// The part of the source image one tile holds.
	struct Tile
	{
		U32 width;		// in pixels; less than the maximum in the last column
		U32 height;		// in pixels; less than the maximum in the last row
		int offset;		// of its first pixel in the source bits, in bytes
		bool full_width;
		bool full_height;
	};

	// Creates the textures from an image source: in the wanted format when the
	// source can deliver that, in the source's preferred format otherwise.
	bool create_textures(IImageSource* source, PFenum* dst_format);

	// Creates the textures from raw bits.
	bool create_textures(PFenum* dst_format, PFenum* src_format, U8* bits, int image_width, int image_height, int stride);

	// Works out a tile of an image of the component's size, stored with the
	// given line stride and bytes per pixel.
	Tile get_tile(U32 column, U32 row, U32 byte_depth, int stride) const;

	// Number of pixels of the image a tile column / row holds.
	U32 get_column_width(U32 column) const;
	U32 get_row_height(U32 row) const;

	// Sets the texture coordinates of every tile for a source rectangle. Tiles
	// the rectangle does not touch get zeroes.
	void calc_uv_extents(const RECT& src_rect);

	COMPTR<IRenderPipeline8B>		render_pipeline;
	COMPTR<ITextureLibrary2>		texture_library;

	std::vector<IRP_TEXTUREHANDLE>	textures;			// one per tile, row major
	std::vector<BIGIMAGEUV>			uvs;				// four per tile, for the last source rectangle

	U32								num_columns;
	U32								num_rows;
	int								width;				// of the whole image, in pixels
	int								height;

	U32								color;				// handed to the render callback
	U8								alpha;
	PFenum							texture_format;		// format the textures are created in
	BIGIMAGERENDERPROC				render_proc;

	U32								square_only;		// the device only takes square textures
	U32								max_width;			// largest texture the device takes
	U32								max_height;
};

/*
 * Component registration hooks, invoked from ximage.dll's entry point
 * (DllMain.cpp). XIMAGE_DEC is the host module's export/import decoration.
 */
extern "C"
{
	XIMAGE_DEC void Register_BigImage();
	XIMAGE_DEC void Shutdown_BigImage();
}

#endif // BIGIMAGE_H
