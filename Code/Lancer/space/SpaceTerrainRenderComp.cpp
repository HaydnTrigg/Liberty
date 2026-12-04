#include <math.h>
#include <stdlib.h>

#include <algorithm>

#include <Common/Common.h>
#include <Common/Exclusion.h>
#include <Common/INI_Reader.h>
#include <Common/Universe.h>
#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>
#include <RP9/VertexBufferManager.h>
#include <Shading/ITextureLibrary.h>

#include "Config.h"
#include "PixelFormat.h"
#include "cmn/EngineCamera.h"
#include "cmn/EngineLight.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderStates.h"
#include "cmn/ShapeDB.h"
#include "cmn/VertexFormat.h"
#include "space/GameLit.h"
#include "space/SpaceMath.h"
#include "space/StarSys.h"
#include "space/SpaceTerrainRenderComp.h"

/*
 * space/SpaceTerrainRenderComp.cpp
 *
 * The terrain of space that is drawn rather than simulated: an asteroid
 * field's band (a ring of cells round the field's zone, faded with the
 * camera's distance and the angle it is seen at, lit by the suns near the
 * field), its billboard rocks (triangles scattered round a point ahead of the
 * camera and placed again as the camera moves on), the clouds of the planets'
 * rings and of the nebulae (puffs scattered round a point ahead of the camera,
 * flashing with the cloud's lightning) and the nebulae's lightning bolts.
 */

// A piece of an asteroid field's band: a run of its cells.
struct FieldPiece
{
	int start;						// its cells: from start
	int end;						// to before end
	Vector position;				// its middle
	float radius;					// reaching its ends
};

// A cell of a band: faded in with the camera's distance and its facing.
struct GroupCell
{
	GroupCell() : frontColor(1.0f, 1.0f, 1.0f), backColor(0.2f, 0.2f, 0.2f)
	{
		fade = 1.0f;
		halfHeight = 1000.0f;
		facing = true;
	}

	// The fade from the camera's distance (the distances given squared) - in
	// from nearOut to nearIn, out from farIn to farOut - and, seen edge-on,
	// less.
	void update_fade(const Vector& camera, float nearOut, float nearIn, float farIn, float farOut);

	Vector position;
	float halfHeight;				// half the band's height here
	Vector normal;					// out from the band
	Vector frontColor;				// lit, the camera on the side of the normal
	Vector backColor;				// lit, the camera on the other side
	float fade;
	bool facing;					// the camera on the side of the normal
};

// A puff of a cloud.
struct CloudPuff
{
	CloudPuff()
	{
		placed = false;
		hidden = false;
	}

	// A puff at the position: its size, its colour between the cloud's two
	// and one of the cloud's shapes, picked by their weights (failing that,
	// any).
	void init(const Vector& position, float radius, const Vector& colorA, const Vector& colorB, const float* weights,
		int shapeCount);

	Vector position;
	Vector color;					// between the cloud's two
	float size;						// 0.8 - 1.2 of the cloud's puff radius
	int shape;						// one of the cloud's
	Vector flashPosition;			// where it was when its lightning came
	Vector flashUp;					// a random up across the view then, 5 long
	float flashTime;				// its lightning's age (below 0: the wait for it; -1: none)
	float flash;					// how bright its lightning is this frame
	float flashRandom;				// a random number drawn with the lightning
	Vector drift;					// per second
	bool placed;					// placed round the cloud's centre
	bool hidden;					// placed but not drawn
	float depth;					// its depth in the view (the puffs are sorted by it)
};

// A stream of vertices of a locked vertex buffer: where the next one goes and
// the step to the one after.
struct VertexStream
{
	VertexStream() : data(nullptr), stride(0)
	{
	}

	void next()
	{
		data += stride;
	}

	Vector& vector()
	{
		return *reinterpret_cast<Vector*>(data);
	}

	U32& dword()
	{
		return *reinterpret_cast<U32*>(data);
	}

	float* floats()
	{
		return reinterpret_cast<float*>(data);
	}

	U8* data;
	U32 stride;
};

// The streams over vertices of a format: positions at the start, the colours
// behind the position and the normal, the texture coordinates behind the
// colours, each a vertex apart.
static void SetStreams(VertexStream& positions, VertexStream& colors, VertexStream& uvs, void* data, U32 fvf)
{
	const U32 stride = fvf_sizeof(fvf);
	positions.data = static_cast<U8*>(data);
	positions.stride = stride;
	colors.data = static_cast<U8*>(data) + fvf_sizeof_position(fvf) + fvf_sizeof_normal(fvf);
	colors.stride = stride;
	uvs.data = static_cast<U8*>(data) + fvf_sizeof_position(fvf) + fvf_sizeof_normal(fvf) + fvf_sizeof_color(fvf);
	uvs.stride = stride;
}

// A colour from 0 - 1 components.
static U32 ColorARGB(float r, float g, float b, float a)
{
	return D3DCOLOR_ARGB(static_cast<int>(a * 255.0f), static_cast<int>(r * 255.0f), static_cast<int>(g * 255.0f),
		static_cast<int>(b * 255.0f));
}

// Triangles (a triangle list) written straight into a locked vertex buffer,
// each vertex in the current colour and texture coordinates (the render
// pipeline utility library's primitive builder, cut down to the triangle
// lists the billboard rocks use). The pipeline and the vertex buffer manager
// are held while it is in use.
struct VertexBatch
{
	explicit VertexBatch(U32 format) : format(format), pipeline(nullptr), buffers(nullptr)
	{
		reset();
	}

	~VertexBatch()
	{
		set_buffers(nullptr, nullptr);
	}

	VertexBatch(const VertexBatch&) = delete;
	VertexBatch& operator=(const VertexBatch&) = delete;

	// Emptied.
	void reset()
	{
		count = 0;
		color = 0xFFFFFFFF;
		u = 0.0f;
		v = 0.0f;
	}

	// The pipeline and the vertex buffer manager held (the old ones released).
	void set_buffers(IRenderPipeline* rp, IVertexBufferManager* vb)
	{
		if (pipeline)
		{
			pipeline->Release();
			pipeline = nullptr;
		}
		if (buffers)
		{
			buffers->Release();
			buffers = nullptr;
		}
		if (rp)
		{
			pipeline = rp;
			rp->AddRef();
		}
		if (vb)
		{
			buffers = vb;
			vb->AddRef();
		}
	}

	// Emptied, then the vertices of a triangle list locked and the streams
	// set over them; false if there are none to lock or the lock fails.
	bool begin(int vertices)
	{
		reset();
		if (vertices == 0)
		{
			return false;
		}
		if (buffers->acquire_vertex_buffer(static_cast<D3DFORMAT>(format), vertices, &acquired) != GR_OK)
		{
			return false;
		}
		SetStreams(positions, colors, uvs, acquired.lockptr, acquired.vertex_format);
		return true;
	}

	// The vertices let go and drawn.
	void end()
	{
		buffers->release_vertex_buffer(&acquired);
		if (count)
		{
			pipeline->draw_primitive_vb(D3DPT_TRIANGLELIST, acquired.vertex_buffer, acquired.lock_offset, count, 0);
		}
	}

	// The next vertices' texture coordinates.
	void texcoord(float s, float t)
	{
		u = s;
		v = t;
	}

	// The next vertices' colour.
	void set_color(float r, float g, float b, float a)
	{
		color = ColorARGB(r, g, b, a);
	}

	// A vertex at the position in the current colour and texture coordinates.
	void vertex(float x, float y, float z)
	{
		count++;
		positions.vector() = Vector(x, y, z);
		positions.next();
		colors.dword() = color;
		colors.next();
		uvs.floats()[0] = u;
		uvs.floats()[1] = v;
		uvs.next();
	}

	U32 format;						// the vertices' FVF
	IRenderPipeline* pipeline;
	IVertexBufferManager* buffers;
	VertexBufferAcquire acquired;	// the vertices locked
	int count;						// the vertices written
	float u;						// the next vertex's texture coordinates
	float v;
	U32 color;						// the next vertex's colour
	VertexStream positions;
	VertexStream colors;
	VertexStream uvs;
};

