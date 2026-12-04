#include <DACOM.h>

#include "BigImage.h"
#include "IImageSource.h"

#include <windows.h>

#include <Vector.h>						// Vector
#include <Core/TempStr.h>				// TEMPSTR

/*
 * BigImage.cpp
 *
 * ximage.dll - the DACOM "BigImage" component.
 *
 * Ported from the shipped ximage.dll (dalibs Src/ximage/bigimage.cpp, K.
 * Baird; an older version is in the Conquest tree as daui/bigimage.cpp). The
 * shipped code walks the full tiles, the last column, the last row and the
 * corner tile in four copies of the same block, once to create the textures
 * and once more to update them; here one loop over the tile grid does both.
 */

//--------------------------------------------------------------------------//
// Local helpers
//--------------------------------------------------------------------------//

// Bits per pixel of a format. Zero for the formats without a pixel size of
// their own (unknown, compressed, the texture classes), as in the format table
// of the shipped DLL.
static U32 PixelFormatBits(PFenum format)
{
	if (format <= PF_UNKNOWN || format >= PF_NEW_MAX_UNCOMPRESSED)
	{
		return 0;
	}

	return PixelFormat(format).num_bits();
}

// A power of two stays as it is; anything else goes up to the next one.
static int NextPowerOfTwo(int num)
{
	const bool is_power_of_two = (num & (num - 1)) == 0;

	int power = 1;
	while (num != 0)
	{
		num >>= 1;
		power <<= 1;
	}

	return is_power_of_two ? (power >> 1) : power;
}

// Puts left before right and top before bottom. Returns false, leaving the
// rectangle alone, when it is empty.
static bool NormalizeRect(RECT* rect)
{
	if (rect->right == rect->left || rect->bottom == rect->top)
	{
		return false;
	}

	if (rect->right < rect->left)
	{
		const LONG left = rect->left;
		rect->left = rect->right;
		rect->right = left;
	}

	if (rect->bottom < rect->top)
	{
		const LONG top = rect->top;
		rect->top = rect->bottom;
		rect->bottom = top;
	}

	return true;
}

//--------------------------------------------------------------------------//
// BigImage
//--------------------------------------------------------------------------//

BigImage::BigImage() :
	num_columns(0),
	num_rows(0),
	width(0),
	height(0),
	color(0xFFFFFF),
	alpha(0xFF),
	texture_format(PF_UNKNOWN),
	render_proc(nullptr),
	square_only(0),
	max_width(0),
	max_height(0)
{
}

BigImage::~BigImage()
{
	for (IRP_TEXTUREHANDLE texture : textures)
	{
		if (texture != nullptr)
		{
			render_pipeline->destroy_texture(texture);
		}
	}
}

GENRESULT BigImage::init(BIGIMAGEDESC* desc)
{
	// As shipped. The factory only lets descriptors of exactly this size
	// through, so this always holds.
	if (desc->size <= sizeof(BIGIMAGEDESC))
	{
		render_proc = desc->RenderProc;
	}

	if (desc->PIPE == nullptr)
	{
		return GR_GENERIC;
	}

	render_pipeline = desc->PIPE;
	render_pipeline->query_device_ability(RP_A_TEXTURE_SQUARE_ONLY, &square_only);
	render_pipeline->query_device_ability(RP_A_TEXTURE_MAX_WIDTH, &max_width);
	render_pipeline->query_device_ability(RP_A_TEXTURE_MAX_HEIGHT, &max_height);

	// The texture library is reached through the pipeline's container. (The
	// shipped component asks for ITextureLibraryA and calls the same method.)
	if (render_pipeline->QueryInterface(IID_ITextureLibrary2, texture_library) < GR_OK)
	{
		return GR_GENERIC;
	}

	bool created;
	if (desc->SrcImage != nullptr)
	{
		created = create_textures(desc->SrcImage, desc->DstFmt);
	}
	else
	{
		created = create_textures(desc->DstFmt, desc->SrcFmt, desc->pBits, desc->Width, desc->Height, desc->Stride);
	}

	return created ? GR_OK : GR_GENERIC;
}

//--------------------------------------------------------------------------//
// Tiles
//--------------------------------------------------------------------------//

U32 BigImage::get_column_width(U32 column) const
{
	const U32 remainder = static_cast<U32>(width) % max_width;
	return (column + 1 < num_columns || remainder == 0) ? max_width : remainder;
}

