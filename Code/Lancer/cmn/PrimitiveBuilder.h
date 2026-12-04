#pragma once

#ifndef LANCER_CMN_PRIMITIVEBUILDER_H
#define LANCER_CMN_PRIMITIVEBUILDER_H

#include <string.h>

#include <RP9/RenderPipeline.h>
#include <x86math/3dMath.h>

/*
 * cmn/PrimitiveBuilder.h
 *
 * The render pipeline utility library's (RPUL) immediate-mode primitive
 * builder, the version the game was built with: OpenGL-like Begin / Color /
 * TexCoord / Vertex / End collecting the vertices of a primitive, drawn
 * through the render pipeline at End. Quads are collected as triangle lists
 * (two more vertices after every fourth), a line loop gets its first vertex
 * again at the end. This version also keeps an index buffer for EndIndexed
 * (a triangle list over the collected vertices) and does not reset in its
 * constructor.
 *
 * PrimitiveBuilder collects RPVertex (position, diffuse, one texture
 * coordinate set); MTPrimitiveBuilder collects MTVERTEX (position, diffuse,
 * two texture coordinate sets - no specular colour in this version).
 */

enum PBenum
{
	PB_NONE = 0,
	PB_POINTS = 0,
	PB_LINES = 1,
	PB_LINE_LOOP = 2,
	PB_LINE_STRIP = 3,
	PB_TRIANGLES = 4,
	PB_TRIANGLE_STRIP = 5,
	PB_TRIANGLE_FAN = 6,
	PB_QUADS = 7,
	PB_QUAD_STRIP = 8,
	PB_POLYGON = 9
};

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
class TPrimitiveBuilder
{
public:
	TPrimitiveBuilder(IRenderPipeline8B* pipeline = nullptr, UINT blocksize = 128);
	~TPrimitiveBuilder();

	TPrimitiveBuilder(const TPrimitiveBuilder&) = delete;
	TPrimitiveBuilder& operator=(const TPrimitiveBuilder&) = delete;

	void SetPipeline(IRenderPipeline8B* pipeline);
	void Begin(PBenum type);
	void Color4f(float r, float g, float b, float a);
	void Color3f(float r, float g, float b);
	void Color4ub(unsigned char r, unsigned char g, unsigned char b, unsigned char a);
	void TexCoord2f(float s, float t);
	// The vertex's index (for IndexTriangle / IndexQuad).
	U16 Vertex3f(float x, float y, float z);
	void Vertex2f(float x, float y);
	// A triangle / a quad (as the triangles a b c and a c d) of collected
	// vertices, by their indices.
	void IndexTriangle(UINT a, UINT b, UINT c);
	void IndexQuad(UINT a, UINT b, UINT c, UINT d);
	void End();
	void EndIndexed();
	void Reset();

	void VerifyBuffer();
	void VerifyIndexBuffer(UINT count);

	D3DPRIMITIVETYPE type;
	FVFVERTEXTYPE* vertex_buffer;
	UINT current_vertex;
	U32 fvf_vertex_flags;
	U16* index_buffer;
	UINT current_index;

protected:
	// The slot of the next vertex; in quad mode the fourth vertex of a quad
	// first gets the copies of the quad's first and third (its second
	// triangle).
	FVFVERTEXTYPE& NextVertex();

	IRenderPipeline8B* render_pipeline;
	UINT block_size;
	UINT num_vertex;
	UINT num_index;

	bool insert_at_end;
	bool watch_quad;
	UINT quad_vert_count;