// The billboard rocks' triangles.
static VertexBatch rockBatch(D3DFVF_XYZ | D3DFVF_DIFFUSE | D3DFVF_TEX1);

// How far round to a cell's other side a sun still reaches.
static constexpr float LIGHT_WRAP = 0.75f;

// How far a billboard corner's normal leans along its axis, and how far round
// to its back a sun still reaches.
static constexpr float CORNER_LEAN = 1.0f;
static constexpr float CORNER_WRAP = 0.5f;

// A cell seen edge-on fades out between these cosines.
static constexpr float EDGE_FADE_OUT = 0.3f;
static constexpr float EDGE_FADE_IN = 0.5f;

// The view's half angle the near distances are worked out for.
static constexpr float VIEW_ANGLE = 35.0f * PI / 180.0f;

void GroupCell::update_fade(const Vector& camera, float nearOut, float nearIn, float farIn, float farOut)
{
	Vector delta = camera - position;
	float distance = delta.magnitude_squared();
	bool tooNear = false;
	if (distance > nearIn)
	{
		if (distance < farIn)
		{
			fade = 1.0f;
		}
		else if (distance > farOut)
		{
			fade = 0.0f;
		}
		else
		{
			fade = (farOut - distance) / (farOut - farIn);
		}
	}
	else if (distance < nearOut)
	{
		fade = 0.0f;
		tooNear = true;
	}
	else
	{
		fade = (distance - nearOut) / (nearIn - nearOut);
	}

	if (fade > 0.0f || tooNear)
	{
		Vector direction = delta * static_cast<float>(1.0 / sqrt(distance));
		float cosine = dot_product(direction, normal);
		facing = cosine > 0.0f;
		cosine = fabsf(cosine);
		if (cosine < EDGE_FADE_OUT)
		{
			fade = 0.0f;
		}
		else if (cosine < EDGE_FADE_IN)
		{
			fade = (cosine - EDGE_FADE_OUT) * fade * (1.0f / (EDGE_FADE_IN - EDGE_FADE_OUT));
		}
	}
}

//
// PieceGroup
//

PieceGroup::PieceGroup() : diffuse(1.0f, 1.0f, 1.0f), ambient(1.0f, 1.0f, 1.0f), colorShift(1.0f, 1.0f, 1.0f),
	color(0.0f, 0.0f, 0.0f)
{
	shape = nullptr;
	zone = nullptr;
	cells = nullptr;
	cellCount = 0;
	height = 1000.0f;
	fadeNearOut = 1500.0f;
	fadeNearIn = 2500.0f;
	fadeFarIn = 100000.0f;
	fadeFarOut = 130000.0f;
	offset = 0;
	offsetPercent = false;
	textureAspect = 1.0f;
	vertIncrease = 1;
	pieces = nullptr;
	count = 0;
	cullMode = 0;
	first = 0;
	nearFraction = 1.0f;
}

PieceGroup::~PieceGroup()
{
	delete[] cells;
	cells = nullptr;
	cellCount = 0;
	delete[] pieces;
	pieces = nullptr;
	count = 0;
}

void PieceGroup::load(INI_Reader& ini, ShapeMap& shapes)
{
	lit = false;
	unlitFrames = 0;
	ambientIntensity = 1.0f;
	count = 1;
	while (ini.read_value())
	{
		if (ini.is_value("shape"))
		{
			shape = shapes.find_shape(ini.get_value_string());
		}
		else if (ini.is_value("texture_aspect"))
		{
			textureAspect = static_cast<float>(ini.value_num(0) * 1.15);
		}
		else if (ini.is_value("height"))
		{
			height = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("offset_dist"))
		{
			offsetPercent = false;
			offset = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("offset_percent"))
		{
			offsetPercent = true;
			offset = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("color_shift"))
		{
			colorShift.x = static_cast<float>(ini.value_num(0));
			colorShift.y = static_cast<float>(ini.value_num(1));
			colorShift.z = static_cast<float>(ini.value_num(2));
		}
		else if (ini.is_value("fade"))
		{
			fadeNearOut = static_cast<float>(ini.value_num(0));
			fadeNearIn = static_cast<float>(ini.value_num(1));
			fadeFarIn = static_cast<float>(ini.value_num(2));
			fadeFarOut = static_cast<float>(ini.value_num(3));
		}
		else if (ini.is_value("vert_increase"))
		{
			vertIncrease = (std::max)(static_cast<int>(ini.value_num(0)), 1);
		}
		else if (ini.is_value("render_parts"))
		{
			count = (std::max)(static_cast<int>(ini.value_num(0)), 1);
		}
		else if (ini.is_value("cull_mode"))
		{
			cullMode = static_cast<int>(ini.value_num(0));
		}
		else if (ini.is_value("ambient_intensity"))
		{
			ambientIntensity = static_cast<float>(ini.value_num(0));
		}
	}
}

// The band made again: as many cells round the zone's ellipse (its size less
// the offset, or a share of it; a flat zone as wide as long) as its
// circumference holds of the texture's width times vert_increase, each in the
// zone's orientation about its position and its normal out from the band; the
// fade distances by the height, the cells' height half of it. Then the pieces
// - render_parts, at most half the cells - each its run of cells, its middle
// and the radius reaching its ends.
void PieceGroup::build()
{
	// As shipped: the old pieces are not deleted and the fade distances and
	// the height are scaled again when the band is built a second time.
	if (cells)
	{
		delete[] cells;
	}
	lit = false;
	unlitFrames = 0;

	Vector size = zone->get_size();
	if (size.z < 0.1f)
	{
		size.z = size.x;
	}
	cellCount = static_cast<int>((size.x + size.z) * PI / (textureAspect * height) + 0.5f) * vertIncrease;
	cells = new GroupCell[cellCount];
	fadeNearOut *= height;
	fadeNearIn *= height;
	fadeFarIn *= height;
	fadeFarOut *= height;
	height *= 0.5f;

	Vector radius = zone->get_size();
	const Matrix orientation = zone->get_orientation();
	const Vector position = zone->get_position();
	if (radius.z < 0.1f)
	{
		radius.z = radius.x;
	}
	if (offsetPercent)
	{
		radius = radius * offset;
	}
	else
	{
		radius = radius - Vector(offset, offset, offset);
	}

	for (int i = 0; i < cellCount; i++)
	{
		float angle = static_cast<float>(i) / cellCount * (2.0f * PI);
		Vector local(cosf(angle) * radius.x, 0.0f, sinf(angle) * radius.z);
		cells[i].position = orientation * local + position;
		cells[i].halfHeight = height;
	}

	// Each cell's normal: halfway between the outward normals of its two
	// sides.
	const Vector up(0.0f, 1.0f, 0.0f);
	for (int i = 0; i < cellCount; i++)
	{
		int prev = i - 1;
		if (prev < 0)
		{
			prev += cellCount;
		}
		int next = i + 1;
		if (next >= cellCount)
		{
			next -= cellCount;
		}
		Vector a = cross_product(up, cells[next].position - cells[i].position);
		a.normalize();
		Vector b = cross_product(up, cells[i].position - cells[prev].position);
		b.normalize();
		Vector normal = a + b;
		normal.normalize();
		cells[i].normal = normal;
	}

	if (count > cellCount * 0.5f)
	{
		count = static_cast<int>(cellCount * 0.5f);
	}
	pieces = new FieldPiece[count];
	float step = static_cast<float>(cellCount) / count;
	float t = 0.0f;
	int end = 0;
	for (int i = 0; i < count; i++)
	{
		t += step;
		pieces[i].start = end;
		end = static_cast<int>(t + 0.0001f);
		pieces[i].end = end;
	}

	for (int i = 0; i < count; i++)
	{
		int start = pieces[i].start;
		int last = pieces[i].end;
		int span = last - start;
		int mid = start - static_cast<int>(span * -0.5f);
		if (mid >= cellCount)
		{
			mid -= cellCount;
		}
		if (span % 2)
		{
			pieces[i].position = cells[mid].position;
		}
		else
		{
			Vector a = cells[mid].position;
			if (++mid >= cellCount)
			{
				mid -= cellCount;
			}
			pieces[i].position = (a + cells[mid].position) * 0.5f;
		}
		int j = start < cellCount ? start : start - cellCount;
		int k = last < cellCount ? last : last - cellCount;
		float r1 = (pieces[i].position - cells[j].position).magnitude();
		float r2 = (pieces[i].position - cells[k].position).magnitude();
		pieces[i].radius = (std::max)(r2, r1);
	}
}