U32 BigImage::get_row_height(U32 row) const
{
	const U32 remainder = static_cast<U32>(height) % max_height;
	return (row + 1 < num_rows || remainder == 0) ? max_height : remainder;
}

BigImage::Tile BigImage::get_tile(U32 column, U32 row, U32 byte_depth, int stride) const
{
	Tile tile;

	tile.full_width = column < static_cast<U32>(width) / max_width;
	tile.full_height = row < static_cast<U32>(height) / max_height;
	tile.width = tile.full_width ? max_width : static_cast<U32>(width) % max_width;
	tile.height = tile.full_height ? max_height : static_cast<U32>(height) % max_height;
	tile.offset = static_cast<int>(column * max_width * byte_depth + row * max_height * stride);

	return tile;
}

bool BigImage::create_textures(IImageSource* source, PFenum* dst_format)
{
	PFenum preferred_format = PF_UNKNOWN;
	if (source->GetPreferredFormat(&preferred_format) != GR_OK)
	{
		return false;
	}

	U32 image_width = 0;
	U32 image_height = 0;
	if (source->GetDimensions(image_width, image_height) != GR_OK)
	{
		return false;
	}

	const U32 dst_byte_depth = (PixelFormatBits(*dst_format) + 7) >> 3;
	const U32 src_byte_depth = (PixelFormatBits(preferred_format) + 7) >> 3;

	// Try for the image in the format of the textures first.
	std::vector<U8> bits(image_width * image_height * dst_byte_depth);
	if (source->GetImage(*dst_format, bits.data(), image_width * dst_byte_depth, nullptr) == GR_OK)
	{
		return create_textures(dst_format, dst_format, bits.data(), image_width, image_height, image_width * dst_byte_depth);
	}

	bits.resize(image_width * image_height * src_byte_depth);
	if (source->GetImage(preferred_format, bits.data(), image_width * src_byte_depth, nullptr) != GR_OK)
	{
		return false;
	}

	return create_textures(dst_format, &preferred_format, bits.data(), image_width, image_height, image_width * src_byte_depth);
}

bool BigImage::create_textures(PFenum* dst_format, PFenum* src_format, U8* bits, int image_width, int image_height, int stride)
{
	if (texture_library->choose_texture_format(dst_format, &texture_format) < GR_OK)
	{
		return false;
	}

	width = image_width;
	height = image_height;

	const U32 columns = static_cast<U32>(width) / max_width + ((static_cast<U32>(width) % max_width) ? 1 : 0);
	const U32 rows = static_cast<U32>(height) / max_height + ((static_cast<U32>(height) % max_height) ? 1 : 0);
	if (columns * rows == 0)
	{
		return true;
	}

	textures.assign(columns * rows, nullptr);
	uvs.assign(columns * rows * 4, BIGIMAGEUV{});

	const U32 byte_depth = (PixelFormatBits(*src_format) + 7) >> 3;

	for (U32 row = 0; row < rows; row++)
	{
		for (U32 column = 0; column < columns; column++)
		{
			const Tile tile = get_tile(column, row, byte_depth, stride);
			IRP_TEXTUREHANDLE& texture = textures[column + row * columns];

			// A tile short of the maximum gets a texture of the next power of
			// two. When the device only takes square textures the corner tile
			// gets the square that fits, the others a full size texture.
			U32 texture_width = tile.full_width ? max_width : NextPowerOfTwo(tile.width);
			U32 texture_height = tile.full_height ? max_height : NextPowerOfTwo(tile.height);
			if (square_only)
			{
				if (tile.full_width || tile.full_height)
				{
					texture_width = max_width;
					texture_height = max_height;
				}
				else
				{
					texture_width = texture_height = __max(texture_width, texture_height);
				}
			}

			if (render_pipeline->create_texture(texture_width, texture_height, &texture_format, 1, 0, &texture) != GR_OK)
			{
				// As shipped: the size of the image and a fixed depth, not what
				// was asked for.
				GENERAL_WARNING(TEMPSTR("Failed to allocate %d by %d, %d bpp texture.", image_width, image_height, 16));
				return false;
			}

			if (render_pipeline->set_texture_level_data(texture, 0, tile.width, tile.height, stride, src_format, bits + tile.offset, nullptr, nullptr) != GR_OK)
			{
				GENERAL_WARNING(" failed to set texture level data ");
				render_pipeline->destroy_texture(texture);
				texture = nullptr;
				return false;
			}
		}
	}

	num_columns = columns;
	num_rows = rows;
	return true;
}

