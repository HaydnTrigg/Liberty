#pragma once

#ifndef LANCER_CMN_QUADCACHE_H
#define LANCER_CMN_QUADCACHE_H

#include <vector>

#include <DACOM/DACOM.h>
#include <Shading/ITextureLibrary.h>
#include <ximage/IBigImage.h>

/*
 * cmn/QuadCache.h
 *
 * The quad cache: textured screen quads and pre-transformed vertices,
 * collected per group (a QuadGroup: the CRC of a name - "font", "image",
 * "effects", "buttons" ...) and per texture and blend mode (a Batch), and
 * drawn when the group is flushed. The text, the cursor-free 2D images, the
 * billboards and flares of the effects and the HUD's bars go through it.
 *
 * A QuadImage is a texture and the part of it a quad shows. The texture
 * library hands out its frames as ITL_TEXTUREFRAME_IRP (the same five values;
 * ToQuadImage converts one); the quad cache keeps the texture coordinates as
 * a QuadRect because quads copy and clip them as one.
 */

class Vector;
struct ICamera;
struct IRenderPipeline8B;
struct IVertexBufferManager;
struct IRPIndexBuffer;
struct IRPDraw;

class QuadGroup
{
public:
	constexpr QuadGroup(unsigned long crc) : crc(crc)
	{
	}

	// The group of a name.
	QuadGroup(const char* name) : crc(DACOM_CRC::GetCRC32(name))
	{
	}

	bool operator==(const QuadGroup& other) const
	{
		return crc == other.crc;
	}

	bool operator!=(const QuadGroup& other) const
	{
		return crc != other.crc;
	}

	bool operator<(const QuadGroup& other) const
	{
		return crc < other.crc;
	}

private:
	unsigned long crc;
};

// A rectangle: of the screen in pixels, or of a texture.
struct QuadRect
{
	float x0, y0, x1, y1;
};

// A texture and the part of it a quad shows.
struct QuadImage
{
	uintptr_t texture;		// the render pipeline's texture (IRP_TEXTUREHANDLE)
	QuadRect uv;
};

// A texture library frame (ITextureLibrary2::get_texture_frame) as a quad
// image.
inline QuadImage ToQuadImage(const ITL_TEXTUREFRAME_IRP& frame)
{
	return { frame.rp_texture_id, { frame.u0, frame.v0, frame.u1, frame.v1 } };
}

// A screen rectangle: four D3DFVF_XYZRHW | DIFFUSE | SPECULAR | TEX1
// vertices when drawn.
struct Quad
{
	QuadRect rect;
	float z;
	float rhw;
	QuadRect uv;
	DWORD color;
};

namespace QuadCache
{
	// A pre-transformed vertex (D3DFVF_XYZRHW | D3DFVF_DIFFUSE |
	// D3DFVF_SPECULAR | D3DFVF_TEX1).
	struct Vertex
	{
		void set(float x, float y, float z, float rhw, DWORD diffuse, float u, float v)
		{
			this->x = x;
			this->y = y;
			this->z = z;
			this->rhw = rhw;
			this->diffuse = diffuse;
			specular = 0;
			this->u = u;
			this->v = v;
		}

		float x, y, z, rhw;
		DWORD diffuse;
		DWORD specular;
		float u, v;
	};

	// The quads and vertices of one texture and blend mode.
	struct Batch
	{
		void reset()
		{
			quads.clear();
			verts.clear();
		}

		void init(uintptr_t texture, int blend)
		{
			this->texture = texture;
			this->blend = blend;
			reset();
		}

		int num_vertices() const
		{
			return static_cast<int>(verts.size() + quads.size() * 4);
		}

		Quad* add_quad()
		{
			return &quads.emplace_back();
		}

		// A quad at depth 1.
		void add_quad(const QuadRect& rect, const QuadRect& uv, DWORD color)
		{
			Quad* q = add_quad();
			q->rect = rect;
			q->z = 1.0f;
			q->rhw = 1.0f;
			q->uv = uv;
			q->color = color;
		}

		// 'count' more vertices; the first of them.
		Vertex* add_vertices(int count)
		{
			size_t first = verts.size();
			verts.resize(first + count);
			return &verts[first];
		}

		// The quads (four vertices each) and the vertices into a vertex
		// buffer, two triangles of every four vertices.
		void render(IRenderPipeline8B* rp, IVertexBufferManager* vbm, IRPIndexBuffer* ib, IRPDraw* draw);

		std::vector<Quad> quads;
		std::vector<Vertex> verts;
		uintptr_t texture = 0;
		int blend = 0;			// 0: none, 1: additive, 2: alpha
	};

	// No group; the group being collected (Flush: the current group).
	inline constexpr QuadGroup noGroup(0UL);
	inline constexpr QuadGroup currentGroupKey(0xFFFFFFFFUL);

	// The whole of no texture.
	extern QuadImage defaultImage;

	// The group the next quads go into.
	void SetGroup(QuadGroup group);
	// Every group's quads dropped.
	void Clear();
	// The batch the next quads of an image go to, in the current group: the
	// current batch if it has the image's texture and the blend mode, else
	// (search) the group's first such batch, else a new one. The
	// image's texture coordinates are the next billboards' and flares'.
	Batch* GetBatch(const QuadImage& image, int blend, bool search);
	// A billboard of the current image at a world position, turned by 'angle'
	// on the screen.
	void AddBillboard(ICamera* camera, const Vector& pos, DWORD color, float size, float angle);
	// A flare at a world position: a quad of each colour (RGB, 0 - 1) with
	// the half sizes size1 / size2 (view units at the near plane); false if it
	// is behind the near plane or both quads are smaller than a pixel.
	bool AddFlare(ICamera* camera, const Vector& pos, const float* color1, const float* color2, float size1, float size2);
	// Draws a group's batches (currentGroupKey: the current group) with the 2D
	// render states.
	void Flush(IRenderPipeline8B* rp, QuadGroup group);
	// Clips a span [lo, hi] to [min, max), moving its texture coordinates
	// [tlo, thi] along ('size' is the span's length): 0 outside, 1 inside,
	// -1 clipped.
	int Clip(float* lo, float* hi, float* tlo, float* thi, float min, float max, float size);
	// A tile of a BigImage drawn at once (BIGIMAGERENDERPROC).
	void DrawImage(IRP_TEXTUREHANDLE texture, U32 color, BIGIMAGERECT* rect, BIGIMAGEUV* uv);
}

#endif // LANCER_CMN_QUADCACHE_H