// The cells' front and back colours from the lights near the field's zone:
// the system's ambient light and the group's colour, by the group's ambient
// colour and the ambient intensity, plus each of up to four suns (directional
// lights, by the group's diffuse colour) on the side it shines on - wrapped
// round by LIGHT_WRAP -, at most 1. Nothing while no light is near.
void PieceGroup::light_zone()
{
	struct Sun
	{
		Vector direction;
		Vector color;
	};

	const Vector position = zone->get_position();
	EngineLight* lights[16];
	int found = GameLight_Find(lights, 16, position, 100.0f, false);
	if (!found)
	{
		return;
	}

	const RGB& rgb = StarSys_GetAmbient();
	Vector light(rgb.r, rgb.g, rgb.b);
	light /= 255.0f;
	light += color;
	light = modulate(light, ambient);

	Sun suns[4];
	int n = 0;
	for (int i = 0; i < found && n < 4; i++)
	{
		if (lights[i]->type == EngineLight::DIRECTIONAL)
		{
			lights[i]->illuminate(position, suns[n].direction, light, suns[n].color);
			suns[n].direction.normalize();
			n++;
		}
	}
	light *= ambientIntensity;

	for (int c = 0; c < cellCount; c++)
	{
		Vector front = light;
		Vector back = light;
		for (int k = 0; k < n; k++)
		{
			float dot = dot_product(suns[k].direction, cells[c].normal);
			if (dot > -LIGHT_WRAP)
			{
				back += modulate(suns[k].color, diffuse) * ((LIGHT_WRAP + dot) / (LIGHT_WRAP + 1.0f));
			}
			dot = -dot;
			if (dot > -LIGHT_WRAP)
			{
				front += modulate(suns[k].color, diffuse) * ((dot + LIGHT_WRAP) / (LIGHT_WRAP + 1.0f));
			}
		}
		saturate(front);
		saturate(back);
		cells[c].frontColor = front;
		cells[c].backColor = back;
	}
	lit = true;
}

// Each frame: the cells lit from the second frame on (until it worked); the
// cells' fades for the camera's position, unless the group is faded out.
void PieceGroup::update(const Vector& camera)
{
	if (!lit && ++unlitFrames > 1)
	{
		light_zone();
	}
	if (nearFraction < 0.001)
	{
		return;
	}
	const float nearOut = fadeNearOut * fadeNearOut;
	const float nearIn = fadeNearIn * fadeNearIn;
	const float farIn = fadeFarIn * fadeFarIn;
	const float farOut = fadeFarOut * fadeFarOut;
	for (int i = 0; i < cellCount; i++)
	{
		cells[i].update_fade(camera, nearOut, nearIn, farIn, farOut);
	}
}

// A piece of the band (one out of range: the first) as triangles - each cell
// and the next one a quad as high as the band there, in their front or back
// colour faded by their fade (at most nearFraction); the cells turned away
// first, then those facing the camera (cull_mode 1 or 2 leaves one pass out
// and the other colour's cells unseen), the texture repeated every
// vert_increase cells.
void PieceGroup::draw_piece(const Vector& camera, int piece)
{
	if (!lit)
	{
		light_zone();
	}
	int i = piece - first;
	if (i >= count || i < 0)
	{
		i = 0;
	}
	if (nearFraction < 0.01f)
	{
		return;
	}

	const float step = 1.0f / vertIncrease;
	if (shape)
	{
		glBindTexture(shape->get_rp_handle(0));
	}
	int row = 0;
	int next = 1;
	const int end = pieces[i].end;
	glBegin(GL_TRIANGLES);
	for (int side = 0; side < 2; side++)
	{
		if (side + 1 == cullMode)
		{
			continue;
		}
		for (int j = pieces[i].start; j < end; j++, row++, next++)
		{
			if (next > vertIncrease)
			{
				row -= vertIncrease;
				next -= vertIncrease;
			}
			int k = j + 1;
			if (k >= cellCount)
			{
				k -= cellCount;
			}
			const GroupCell& a = cells[j];
			const GroupCell& b = cells[k];
			// The first pass draws the quads not wholly facing the camera,
			// the second those that are.
			const bool bothFacing = a.facing && b.facing;
			if (side == 0 ? bothFacing : !bothFacing)
			{
				continue;
			}

			float fadeA = a.fade;
			float fadeB = b.fade;
			Vector colorA;
			if (a.facing)
			{
				if (cullMode == 2)
				{
					fadeA = 0.0f;
				}
				colorA = a.frontColor;
			}
			else
			{
				if (cullMode == 1)
				{
					fadeA = 0.0f;
				}
				colorA = a.backColor;
			}
			Vector colorB;
			if (b.facing)
			{
				if (cullMode == 2)
				{
					fadeB = 0.0f;
				}
				colorB = b.frontColor;
			}
			else
			{
				if (cullMode == 1)
				{
					fadeB = 0.0f;
				}
				colorB = b.backColor;
			}
			if (fadeA < 0.01f && fadeB < 0.01f)
			{
				continue;
			}
			fadeA = (std::min)(fadeA, nearFraction);
			fadeB = (std::min)(fadeB, nearFraction);

			const float v0 = row * step;
			const float v1 = next * step;
			const float h = a.halfHeight;
			const Vector a0(a.position.x, a.position.y - h, a.position.z);
			const Vector a1(a.position.x, a.position.y + h, a.position.z);
			const Vector b0(b.position.x, b.position.y - h, b.position.z);
			const Vector b1(b.position.x, b.position.y + h, b.position.z);
			glColor4f(colorA.x, colorA.y, colorA.z, fadeA);
			glTexCoord2f(v0, 1.0f);
			glVertex3fv(a1);
			glTexCoord2f(v0, 0.0f);
			glVertex3fv(a0);
			glColor4f(colorB.x, colorB.y, colorB.z, fadeB);
			glTexCoord2f(v1, 0.0f);
			glVertex3fv(b0);
			glTexCoord2f(v1, 0.0f);
			glVertex3fv(b0);
			glTexCoord2f(v1, 1.0f);
			glVertex3fv(b1);
			glColor4f(colorA.x, colorA.y, colorA.z, fadeA);
			glTexCoord2f(v0, 1.0f);
			glVertex3fv(a1);
		}
	}
	glEnd();
}

// Where a piece of the group is (one before the first: the first).
Vector PieceGroup::get_piece_pos(int piece)
{
	int i = piece - first;
	if (i < 0)
	{
		i = 0;
	}
	return pieces[i].position;
}

float PieceGroup::get_piece_radius(int piece)
{
	int i = piece - first;
	if (i < 0)
	{
		i = 0;
	}
	return pieces[i].radius;
}

void PieceGroup::set_lighting(const Vector& diffuse, const Vector& ambient)
{
	this->diffuse = modulate(colorShift, diffuse);
	this->ambient = modulate(colorShift, ambient);
	saturate(this->diffuse);
	saturate(this->ambient);
}

void PieceGroup::set_color(const Vector& color)
{
	this->color = color;
}

//
// AsteroidBillboards
//

// True or false at random.
static bool RandomBool()
{
	return rand() * (1.0f / 32768) > 0.5f;
}