	unsigned char last_r, last_g, last_b, last_a;
	float last_s, last_t;
};

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::TPrimitiveBuilder(IRenderPipeline8B* pipeline, UINT blocksize)
{
	type = D3DPT_POINTLIST;
	vertex_buffer = nullptr;
	current_vertex = 0;
	fvf_vertex_flags = FVFVERTEXTYPEFLAGS;
	index_buffer = nullptr;
	current_index = 0;

	render_pipeline = pipeline;
	if (render_pipeline)
		render_pipeline->AddRef();

	block_size = blocksize;
	num_vertex = 0;
	num_index = 0;
	insert_at_end = false;
	watch_quad = false;
	quad_vert_count = 0;
	last_r = last_g = last_b = last_a = 255;
	last_s = last_t = 0.0f;
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::~TPrimitiveBuilder()
{
	if (render_pipeline)
	{
		render_pipeline->Release();
		render_pipeline = nullptr;
	}

	delete[] vertex_buffer;
	vertex_buffer = nullptr;
	delete[] index_buffer;
	index_buffer = nullptr;
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::SetPipeline(IRenderPipeline8B* pipeline)
{
	if (render_pipeline)
	{
		render_pipeline->Release();
		render_pipeline = nullptr;
	}
	if (pipeline)
	{
		render_pipeline = pipeline;
		render_pipeline->AddRef();
	}
}

// Room for the next vertex: the buffer grows by a block when it is full.
template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::VerifyBuffer()
{
	if (current_vertex >= num_vertex)
	{
		FVFVERTEXTYPE* v = new FVFVERTEXTYPE[num_vertex + block_size];
		if (vertex_buffer)
			memcpy(v, vertex_buffer, sizeof(FVFVERTEXTYPE) * num_vertex);
		delete[] vertex_buffer;
		vertex_buffer = v;
		num_vertex += block_size;
	}
}

// Room for 'count' more indices: the buffer grows by three blocks.
template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::VerifyIndexBuffer(UINT count)
{
	if (current_index + count > num_index)
	{
		UINT grow = block_size * 3;
		U16* i = new U16[num_index + grow];
		if (index_buffer)
			memcpy(i, index_buffer, sizeof(U16) * num_index);
		delete[] index_buffer;
		index_buffer = i;
		num_index += grow;
	}
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::Reset()
{
	current_vertex = 0;
	quad_vert_count = 0;
	watch_quad = false;
	insert_at_end = false;
	current_index = 0;

	VerifyBuffer();
	VerifyIndexBuffer(1);
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::Begin(PBenum _type)
{
	Reset();
	switch (_type)
	{
	case PB_POINTS:
		type = D3DPT_POINTLIST;
		break;
	case PB_LINES:
		type = D3DPT_LINELIST;
		break;
	case PB_LINE_LOOP:
		type = D3DPT_LINESTRIP;
		insert_at_end = true;
		break;
	case PB_LINE_STRIP:
		type = D3DPT_LINESTRIP;
		break;
	case PB_TRIANGLES:
		type = D3DPT_TRIANGLELIST;
		break;
	case PB_TRIANGLE_STRIP:
		type = D3DPT_TRIANGLESTRIP;
		break;
	case PB_POLYGON:
	case PB_TRIANGLE_FAN:
		type = D3DPT_TRIANGLEFAN;
		break;
	case PB_QUAD_STRIP:
	case PB_QUADS:
		type = D3DPT_TRIANGLELIST;
		watch_quad = true;
		break;
	default:
		break;
	}
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::Color4f(float r, float g, float b, float a)
{
	last_r = static_cast<unsigned char>(r * 255.0);
	last_g = static_cast<unsigned char>(g * 255.0);
	last_b = static_cast<unsigned char>(b * 255.0);
	last_a = static_cast<unsigned char>(a * 255.0);
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::Color3f(float r, float g, float b)
{
	last_r = static_cast<unsigned char>(r * 255.0);
	last_g = static_cast<unsigned char>(g * 255.0);
	last_b = static_cast<unsigned char>(b * 255.0);
	last_a = 255;
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::Color4ub(unsigned char r, unsigned char g, unsigned char b, unsigned char a)
{
	last_r = r;
	last_g = g;
	last_b = b;
	last_a = a;
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::TexCoord2f(float s, float t)
{
	last_s = s;
	last_t = t;
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline FVFVERTEXTYPE& TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::NextVertex()
{
	if (watch_quad)
	{
		if ((quad_vert_count & 3) == 3)
		{
			current_vertex += 2;
			VerifyBuffer();
			vertex_buffer[current_vertex - 2] = vertex_buffer[current_vertex - 5];		// vertex 0 of the quad
			vertex_buffer[current_vertex - 1] = vertex_buffer[current_vertex - 3];		// vertex 2 of the quad
		}
		quad_vert_count++;
	}
	return vertex_buffer[current_vertex];
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline U16 TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::Vertex3f(float x, float y, float z)
{
	FVFVERTEXTYPE& v = NextVertex();
	v.r = last_r;
	v.g = last_g;
	v.b = last_b;
	v.a = last_a;
	v.u = last_s;
	v.v = last_t;
	v.pos.x = x;
	v.pos.y = y;
	v.pos.z = z;
	current_vertex++;
	VerifyBuffer();
	return static_cast<U16>(current_vertex - 1);
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::Vertex2f(float x, float y)
{
	Vertex3f(x, y, 0.0f);
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::IndexTriangle(UINT a, UINT b, UINT c)
{
	VerifyIndexBuffer(3);
	index_buffer[current_index++] = static_cast<U16>(a);
	index_buffer[current_index++] = static_cast<U16>(b);
	index_buffer[current_index++] = static_cast<U16>(c);
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::IndexQuad(UINT a, UINT b, UINT c, UINT d)
{
	VerifyIndexBuffer(6);
	index_buffer[current_index++] = static_cast<U16>(a);
	index_buffer[current_index++] = static_cast<U16>(b);
	index_buffer[current_index++] = static_cast<U16>(c);
	index_buffer[current_index++] = static_cast<U16>(a);
	index_buffer[current_index++] = static_cast<U16>(c);
	index_buffer[current_index++] = static_cast<U16>(d);
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::EndIndexed()
{
	if (render_pipeline)
		render_pipeline->draw_indexed_primitive(D3DPT_TRIANGLELIST, fvf_vertex_flags, vertex_buffer, current_vertex, index_buffer, current_index, 0);
}

template <class FVFVERTEXTYPE, U32 FVFVERTEXTYPEFLAGS>
inline void TPrimitiveBuilder<FVFVERTEXTYPE, FVFVERTEXTYPEFLAGS>::End()
{
	if (current_vertex == 0)
		return;

	if (insert_at_end)
	{
		vertex_buffer[current_vertex] = vertex_buffer[0];
		current_vertex++;
	}

	if (render_pipeline)
		render_pipeline->draw_primitive(type, fvf_vertex_flags, vertex_buffer, current_vertex, 0);
}

// The plain builder's vertex: position, diffuse colour, one texture
// coordinate set.
struct RPVertex
{
	Vector pos;
	unsigned char b, g, r, a;
	float u, v;
};

const U32 D3DFVF_RPVERTEX = D3DFVF_XYZ | D3DFVF_DIFFUSE | D3DFVF_TEX1;

typedef TPrimitiveBuilder<RPVertex, D3DFVF_RPVERTEX> PrimitiveBuilder;

// The multi-texture vertex.
struct MTVERTEX
{
	Vector pos;
	unsigned char b, g, r, a;
	float u, v;
	float u2, v2;
};

const U32 MTVERTEX_FVFFLAGS = D3DFVF_XYZ | D3DFVF_DIFFUSE | D3DFVF_TEX2;

class MTPrimitiveBuilder : public TPrimitiveBuilder<MTVERTEX, MTVERTEX_FVFFLAGS>
{
public:
	MTPrimitiveBuilder(IRenderPipeline8B* pipeline = nullptr, UINT blocksize = 128) : TPrimitiveBuilder<MTVERTEX, MTVERTEX_FVFFLAGS>(pipeline, blocksize)
	{
		last_s2 = last_t2 = 0.0f;
	}

	// The second texture coordinate set of the next vertices.
	void MultiTexCoord2f(float s, float t)
	{
		last_s2 = s;
		last_t2 = t;
	}

	void Vertex3f(float x, float y, float z)
	{
		MTVERTEX& v = NextVertex();
		v.r = last_r;
		v.g = last_g;
		v.b = last_b;
		v.a = last_a;
		v.u = last_s;
		v.v = last_t;
		v.u2 = last_s2;
		v.v2 = last_t2;
		v.pos.x = x;
		v.pos.y = y;
		v.pos.z = z;
		current_vertex++;
		VerifyBuffer();
	}

	float last_s2, last_t2;
};

#endif // LANCER_CMN_PRIMITIVEBUILDER_H