void BigImage::calc_uv_extents(const RECT& src_rect)
{
	// The columns and rows the edges of the source rectangle fall in.
	const U32 left_column = static_cast<U32>(src_rect.left) / max_width;
	const U32 right_column = static_cast<U32>(src_rect.right) / max_width;
	const U32 top_row = static_cast<U32>(src_rect.top) / max_height;
	const U32 bottom_row = static_cast<U32>(src_rect.bottom) / max_height;

	for (U32 column = 0; column < num_columns; column++)
	{
		const bool in_column = (left_column <= column && right_column >= column);

		// Where the rectangle's left and right edges lie in this column of
		// textures; an edge outside the column maps to the texture's own.
		float left_u = 0.0f;
		float right_u = 0.0f;
		if (in_column)
		{
			const float column_width = static_cast<float>(get_column_width(column));

			left_u = (left_column == column) ? static_cast<float>(static_cast<U32>(src_rect.left) % max_width) / column_width : 0.0f;
			right_u = (right_column == column) ? static_cast<float>(static_cast<U32>(src_rect.right) % max_width) / column_width : 1.0f;
		}

		for (U32 row = 0; row < num_rows; row++)
		{
			BIGIMAGEUV* uv = &uvs[4 * (column + row * num_columns)];

			// Tiles the rectangle does not touch keep the u range of their
			// column, if it has one, and get no v range.
			float top_v = 0.0f;
			float bottom_v = 0.0f;
			if (in_column && top_row <= row && bottom_row >= row)
			{
				const float row_height = static_cast<float>(get_row_height(row));

				top_v = (top_row == row) ? static_cast<float>(static_cast<U32>(src_rect.top) % max_height) / row_height : 0.0f;
				bottom_v = (bottom_row == row) ? static_cast<float>(static_cast<U32>(src_rect.bottom) % max_height) / row_height : 1.0f;
			}

			uv[0].u = left_u;
			uv[0].v = top_v;
			uv[1].u = right_u;
			uv[1].v = top_v;
			uv[2].u = left_u;
			uv[2].v = bottom_v;
			uv[3].u = right_u;
			uv[3].v = bottom_v;
		}
	}
}

//--------------------------------------------------------------------------//
// IBigImage
//--------------------------------------------------------------------------//

void BigImage::RenderSquare(RECT* src, Vector* pnts)
{
}

/*
 * A series of coordinate changes. With the scale from source image pixels to
 * the destination
 *
 *   x_scale = (dst.right - dst.left) / (src.right - src.left)
 *   y_scale = (dst.bottom - dst.top) / (src.bottom - src.top)
 *
 * the part of a tile the source rectangle covers is the tile's u (or v) range,
 * so its size on the destination is that range times the tile's size in
 * pixels times the scale. The tiles are laid out next to each other from the
 * destination's left top corner.
 */
void BigImage::RenderRects(RECT* src, RECT* dst)
{
	// Without a source rectangle, or with an empty one, the whole image.
	RECT src_rect;
	if (src != nullptr)
	{
		src_rect = *src;
	}
	if (src == nullptr || !NormalizeRect(&src_rect))
	{
		SetRect(&src_rect, 0, 0, width, height);
	}

	calc_uv_extents(src_rect);

	// An empty image has nothing to draw (and no scale).
	if (src_rect.right == src_rect.left || src_rect.bottom == src_rect.top)
	{
		return;
	}

	const float x_scale = static_cast<float>(dst->right - dst->left) / static_cast<float>(src_rect.right - src_rect.left);
	const float y_scale = static_cast<float>(dst->bottom - dst->top) / static_cast<float>(src_rect.bottom - src_rect.top);

	float x = static_cast<float>(dst->left);

	for (U32 column = 0; column < num_columns; column++)
	{
		// Every tile of a column has the same u range.
		const float u_range = uvs[4 * column + 1].u - uvs[4 * column].u;
		const float tile_width = static_cast<float>(get_column_width(column)) * x_scale * u_range;

		float y = static_cast<float>(dst->top);

		for (U32 row = 0; row < num_rows; row++)
		{
			const U32 index = column + row * num_columns;
			BIGIMAGEUV* uv = &uvs[4 * index];

			const float v_range = uv[2].v - uv[0].v;
			const float tile_height = static_cast<float>(get_row_height(row)) * y_scale * v_range;

			// Columns the source rectangle does not touch are skipped.
			if (u_range != 0.0f)
			{
				if (render_proc != nullptr)
				{
					// The half pixel lines the texels up with the pixels.
					BIGIMAGERECT rect;
					rect.left = x - 0.5f;
					rect.bottom = y + tile_height - 0.5f;
					rect.right = x + tile_width - 0.5f;
					rect.top = y - 0.5f;

					// As shipped: once SetColor has been called the colour
					// carries an alpha of its own (0xFF) that this cannot lower.
					render_proc(textures[index], color | (alpha << 24), &rect, uv);
				}

				y += tile_height;
			}
		}

		x += tile_width;
	}
}