void AsteroidBillboards::load(INI_Reader& ini, ShapeMap& shapes)
{
	fadePercent = 0.3f;
	loaded = true;
	while (ini.read_value())
	{
		if (ini.is_value("shape"))
		{
			shape = shapes.find_shape(ini.get_value_string());
		}
		else if (ini.is_value("count"))
		{
			count = static_cast<int>(ini.value_num(0));
		}
		else if (ini.is_value("size"))
		{
			minSize = static_cast<float>(ini.value_num(0));
			maxSize = static_cast<float>(ini.value_num(1));
			if (maxSize < minSize)
			{
				std::swap(minSize, maxSize);
			}
		}
		else if (ini.is_value("start_dist"))
		{
			startDist = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("fade_dist_percent"))
		{
			fadePercent = std::clamp(static_cast<float>(ini.value_num(0)), 0.0f, 1.0f);
		}
		else if (ini.is_value("ambient_intensity"))
		{
			ambientIntensity = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("color_shift"))
		{
			colorShift = ini.get_vector();
		}
	}
}

// The rocks made again - count by the density, each a random size, random
// flips and its share - and from the start distance the distances of the
// sphere they lie in (seen at VIEW_ANGLE); a shape that is not a texture is
// dropped.
void AsteroidBillboards::build()
{
	if (rocks)
	{
		delete[] rocks;
	}
	if (!loaded)
	{
		return;
	}
	rockCount = static_cast<int>(count * density);
	if (rockCount <= 0)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
			"Billboard rock count is not > 0  If we have no rocks to draw, this instance should not exist");
		rocks = nullptr;
		rockCount = 0;
		return;
	}
	rocks = new BillboardRock[rockCount];
	const float sizeRange = maxSize - minSize;
	const float share = static_cast<float>(1.0 / rockCount);
	for (int i = 0; i < rockCount; i++)
	{
		rocks[i].position.set(0.0f, 0.0f, 0.0f);
		rocks[i].size = (rand() * sizeRange / 32768.0f + minSize) * 0.5f;
		rocks[i].alpha = 1.0f;
		rocks[i].shown = true;
		for (bool& flip : rocks[i].flips)
		{
			flip = RandomBool();
		}
		rocks[i].share = i * share;
	}
	if (startDist > 0.0f)
	{
		const float distance = distanceScale * startDist;
		const double t = tan(VIEW_ANGLE);
		sphereRadius = static_cast<float>(distance * t / (1.0 - t));
		sphereDistance = sphereRadius + distance;
		fadeDistance = sphereRadius * fadePercent;
	}
	if (shape && DALib::Pipeline->is_texture(shape->get_rp_handle(0)) != GR_OK)
	{
		shape = nullptr;
	}
}

// The position within reach of the zone: (sphereDistance + sphereRadius) * 1.25
// beyond its edge.
bool AsteroidBillboards::in_range(const Vector& position)
{
	if (!zone)
	{
		return true;
	}
	const float reach = (sphereDistance + sphereRadius) * 1.25f;
	Vector offset = position - zone->get_position();
	const float radius = zone->get_radius() + reach;
	float distance = offset.magnitude_squared();
	if (distance > radius * radius)
	{
		return false;
	}
	distance = sqrtf(distance);
	offset *= 1.0f / distance;
	return distance - zone->get_edge_distance(offset) <= reach;
}

// How much of a sun's colour reaches a corner: how far the normal - leaned
// along the corner's axis - faces it, wrapped round by CORNER_WRAP.
static float CornerLight(const Vector& normal, const Vector& axis, const Vector& direction)
{
	Vector n = normal + axis * CORNER_LEAN;
	n.normalize();
	const float dot = dot_product(n, direction);
	if (dot < -CORNER_WRAP)
	{
		return 0.0f;
	}
	return (dot + CORNER_WRAP) / (CORNER_WRAP + 1.0f);
}

// The rocks' colours at their centre and either side along their two axes
// from the lights near the position: the system's ambient by the ambient
// intensity, the ambient colour and the colour shift, then for each sun (at
// most maxSuns) its ambient and its colour by the diffuse colour by how far
// each point faces it - at most 1.
void AsteroidBillboards::light_corners(const Vector& position, const Vector& normal, const Vector& axisB,
	const Vector& axisA, Vector& center, Vector& colorA, Vector& colorNegA, Vector& colorB, Vector& colorNegB)
{
	EngineLight* lights[16];
	const int found = GameLight_Find(lights, 16, position, 100.0f, false);
	U8 rgb[3];
	EngineLight::get_ambient(rgb);
	colorA.set(rgb[0], rgb[1], rgb[2]);
	colorA *= ambientIntensity / 255.0f;
	colorA = modulate(colorA, ambient);
	colorA = modulate(colorA, colorShift);
	center = colorNegA = colorB = colorNegB = colorA;

	int n = 0;
	for (int i = 0; i < found && n < maxSuns; i++)
	{
		EngineLight* sun = lights[i];
		if (sun->type != EngineLight::DIRECTIONAL)
		{
			continue;
		}
		Vector direction;
		Vector color;
		Vector light(0.0f, 0.0f, 0.0f);
		sun->illuminate(position, direction, light, color);
		color = modulate(color, diffuse);
		colorA += light;
		colorA += color * CornerLight(normal, axisA, direction);
		colorNegA += light;
		colorNegA += color * CornerLight(normal, -axisA, direction);
		colorB += light;
		colorB += color * CornerLight(normal, axisB, direction);
		colorNegB += light;
		colorNegB += color * CornerLight(normal, -axisB, direction);
		center += light;
		center += color * CornerLight(normal, Vector(0.0f, 0.0f, 0.0f), direction);
		n++;
	}
	saturate(colorA);
	saturate(colorNegA);
	saturate(colorB);
	saturate(colorNegB);
	saturate(center);
}

// The rocks round the point sphereDistance ahead of the camera: those out of reach
// (sphereRadius, and 10 more) placed again on the sphere's edge - all of them
// inside it when the view cuts -, none where the zone holds nothing or an
// exclusion zone keeps them out (or they are beyond its share). Each fades in
// with its distance and, nearer than maximum, out to minimum; the whole ones
// are drawn first (alpha reference 0x80), the fading ones after (5, no z
// writes). Their two axes: across the view and upAxis (kept upright to the
// view); lit at their corners with the lighting option.
void AsteroidBillboards::draw(ICamera* camera, Exclusion::AsteroidExclusionZoneMgr* exclusions, int excludeType)
{
	const Vector position = camera->get_position();
	const Vector forward = -camera->get_orientation().get_k();
	const Vector center = position + forward * sphereDistance;
	Vector right = cross_product(forward, upAxis);
	right.fast_normalize();
	upAxis = cross_product(right, forward);
	upAxis.fast_normalize();

	Vector colorA;
	Vector colorNegA;
	Vector colorB;
	Vector colorNegB;
	Vector centerColor;
	if (GetConfigOption(CONFIG_LIGHTING))
	{
		light_corners(position, forward, upAxis, right, centerColor, colorA, colorNegA, colorB, colorNegB);
	}
	else
	{
		colorA = colorNegA = colorB = colorNegB = centerColor = diffuse;
	}

	// The colour of a rock's outer corners: the one its first two flips pick.
	auto cornerColor = [&](const BillboardRock& rock) -> const Vector&
	{
		int corner = rock.flips[0] + rock.flips[1] * 2;
		switch (corner)
		{
		case 1:
			return colorNegA;
		case 2:
			return colorB;
		case 3:
			return colorNegB;
		default:
			return colorA;
		}
	};

	if (!shape)
	{
		return;
	}

	const double reach = sphereRadius * sphereRadius;
	const bool cut = static_cast<EngineCamera*>(camera)->cut;
	const double fadeSquared = static_cast<double>(fadeDistance) * fadeDistance;
	const double fade = 1.0 / fadeSquared;
	const double inner = reach - fadeSquared;

	IRenderPipeline* rp = DALib::Pipeline;
	rp->set_modelview(camera->get_inverse_transform());
	rp->set_render_state(D3DRS_CULLMODE, D3DCULL_NONE);
	U32 alphaRef = 0;
	rp->get_render_state(D3DRS_ALPHAREF, &alphaRef);
	rp->set_render_state(D3DRS_ALPHAREF, 0x80);
	rp->set_texture_stage_texture(0, shape->get_rp_handle(0));
	rp->set_texture_stage_state(0, D3DTSS_TEXCOORDINDEX, 0);
	set_texture_stage_states(rp, 0, modulate_stage_states);
	set_texture_stage_states(rp, 1, disabled_stage_states);
	set_render_states(rp, vertex_color_states);
	set_render_states(rp, unlit_opaque_states);

	// A rock placed again: dropped where the zone holds nothing or an
	// exclusion zone keeps it out; beyond the exclusion zone's share (or
	// fieldShare) it is not shown. False: dropped.
	auto place = [&](BillboardRock& rock) -> bool
	{
		if (zone && zone->get_immersion(rock.position) == 0.0f)
		{
			rock.shown = false;
			return false;
		}
		if (exclusions)
		{
			float share = -1.0f;
			if (exclusions->is_excluded(rock.position, static_cast<Exclusion::ExcludeObjectType>(excludeType), &share))
			{
				rock.shown = false;
				return false;
			}
			if (rock.share > (share > 0.0f ? share : fieldShare))
			{
				rock.shown = false;
			}
		}
		return true;
	};

	int fading = 0;
	rockBatch.set_buffers(rp, DALib::VertexBuffer);
	if (rockBatch.begin(rockCount * 3))
	{
		for (int i = 0; i < rockCount; i++)
		{
			BillboardRock& rock = rocks[i];
			double distance;
			if (cut)
			{
				rock.position = center + random_inside_sphere(sphereRadius);
				rock.shown = true;
				if (!place(rock))
				{
					continue;
				}
				distance = (rock.position - center).magnitude_squared();
			}
			else
			{
				distance = (rock.position - center).magnitude_squared();
				if (distance > reach + 10.0)
				{
					rock.shown = true;
					rock.position = center + random_on_unit_sphere() * sphereRadius;
					rock.alpha = 0.0f;
					place(rock);
					continue;
				}
			}

			if (!rock.shown)
			{
				continue;
			}
			const float depth = dot_product(forward, rock.position - position);
			if (depth > sphereDistance)
			{
				// Behind the centre the fade's edge narrows towards the back.
				const float scale = (std::min)(1.0f - (sphereRadius - (depth - sphereDistance)) / sphereRadius, 1.0f);
				float edge = ((1.0f - fadePercent) * scale * 0.5f + fadePercent) * sphereRadius;
				edge = edge * edge;
				if (distance > reach - edge)
				{
					rock.alpha = static_cast<float>((reach - distance) / edge);
				}
				else
				{
					rock.alpha = 1.0f;
				}
			}
			else if (distance > inner)
			{
				rock.alpha = static_cast<float>((reach - distance) * fade);
			}
			else
			{
				rock.alpha = 1.0f;
			}

			if (rock.alpha < 0.02f)
			{
				continue;
			}
			if (depth < maximum)
			{
				if (depth < minimum)
				{
					rock.alpha = 0.0f;
				}
				else
				{
					rock.alpha *= (depth - minimum) / (maximum - minimum);
				}
			}
			if (rock.alpha < 1.0f)
			{
				fading++;
				continue;
			}
			draw_rock(&rock, right, upAxis, cornerColor(rock), centerColor);
		}
		rockBatch.end();

		if (fading > 0)
		{
			rp->set_render_state(D3DRS_ZWRITEENABLE, FALSE);
			rp->set_render_state(D3DRS_ALPHAREF, 5);
			set_render_states(rp, unlit_translucent_states);
			if (rockBatch.begin(fading * 3))
			{
				int drawn = 0;
				for (int i = 0; i < rockCount; i++)
				{
					BillboardRock& rock = rocks[i];
					if (!rock.shown || rock.alpha >= 1.0f || rock.alpha <= 0.02f)
					{
						continue;
					}
					if (++drawn > fading)
					{
						(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
							"asteroid billboard render count mistake");
					}
					else
					{
						draw_rock(&rock, right, upAxis, cornerColor(rock), centerColor);
					}
				}
				rockBatch.end();
			}
		}
	}

	rockBatch.set_buffers(nullptr, nullptr);
	rp->set_render_state(D3DRS_ZWRITEENABLE, TRUE);
	rp->set_render_state(D3DRS_CULLMODE, D3DCULL_CW);
	rp->set_render_state(D3DRS_ALPHAREF, alphaRef);
	rp->set_render_state(D3DRS_ALPHABLENDENABLE, FALSE);
	set_render_states(rp, no_vertex_color_states);
	set_render_states(rp, lit_opaque_states);
}

// A rock's triangle - two corners either side of it along one axis, the third
// out along the other (the axes swapped, the second turned over, by its flips)
// - textured from the corner its first two flips pick and the centre.
void AsteroidBillboards::draw_rock(BillboardRock* rock, const Vector& right, const Vector& up, const Vector& color,
	const Vector& centerColor)
{
	const Vector a = rock->size * 2.0f * right;
	const Vector b = rock->size * 2.0f * up;
	rockBatch.set_color(color.x, color.y, color.z, rock->alpha);

	float u0;
	float v0;
	float u1;
	float v1;
	switch (rock->flips[0] + rock->flips[1] * 2)
	{
	case 0:
		u0 = 0.0f;
		v0 = 0.0f;
		u1 = 1.0f;
		v1 = 0.0f;
		break;
	case 1:
		u0 = 1.0f;
		v0 = 0.0f;
		u1 = 1.0f;
		v1 = 1.0f;
		break;
	case 2:
		u0 = 1.0f;
		v0 = 1.0f;
		u1 = 0.0f;
		v1 = 1.0f;
		break;
	default:
		u0 = 0.0f;
		v0 = 1.0f;
		u1 = 0.0f;
		v1 = 0.0f;
		break;
	}

	Vector side = rock->flips[2] ? a : b;
	Vector out = rock->flips[2] ? b : a;
	if (rock->flips[3])
	{
		out *= -1.0f;
	}

	const Vector p0 = rock->position - side;
	const Vector p1 = rock->position + side;
	const Vector p2 = rock->position + out;
	rockBatch.texcoord(u0, v0);
	rockBatch.vertex(p0.x, p0.y, p0.z);
	rockBatch.texcoord(u1, v1);
	rockBatch.vertex(p1.x, p1.y, p1.z);
	rockBatch.set_color(centerColor.x, centerColor.y, centerColor.z, rock->alpha);
	rockBatch.texcoord(0.5f, 0.5f);
	rockBatch.vertex(p2.x, p2.y, p2.z);
}

// The larger of the two and the smaller.
void AsteroidBillboards::set_range(float a, float b)
{
	maximum = (std::max)(a, b);
	minimum = (std::min)(a, b);
}

void AsteroidBillboards::set_lighting(const Vector& diffuse, const Vector& ambient)
{
	this->diffuse = modulate(colorShift, diffuse);
	this->ambient = ambient;
	saturate(this->diffuse);
	saturate(this->ambient);
}

// The rocks made again for the intensity.
void AsteroidBillboards::set_intensity(float intensity)
{
	density = (1.0f - intensity) * 0.25f + intensity;
	const float scale = intensity * intensity;
	distanceScale = (1.0f - scale) * 0.75f + scale;
	build();
}

//
// RingClouds
//

void CloudPuff::init(const Vector& position, float radius, const Vector& colorA, const Vector& colorB,
	const float* weights, int shapeCount)
{
	this->position = position;
	size = RandRange(0.8f, 1.2f) * radius;
	color = colorA + (colorB - colorA) * (rand() * (1.0f / 32768));
	shape = rand() * shapeCount / 32768;
	const float pick = static_cast<float>(frand());
	float sum = 0.0f;
	for (int i = 0; i < shapeCount; i++)
	{
		sum += weights[i];
		if (pick < sum)
		{
			shape = i;
			break;
		}
	}
	depth = 0;
	flashTime = -1.0f;
}