void BigImage::GetDimensions(U32& out_width, U32& out_height) const
{
	out_width = width;
	out_height = height;
}

void BigImage::SetAlpha(float new_alpha)
{
	alpha = static_cast<U8>(static_cast<S32>(new_alpha * 255.0f));
}

void BigImage::SetColor(Vector* new_color)
{
	color = D3DCOLOR_COLORVALUE(new_color->x, new_color->y, new_color->z, 1.0f);
}

//--------------------------------------------------------------------------//
// IBigImage2
//--------------------------------------------------------------------------//

U32 BigImage::GetNumTextures(void)
{
	return static_cast<U32>(textures.size());
}

GENRESULT BigImage::GetTexture(int index, IRP_TEXTUREHANDLE* out_htexture, RECT* out_rect)
{
	if (index < 0 || index >= static_cast<int>(textures.size()))
	{
		return GR_GENERIC;
	}

	*out_htexture = textures[index];
	SetRect(out_rect, 0, 0, width, height);
	return GR_OK;
}

GENRESULT BigImage::UpdateTextures(U8* bits, PFenum* format, U32 image_width, U32 image_height, int stride)
{
	if (image_width != static_cast<U32>(width) || image_height != static_cast<U32>(height))
	{
		return GR_INVALID_PARMS;
	}

	if (bits == nullptr || format == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	const U32 byte_depth = (PixelFormatBits(*format) + 7) >> 3;

	for (U32 row = 0; row < num_rows; row++)
	{
		for (U32 column = 0; column < num_columns; column++)
		{
			const Tile tile = get_tile(column, row, byte_depth, stride);

			if (render_pipeline->set_texture_level_data(textures[column + row * num_columns], 0, tile.width, tile.height, stride, format, bits + tile.offset, nullptr, nullptr) != GR_OK)
			{
				GENERAL_NOTICE(" failed to set texture level data ");
				return GR_GENERIC;
			}
		}
	}

	return GR_OK;
}

GENRESULT BigImage::Reserved(void* arg)
{
	return GR_NOT_IMPLEMENTED;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (ximage/DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_bigImageFactory = nullptr;

extern "C"
{
	/*
	 * Registers the BigImage component factory with the component manager.
	 */
	void Register_BigImage()
	{
		ICOManager* DACOM = DACOM_Acquire();
		if (DACOM == nullptr)
		{
			GENERAL_WARNING(TEMPSTR("%s: unable to acquire DACOM to register component '%s'!\n", DACOM_LIBRARY_NAME, CLSID_BigImage));
			return;
		}

		IComponentFactory* factory = new DAComponentFactory<DAComponent<BigImage>, BIGIMAGEDESC>(CLSID_BigImage);
		if (DACOM->RegisterComponent(factory, CLSID_BigImage, DACOM_LOW_PRIORITY) == GR_OK)
		{
			g_bigImageFactory = factory;
		}
		else
		{
			GENERAL_WARNING(TEMPSTR("%s: unable to register component '%s'!\n", DACOM_LIBRARY_NAME, CLSID_BigImage));
		}

		// The manager keeps its own reference.
		factory->Release();
	}

	/*
	 * Unregisters the BigImage component factory.
	 */
	void Shutdown_BigImage()
	{
		if (g_bigImageFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_bigImageFactory, CLSID_BigImage);
			g_bigImageFactory = nullptr;
		}
	}
}