RingClouds::RingClouds()
{
	puffs = nullptr;
	puffCount = 0;
	density = 1.0f;
	count = 0;
	radiusScale = 1.0f;
	center = Vector(0.0f, 0.0f, 0.0f);
	owner = nullptr;
	loaded = false;
	disableBatcher = 0;
}

RingClouds::~RingClouds()
{
	unload();
}

// The [Clouds] block: the old puffs let go, the defaults, the keys; then the
// shapes' weights made a sum of 1, the puffs made, and edgeDistance from the near
// fade distance seen at VIEW_ANGLE (at least 0).
void RingClouds::load(INI_Reader& ini, ShapeMap& shapes)
{
	unload();
	zwriteClouds = 0;
	noCloudBlend = 0;
	disableLightningFlash = 0;
	disableLightningBolts = 0;
	disableClouds = 0;
	upAxis.set(1.0f, 1.0f, 0.0f);
	upAxis.normalize();

	lightningSize = 1.0f;
	lightningIntensity = 1.0f;
	puffRadius = 50.0f;
	puffMaxAlpha = 0.75f;
	lightningDuration = 0.0f;
	puffDrift = 0.0f;
	maxDistance = 1500.0f;
	lightRange = 0.0f;
	shapeCount = 0;
	for (float& weight : weights)
	{
		weight = 1.0f;
	}
	nearFade[0] = 50.0f;
	nearFade[1] = 100.0f;
	fadeFull = 0.1f;
	fadeCount = 0.3f;
	fadeSpawn = 0.3f;
	unknownF0 = 0;

	int colorCount = 0;
	while (ini.read_value())
	{
		if (ini.is_value("puff_count"))
		{
			puffCount = static_cast<int>(ini.value_num(0));
		}
		else if (ini.is_value("puff_radius"))
		{
			puffRadius = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("puff_colora") || ini.is_value("puff_colorb"))
		{
			// The first colour given is both; a second one replaces the
			// second.
			if (colorCount < 2)
			{
				colors[colorCount] = ini.get_vector() / 255.0f;
				if (colorCount == 0)
				{
					colors[1] = colors[0];
				}
				colorCount++;
			}
		}
		else if (ini.is_value("puff_shape"))
		{
			if (shapeCount < 8)
			{
				Shape* shape = shapes.find_shape(ini.get_value_string());
				if (!shape)
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Texture Shape (%s) not found for [Clouds] in file (%s)",
						__FILE__, __LINE__, ini.get_value_string(), ini.get_name());
				}
				puffShapes[shapeCount] = shape;
				shapeCount++;
			}
		}
		else if (ini.is_value("puff_weights"))
		{
			for (int i = 0; i < shapeCount; i++)
			{
				weights[i] = static_cast<float>(ini.value_num(i));
			}
		}
		else if (ini.is_value("puff_opacity"))
		{
			// Read, not used.
		}
		else if (ini.is_value("puff_max_alpha"))
		{
			puffMaxAlpha = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("puff_drift"))
		{
			puffDrift = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("lightning_shape"))
		{
			for (int i = 0; i < 4; i++)
			{
				lightningShapes[i] = shapes.find_shape(ini.get_value_string(i));
			}
		}
		else if (ini.is_value("lightning_color"))
		{
			lightningColor = ini.get_vector() / 255.0f;
		}
		else if (ini.is_value("lightning_gap"))
		{
			lightningGap = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("lightning_duration"))
		{
			lightningDuration = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("lightning_size"))
		{
			lightningSize = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("llight_range"))
		{
			lightRange = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("llight_color"))
		{
			lightColor = ini.get_vector() / 255.0f;
		}
		else if (ini.is_value("lightning_intensity"))
		{
			lightningIntensity = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("max_distance"))
		{
			maxDistance = static_cast<float>(ini.value_num(0));
		}
		else if (ini.is_value("near_fade_distance"))
		{
			nearFade[0] = static_cast<float>(ini.value_num(0));
			nearFade[1] = static_cast<float>(ini.value_num(1));
			if (nearFade[1] < nearFade[0])
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
					"near_fade_distances are flipped");
				std::swap(nearFade[0], nearFade[1]);
			}
		}
		else if (ini.is_value("no_cloud_blend"))
		{
			noCloudBlend = static_cast<int>(ini.value_num(0));
		}
		else if (ini.is_value("zwrite_clouds"))
		{
			zwriteClouds = static_cast<int>(ini.value_num(0));
		}
		else if (ini.is_value("disable_clouds"))
		{
			disableClouds = static_cast<int>(ini.value_num(0));
		}
		else if (ini.is_value("disable_wisps"))
		{
			disableWisps = static_cast<int>(ini.value_num(0));
		}
		else if (ini.is_value("disable_lightning_flash"))
		{
			disableLightningFlash = static_cast<int>(ini.value_num(0));
		}
		else if (ini.is_value("disable_lightning_bolts"))
		{
			disableLightningBolts = static_cast<int>(ini.value_num(0));
		}
		else if (ini.is_value("disable_batcher"))
		{
			disableBatcher = static_cast<int>(ini.value_num(0));
		}
	}
	loaded = true;

	float sum = 0.0f;
	for (int i = 0; i < shapeCount; i++)
	{
		sum += weights[i];
	}
	for (int i = 0; i < shapeCount; i++)
	{
		weights[i] *= 1.0f / sum;
	}
	count = puffCount;
	showCount = puffCount;
	spread = maxDistance * 0.5f + puffRadius;
	build();

	if (nearFade[0] > 0.0f)
	{
		const double t = tan(VIEW_ANGLE);
		const float farthest = static_cast<float>(spread * 0.8f / t - nearFade[0]);
		const float reach = static_cast<float>(t * nearFade[0] + puffRadius * 1.2f) * 1.25f;
		float distance;
		if (reach > spread)
		{
			distance = farthest;
		}
		else
		{
			distance = sqrtf(spread * spread - reach * reach);
		}
		distance = (std::min)(distance, farthest);
		edgeDistance = (std::max)(distance + nearFade[0] - spread, 0.0f);
	}
	else
	{
		edgeDistance = 0.0f;
	}
}

// The puffs made again (when loaded) - puffCount by the density, scattered
// within the spread, each with its size, colour and shape, its drift and
// (with lightning) a random wait for it.
void RingClouds::build()
{
	if (!loaded)
	{
		return;
	}
	if (puffs)
	{
		release_puffs();
	}
	count = static_cast<int>(puffCount * density + 0.5f);
	puffs = new CloudPuff*[count];
	for (int i = 0; i < count; i++)
	{
		CloudPuff* puff = new CloudPuff;
		puffs[i] = puff;
		puff->init(random_inside_sphere(spread), puffRadius * radiusScale, colors[0], colors[1], weights, shapeCount);
		puff->drift = random_inside_sphere(puffDrift);
		if (lightningDuration > 0.0f)
		{
			puff->flashTime = static_cast<float>((-0.8f - frand() * 0.7f) * lightningGap);
		}
		else
		{
			puff->flashTime = -1.0f;
		}
		puff->placed = true;
	}
}

void RingClouds::release_puffs()
{
	for (int i = 0; i < count; i++)
	{
		delete puffs[i];
		puffs[i] = nullptr;
	}
	delete[] puffs;
	puffs = nullptr;
}

// Each frame, loaded: as many puffs to show as the fog amount allows
// (fadeFull: in full), the centre centerDistance ahead of the camera; placed puffs
// gone too far from it let go, the puffs sorted by their depth (the farthest
// first), free ones placed again within the spread of the centre (shown where
// the fog is thick enough or the owner shows there; hidden deep in an
// exclusion zone); a shown puff's lightning ages (past lightningDuration it waits a
// random time again; when the wait is over it comes with a random up across
// the view) and the puff drifts.
void RingClouds::update(ICamera* camera, float dt, float fogAmount, Exclusion::NebulaExclusionZoneMgr* exclusions)
{
	if (!loaded)
	{
		return;
	}

	showCount = std::clamp(static_cast<int>(fogAmount / fadeCount * count), 0, count);

	if (fogAmount > fadeFull)
	{
		fogFade = 1.0f;
	}
	else if (fogAmount <= 0.0f)
	{
		fogFade = 0.0f;
	}
	else
	{
		fogFade = fogAmount / fadeFull;
	}

	centerDistance = edgeDistance + spread;
	const float limit = spread * spread * 1.02f;
	const Transform view(camera->get_orientation(), camera->get_position());
	center = view.rotate_translate(Vector(0.0f, 0.0f, -centerDistance));

	int shown = 0;
	for (int i = 0; i < count; i++)
	{
		CloudPuff* puff = puffs[i];
		if (fogFade <= 0.0f)
		{
			puff->placed = false;
			puff->hidden = true;
		}
		if (puff->placed)
		{
			if ((center - puff->position).magnitude_squared() > limit)
			{
				puff->placed = false;
				puff->hidden = true;
			}
			else
			{
				shown++;
			}
		}
	}

	// Sorted by depth, the farthest first (a stable bubble sort: the puffs
	// stay mostly in order from frame to frame).
	int swaps;
	do
	{
		swaps = 0;
		for (int i = 1; i < count; i++)
		{
			if (puffs[i - 1]->depth < puffs[i]->depth)
			{
				std::swap(puffs[i - 1], puffs[i]);
				swaps++;
			}
		}
	}
	while (swaps > 0);

	float nearest = lightRange * lightRange;
	for (int i = 0; i < count; i++)
	{
		CloudPuff* puff = puffs[i];
		if (!puff->placed && shown < showCount)
		{
			puff->position = spread * random_on_unit_sphere() + center;
			puff->drift = random_inside_sphere(puffDrift);
			if (fogAmount >= fadeSpawn || (owner && owner->get_immersion(puff->position) > 0.0))
			{
				shown++;
				puff->placed = true;
				puff->hidden = false;
				if (exclusions)
				{
					Exclusion::NebulaExclusionZone* zone;
					float immersion = -1.0f;
					if (exclusions->is_in_exclusion_zone(puff->position, &zone, &immersion, true) && immersion > 0.9f)
					{
						puff->hidden = true;
					}
				}
			}
		}

		if (!puff->placed || puff->hidden)
		{
			continue;
		}
		if (lightningDuration > 0.0f)
		{
			if (puff->flashTime >= 0.0f)
			{
				puff->flashTime += dt;
				// The nearest flash is worked out but not used.
				if (lightRange > 0.0f)
				{
					float distance = (puff->flashPosition - camera->get_position()).magnitude_squared();
					nearest = (std::min)(nearest, distance);
				}
				if (puff->flashTime > lightningDuration)
				{
					puff->flashTime = RandRange(-0.8f, -1.5f) * lightningGap;
				}
			}
			else if ((puff->flashTime += dt) >= 0.0f)
			{
				puff->flashPosition = puff->position;
				const Matrix look = LookMatrix(puff->flashPosition - camera->get_position());
				const float angle = static_cast<float>(frand() * (2.0f * PI));
				puff->flashUp = look * Vector(cosf(angle), sinf(angle), 0.0f);
				puff->flashUp.resize(5.0f);
				puff->flashRandom = static_cast<float>(frand());
			}
			if (puff->flashTime >= 0.0f)
			{
				const double scale = frand();
				puff->flash = static_cast<float>(frand() * scale);
			}
		}
		puff->position += dt * puff->drift;
	}
	shownCount = shown;
}

// (A camera cut) the first showCount puffs placed again round center -
// shown where the owner shows (hidden deep in an exclusion zone); the rest
// not placed.
void RingClouds::place_puffs(Exclusion::NebulaExclusionZoneMgr* exclusions)
{
	for (int i = 0; i < count; i++)
	{
		CloudPuff* puff = puffs[i];
		if (i >= showCount)
		{
			puff->placed = false;
			puff->hidden = true;
			continue;
		}
		puff->position = center + random_inside_sphere(spread);
		puff->drift = random_inside_sphere(puffDrift);
		if (owner && owner->get_immersion(puff->position) > 0.0)
		{
			puff->placed = true;
			puff->hidden = false;
			if (exclusions)
			{
				Exclusion::NebulaExclusionZone* zone;
				float immersion = -1.0f;
				if (exclusions->is_in_exclusion_zone(puff->position, &zone, &immersion, true) && immersion > 0.9f)
				{
					puff->hidden = true;
				}
			}
		}
		else
		{
			puff->placed = false;
			puff->hidden = true;
		}
	}
}

bool TextureHasAlpha(TextureRef* texture)
{
	if (texture->hasAlpha < 0)
	{
		PixelFormatID format;
		DALib::TextureLib->get_texture_format(texture->texture, 0, &format.pf);
		texture->hasAlpha = format.is_compressed() || format.has_alpha();
	}
	return texture->hasAlpha != 0;
}

// Loaded, with puffs shown (on a camera cut placed again first): the shown
// puffs as quads square to the view, of their size about their place in the
// view (upAxis kept square to the camera's z axis and seen in the view's
// plane: the quads' up), in their colour (their lightning's added while it
// flashes), faded by puffMaxAlpha times fogFade, near the camera from
// nearFade[0] to [1] and, beyond 0.8 of centerDistance, from 0.7 of the spread
// round the cloud's centre to the spread; nothing below 0.02. Additive
// (premultiplied) when the first shape's texture has no alpha, else alpha
// blended; no lighting, culling or z writes; the vertices locked at the
// first puff drawn, six a puff.
void RingClouds::draw(ICamera* camera, Exclusion::NebulaExclusionZoneMgr* exclusions)
{
	if (static_cast<EngineCamera*>(camera)->cut)
	{
		place_puffs(exclusions);
	}
	if (!loaded || !shownCount || !puffShapes[0])
	{
		return;
	}

	const Transform view(camera->get_orientation(), camera->get_position());
	const Vector forward = view.rotate(Vector(0.0f, 0.0f, 1.0f));
	const Vector side = cross_product(upAxis, forward);
	upAxis = cross_product(forward, side);
	upAxis.fast_normalize();

	const float fadeStart = centerDistance * 0.8f;
	const int vertexCount = count * 6;
	int vertices = 0;
	VertexStream positions;
	VertexStream colors;
	VertexStream uvs;
	VertexBufferAcquire acquired;
	bool locked = false;

	const bool alphaTexture = TextureHasAlpha(puffShapes[0]);

	IRenderPipeline* rp = DALib::Pipeline;
	set_render_states(rp, vertex_color_states);
	U32 lighting;
	rp->get_render_state(D3DRS_LIGHTING, &lighting);
	rp->set_render_state(D3DRS_LIGHTING, FALSE);
	U32 cullMode;
	rp->get_render_state(D3DRS_CULLMODE, &cullMode);
	rp->set_render_state(D3DRS_CULLMODE, D3DCULL_NONE);
	rp->set_render_state(D3DRS_ZENABLE, TRUE);
	rp->set_render_state(D3DRS_ZWRITEENABLE, FALSE);
	rp->set_render_state(D3DRS_ALPHABLENDENABLE, TRUE);
	glWorldTransform(nullptr, Transform());
	if (alphaTexture)
	{
		rp->set_render_state(D3DRS_SRCBLEND, D3DBLEND_SRCALPHA);
		rp->set_render_state(D3DRS_DESTBLEND, D3DBLEND_INVSRCALPHA);
	}
	else
	{
		rp->set_render_state(D3DRS_SRCBLEND, D3DBLEND_ONE);
		rp->set_render_state(D3DRS_DESTBLEND, D3DBLEND_INVSRCCOLOR);
	}
	rp->set_texture_stage_texture(0, puffShapes[0]->get_rp_handle(0));
	set_texture_stage_states(rp, 0, modulate_stage_states);
	set_texture_stage_states(rp, 1, disabled_stage_states);
	U32 alphaRef = 0;
	rp->get_render_state(D3DRS_ALPHAREF, &alphaRef);
	rp->set_render_state(D3DRS_ALPHAREF, 5);

	Vector up = view.inverse_rotate(upAxis);
	up.z = 0.0f;
	up.fast_normalize();
	Vector right = cross_product(up, Vector(0.0f, 0.0f, 1.0f));
	right.fast_normalize();

	const float outerSq = spread * spread;
	const float inner = spread * 0.7f;
	const float innerSq = inner * inner;
	const float fadeScale = 1.0f / (outerSq - innerSq);
	const float nearScale = 1.0f / (nearFade[1] - nearFade[0]);
	for (int i = 0; i < count; i++)
	{
		float alpha = puffMaxAlpha * fogFade;
		CloudPuff* puff = puffs[i];
		if (!puff->placed || puff->hidden)
		{
			continue;
		}

		const Vector position = view.inverse_rotate_translate(puff->position);
		puff->depth = -position.z;
		if (puff->depth <= nearFade[0])
		{
			continue;
		}
		if (puff->depth > fadeStart)
		{
			const float distance = (Vector(0.0f, 0.0f, -centerDistance) - position).magnitude_squared();
			if (distance > outerSq)
			{
				continue;
			}
			if (distance > innerSq)
			{
				alpha = (outerSq - distance) * alpha * fadeScale;
			}
		}
		if (alpha < 0.02)
		{
			continue;
		}

		float fade = alpha;
		if (puff->depth < nearFade[1])
		{
			fade = (puff->depth - nearFade[0]) * alpha * nearScale;
		}
		if (fade < 0.02)
		{
			continue;
		}

		Vector color = puff->color;
		if (!disableLightningFlash && lightningIntensity > 0.0f && puff->flashTime >= 0.0f)
		{
			color += lightningColor * puff->flash * lightningIntensity;
			saturate(color);
		}
		U32 diffuse;
		if (alphaTexture)
		{
			diffuse = ColorARGB(color.x, color.y, color.z, fade);
		}
		else
		{
			diffuse = ColorARGB(color.x * fade, color.y * fade, color.z * fade, 1.0f);
		}

		if (!locked)
		{
			if (DALib::VertexBuffer->acquire_vertex_buffer(static_cast<D3DFORMAT>(D3DFVF_XYZ | D3DFVF_DIFFUSE | D3DFVF_TEX1),
				vertexCount, &acquired) != GR_OK)
			{
				break;
			}
			locked = true;
			SetStreams(positions, colors, uvs, acquired.lockptr, acquired.vertex_format);
		}

		const Shape* shape = puffShapes[puff->shape];
		if (!shape)
		{
			continue;
		}

		const Vector u = up * puff->size;
		const Vector r = right * puff->size;
		const Vector corners[6] =
		{
			position - r - u,
			position + r - u,
			position + r + u,
			position + r + u,
			position - r + u,
			position - r - u
		};
		const float texcoords[6][2] =
		{
			{ shape->u0, shape->v0 },
			{ shape->u1, shape->v0 },
			{ shape->u1, shape->v1 },
			{ shape->u1, shape->v1 },
			{ shape->u0, shape->v1 },
			{ shape->u0, shape->v0 }
		};
		for (int c = 0; c < 6; c++)
		{
			uvs.floats()[0] = texcoords[c][0];
			uvs.floats()[1] = texcoords[c][1];
			uvs.next();
			positions.vector() = corners[c];
			positions.next();
			colors.dword() = diffuse;
			colors.next();
		}
		vertices += 6;
	}

	if (locked)
	{
		DALib::VertexBuffer->release_vertex_buffer(&acquired);
		rp->draw_primitive_vb(D3DPT_TRIANGLELIST, acquired.vertex_buffer, acquired.lock_offset, vertices, 0);
	}
	rp->set_render_state(D3DRS_ALPHAFUNC, D3DCMP_GREATER);
	rp->set_render_state(D3DRS_ALPHAREF, alphaRef);
	rp->set_render_state(D3DRS_LIGHTING, lighting);
	rp->set_render_state(D3DRS_CULLMODE, cullMode);
	set_render_states(rp, no_vertex_color_states);
	rp->set_render_state(D3DRS_ZWRITEENABLE, TRUE);
	rp->set_render_state(D3DRS_ALPHABLENDENABLE, FALSE);
}

// The puffs let go and made again for the intensity.
void RingClouds::set_intensity(float intensity)
{
	release_puffs();
	apply_intensity(intensity);
	build();
}

// The density from half to all of the puffs, their radius from 0.707 to 1.
void RingClouds::apply_intensity(float intensity)
{
	const float rest = 1.0f - intensity;
	density = rest * 0.5f + intensity;
	const float scale = 1.0f - rest * rest;
	radiusScale = (1.0f - scale) * 0.707f + scale;
}

//
// NebulaLightning
//

// Stopped, the [Lightning] block read (gap, color 0 - 255, size, duration),
// then started: the first flash -0.8 to -1.5 gaps away, the shapes cleared
// (the nebula sets them).
void NebulaLightning::load(INI_Reader& ini)
{
	stop();
	zone = nullptr;
	while (ini.read_value())
	{
		if (ini.is_value("gap"))
		{
			gap = ini.get_value_float(0);
		}
		else if (ini.is_value("color"))
		{
			Vector rgb;
			rgb.x = ini.get_value_float(0);
			rgb.y = ini.get_value_float(1);
			rgb.z = ini.get_value_float(2);
			color = rgb / 255.0f;
		}
		else if (ini.is_value("size"))
		{
			size = ini.get_value_float(0);
		}
		else if (ini.is_value("duration"))
		{
			duration = ini.get_value_float(0);
		}
	}
	unknown018 = 0.0f;
	for (Shape*& shape : shapes)
	{
		shape = nullptr;
	}
	timer = static_cast<float>((-0.8f - frand() * 0.7f) * gap);
	active = true;
}

void NebulaLightning::stop()
{
	active = false;
}

// A bolt as a quad facing the camera: about its centre, along it and across
// it (as wide as it is long), both reaching 1.15 times its half length,
// textured with its shape.
void NebulaLightning::draw_bolt(LightningBolt* bolt, const Vector& camera)
{
	Vector side = cross_product(bolt->end - bolt->start, camera - bolt->start);
	const Vector center = (bolt->start + bolt->end) * 0.5f;
	side.resize((center - bolt->start).magnitude());
	const Vector back = (bolt->start - center) * 1.15f;
	const Vector across = side * 1.15f;
	const Vector corners[4] = { center + back, center + across, center - back, center - across };
	const Shape* shape = bolt->shape;

	glTexCoord2f(shape->u0, shape->v0);
	glVertex3f(corners[0].x, corners[0].y, corners[0].z);
	glTexCoord2f(shape->u1, shape->v0);
	glVertex3f(corners[1].x, corners[1].y, corners[1].z);
	glTexCoord2f(shape->u1, shape->v1);
	glVertex3f(corners[2].x, corners[2].y, corners[2].z);
	glTexCoord2f(shape->u0, shape->v1);
	glVertex3f(corners[3].x, corners[3].y, corners[3].z);
}

// While active and flashing: its bolts drawn additively in its colour (a
// random part of it, by the intensity) - no culling, no depth writes.
void NebulaLightning::draw(ICamera* camera)
{
	if (!active || timer < 0.0f)
	{
		return;
	}
	glDisable(GL_CULL_FACE);
	glEnable(GL_BLEND);
	glBlendFunc(GL_ONE, GL_ONE);
	glDepthMask(0);
	Vector flicker = color * static_cast<float>(frand());
	flicker *= intensity;
	glCamera(camera);
	glBindTexture(shapes[0]->get_rp_handle(0));
	glColor3f(flicker.x, flicker.y, flicker.z);
	glBegin(GL_QUADS);
	for (int i = 0; i < 8; i++)
	{
		if (states[i] < 3)
		{
			draw_bolt(&bolts[i], camera->get_position());
		}
	}
	glEnd();
	glDepthMask(1);
	glDisable(GL_BLEND);
	glEnable(GL_CULL_FACE);
}
