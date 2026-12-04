#include <math.h>
#include <windows.h>

#include <list>

#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <Common/Universe.h>
#include <DALib/DALib.h>
#include <RendComp/ICamera.h>
#include <RP9/RenderPipeline.h>
#include <x86math/3dMath.h>

#include "PerfOptions.h"
#include "cmn/OpenGL.h"
#include "cmn/PrimitiveBuilder.h"
#include "cmn/RenderStates.h"
#include "cmn/ShapeDB.h"
#include "space/PlanetRing.h"
#include "space/SpaceTerrainRenderComp.h"
#include "space/StarSys.h"

/*
 * space/PlanetRing.cpp
 *
 * The planets' rings. A ring reads its file - the shapes of its
 * [TexturePanels] files, the band's look in [Exterior], the clouds of its
 * [Clouds] blocks - and builds the band around its zone: two vertices per
 * segment (the outer and the inner edge), cut into 8 pieces with their
 * bounding spheres. A piece is drawn as a triangle strip with the shape's
 * texture and the detail texture (dropped by the texture detail option below
 * 0.4, or when the device cannot draw both). How much the ring shows from a
 * position (its immersion, the camera's fade) is 1 inside the band and fades
 * out over the transition distance.
 */

namespace PlanetaryRings
{
	// A piece of the band: segments first - last (their vertices 2 * first ..
	// 2 * last + 1) and their bounding sphere.
	struct Piece
	{
		int first;
		int last;
		Vector center;
		float radius;
	};

	struct PlanetRing : public IPlanetRing
	{
		PlanetRing();
		~PlanetRing() override;

		float get_immersion(const Vector& position) const override;
		void load(const char* file, const char* zone) override;
		void unload() override;
		void update(ICamera* camera, float dt) override;
		void draw_piece(ICamera* camera, int piece) override;
		void draw_clouds(ICamera* camera) override;
		int get_piece_count() override;
		const Vector* get_piece_position(int piece) override;
		float get_piece_radius(int piece) override;
		float get_fade() override;
		const Universe::IZone* get_zone() override;
		float get_sphere(Vector& center) override;
		void set_intensity(float intensity) override;

		// The textures and their stages set (the detail texture on the
		// second); false: no shape.
		bool set_textures();

		ShapeMap shapes;				// the shapes of the [TexturePanels] files
		const Universe::IZone* zone;
		int numSegments;				// num_segments
		float thicknessEdge;			// thickness_edge
		float innerEdge;				// inner_edge
		float outerEdge;				// outer_edge
		float transitionDistance;		// transition_dist
		int vertexCount;				// 2 x numSegments
		Vector* vertices;
		int pieceCount;					// 8
		Piece* pieces;
		Vector color;					// color (0 - 255 in the file)
		float opacity;					// opacity
		Shape* shape;					// shape
		Shape* detailShape;				// detail_shape
		float detailTileV;				// detail_tile (the second texture coordinate's v)
		int detailTileU;				// detail_tile (u: every other segment)
		std::list<RingClouds*> clouds;	// the [Clouds] blocks
		float fade;						// the camera's (update)
		bool loaded;
	};
}

using namespace PlanetaryRings;

// The rings of the system.
static std::list<IPlanetRing*> planetRings;

// The pieces are drawn with it.
static MTPrimitiveBuilder builder;

// The texture detail option (found by its string id).
static const int TEXTURE_DETAIL_OPTION = 1624;

// A vertex index of the band, wrapped once around the ring.
static int WrapVertex(int index, int count)
{
	return index >= count ? index - count : index;
}

std::list<IPlanetRing*>& PlanetRing_GetRings()
{
	return planetRings;
}

void PlanetRing_DrawClouds(ICamera* camera)
{
	for (IPlanetRing* ring : planetRings)
	{
		ring->draw_clouds(camera);
	}
}

void PlanetRing_SetIntensity(float intensity)
{
	for (IPlanetRing* ring : planetRings)
	{
		ring->set_intensity(intensity);
	}
}

PlanetRing::PlanetRing()
{
	thicknessEdge = innerEdge = outerEdge = 0.1f;
	loaded = false;
	zone = nullptr;
	fade = 0.0f;
	vertexCount = 0;
	vertices = nullptr;
	pieceCount = 0;
	pieces = nullptr;
	numSegments = 32;
	transitionDistance = 150.0f;
	detailTileV = 10.0f;
	detailTileU = 2;
	color.set(1.0f, 1.0f, 1.0f);
	opacity = 1.0f;
	shape = nullptr;
	detailShape = nullptr;
}

PlanetRing::~PlanetRing()
{
	unload();
}

void PlanetRing::load(const char* file, const char* zoneName)
{
	if (loaded)
	{
		unload();
	}

	zone = Universe::get_zone(StarSys_GetSystem(), zoneName);

	thicknessEdge = innerEdge = outerEdge = 0.1f;
	opacity = 1.0f;
	shape = nullptr;
	detailShape = nullptr;
	numSegments = 32;
	transitionDistance = 150.0f;

	INI_Reader ini;
	char path[MAX_PATH];
	GetFileSysPath(path, file, DALib::Data);
	if (ini.open(path, false))
	{
		while (ini.read_header())
		{
			if (ini.is_header("TexturePanels"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("file"))
					{
						shapes.load(GetFullFilename(ini.get_value_string()), nullptr);
					}
				}
			}
			else if (ini.is_header("Exterior"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("color"))
					{
						color = ini.get_vector() / 255.0f;
					}
					else if (ini.is_value("shape"))
					{
						shape = shapes.find_shape(ini.get_value_string());
						if (!shape)
						{
							(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: shape \"%s\" not found for planet rings",
								__FILE__, __LINE__, ini.get_value_string());
						}
					}
					else if (ini.is_value("detail_shape"))
					{
						detailShape = shapes.find_shape(ini.get_value_string());
						if (!detailShape)
						{
							(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: shape \"%s\" not found for planet rings",
								__FILE__, __LINE__, ini.get_value_string());
						}
					}
					else if (ini.is_value("detail_tile"))
					{
						detailTileV = ini.get_value_float(0);
						detailTileU = static_cast<int>(ini.get_value_float(1));
					}
					else if (ini.is_value("opacity"))
					{
						opacity = ini.get_value_float(0);
					}
					else if (ini.is_value("thickness_edge"))
					{
						thicknessEdge = ini.get_value_float(0);
					}
					else if (ini.is_value("inner_edge"))
					{
						innerEdge = ini.get_value_float(0);
					}
					else if (ini.is_value("outer_edge"))
					{
						outerEdge = ini.get_value_float(0);
					}
					else if (ini.is_value("num_segments"))
					{
						numSegments = static_cast<int>(ini.get_value_float(0));
					}
					else if (ini.is_value("transition_dist"))
					{
						transitionDistance = ini.get_value_float(0);
					}
				}
			}
			else if (ini.is_header("Clouds"))
			{
				RingClouds* c = new RingClouds;
				c->load(ini, shapes);
				c->owner = this;
				c->fadeFull = 0.5f;
				c->fadeCount = 0.9f;
				c->fadeSpawn = 1.1f;
				clouds.push_back(c);
			}
		}
	}

	loaded = true;
	if (!zone)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, "planet ring must have zone");
		return;
	}

	// The size's x is the outer radius, y the inner one.
	const float outer = zone->get_size().x;
	const float inner = zone->get_size().y;
	const float step = 2.0 * PI / numSegments;
	float angle = 0.0f;

	vertexCount = numSegments * 2;
	vertices = new Vector[vertexCount];
	pieceCount = 8;
	pieces = new Piece[pieceCount];

	const Transform xform = zone->get_transform();
	for (int i = 0; i < numSegments; i++)
	{
		const float s = sinf(angle);
		const float c = cosf(angle);
		vertices[WrapVertex(2 * i, vertexCount)] = xform.rotate_translate(Vector(s * outer, 0.0f, c * outer));
		vertices[WrapVertex(2 * i + 1, vertexCount)] = xform.rotate_translate(Vector(s * inner, 0.0f, c * inner));
		angle += step;
	}

	// The segments shared out among the pieces; a piece's last segment is the
	// next one's first.
	const float span = static_cast<float>(numSegments) / pieceCount;
	float end = 0.0f;
	int first = 0;
	for (int j = 0; j < pieceCount; j++)
	{
		end += span;
		pieces[j].first = first;
		first = static_cast<int>(0.0001f + end);
		pieces[j].last = first;

		Vector lo;
		Vector hi;
		const int k0 = 2 * pieces[j].first;
		const int k1 = 2 * pieces[j].last + 1;
		for (int k = k0; k <= k1; k++)
		{
			const Vector& v = vertices[WrapVertex(k, vertexCount)];
			if (k == k0)
			{
				lo = hi = v;
			}
			if (v.x < lo.x)
			{
				lo.x = v.x;
			}
			else if (v.x > hi.x)
			{
				hi.x = v.x;
			}
			if (v.y < lo.y)
			{
				lo.y = v.y;
			}
			else if (v.y > hi.y)
			{
				hi.y = v.y;
			}
			if (v.z < lo.z)
			{
				lo.z = v.z;
			}
			else if (v.z > hi.z)
			{
				hi.z = v.z;
			}
		}

		const Vector center((hi.x + lo.x) * 0.5f, (hi.y + lo.y) * 0.5f, (hi.z + lo.z) * 0.5f);
		pieces[j].center = center;
		pieces[j].radius = (hi - center).magnitude();
	}

	PerfOptions::CallbackClass* detail = PerfOptions::FindCallback(TEXTURE_DETAIL_OPTION);
	if (detail && !(detail->applied >= 0.4f))
	{
		detailShape = nullptr;
	}

	if (shape && DALib::Pipeline->is_texture(shape->get_rp_handle(0)) != S_OK)
	{
		shape = nullptr;
	}
	if (detailShape && DALib::Pipeline->is_texture(detailShape->get_rp_handle(0)) != S_OK)
	{
		detailShape = nullptr;
	}

	// Without the detail texture if the device cannot draw both, without any
	// if it cannot draw the shape alone either.
	if (shape || detailShape)
	{
		set_textures();
		if (FAILED(DALib::Pipeline->verify_state()) && detailShape)
		{
			detailShape = nullptr;
			set_textures();
			if (FAILED(DALib::Pipeline->verify_state()))
			{
				shape = nullptr;
			}
		}
		if (!detailShape)
		{
			opacity *= 0.5f;
		}
	}
}

void PlanetRing::unload()
{
	if (loaded)
	{
		for (RingClouds* c : clouds)
		{
			delete c;
		}
		clouds.clear();

		delete[] vertices;
		delete[] pieces;
		shapes.unload();
		zone = nullptr;
		loaded = false;
	}
}

void PlanetRing::update(ICamera* camera, float dt)
{
	const Vector position = camera->get_position();
	fade = get_immersion(position);
	for (RingClouds* c : clouds)
	{
		c->update(camera, dt, fade, nullptr);
	}
}

bool PlanetRing::set_textures()
{
	if (detailShape && shape)
	{
		DALib::Pipeline->set_texture_stage_texture(0, shape->get_rp_handle(0));
		DALib::Pipeline->set_texture_stage_state(0, D3DTSS_TEXCOORDINDEX, 0);
		DALib::Pipeline->set_texture_stage_texture(1, detailShape->get_rp_handle(0));
		DALib::Pipeline->set_texture_stage_state(1, D3DTSS_TEXCOORDINDEX, 1);
		set_texture_stage_states(DALib::Pipeline, 0, modulate_stage_states);
		set_texture_stage_states(DALib::Pipeline, 1, modulate2x_stage_states);
		set_texture_stage_states(DALib::Pipeline, 2, disabled_stage_states);
		set_render_states(DALib::Pipeline, unlit_translucent_states);
		DALib::Pipeline->verify_state();
		return true;
	}

	if (shape)
	{
		DALib::Pipeline->set_texture_stage_texture(0, shape->get_rp_handle(0));
		DALib::Pipeline->set_texture_stage_state(0, D3DTSS_TEXCOORDINDEX, 0);
		set_texture_stage_states(DALib::Pipeline, 0, modulate_stage_states);
		set_texture_stage_states(DALib::Pipeline, 1, disabled_stage_states);
		set_render_states(DALib::Pipeline, unlit_translucent_states);
		return true;
	}

	return false;
}

void PlanetRing::draw_piece(ICamera* camera, int piece)
{
	if (!loaded || piece < 0 || piece >= pieceCount)
	{
		return;
	}

	ScopedRenderState cull(DALib::Pipeline, D3DRS_CULLMODE, D3DCULL_NONE);
	ScopedRenderState zwrite(DALib::Pipeline, D3DRS_ZWRITEENABLE, FALSE);
	ScopedRenderState zfunc(DALib::Pipeline, D3DRS_ZFUNC, D3DCMP_LESSEQUAL);

	// As shipped: a temporary - stage 0's addressing is clamped and wrapped
	// again at once, so the band is drawn wrapped.
	GLTextureClamp();

	Transform world(false);
	world.set_identity();
	glWorldTransform(camera, world);

	if (!set_textures())
	{
		return;
	}

	// Both textures' coordinates; u alternates between the segments.
	const Piece& p = pieces[piece];
	builder.SetPipeline(DALib::Pipeline);
	builder.Begin(PB_TRIANGLE_STRIP);
	builder.Color4f(color.x, color.y, color.z, opacity);
	for (int k = p.first; k <= p.last; k++)
	{
		const Vector& v0 = vertices[WrapVertex(2 * k, vertexCount)];
		const Vector& v1 = vertices[WrapVertex(2 * k + 1, vertexCount)];
		const float u = (k & 1) ? shape->u1 : shape->u0;
		const float tile = (k & 1) ? static_cast<float>(detailTileU) : 0.0f;

		builder.TexCoord2f(u, shape->v0);
		builder.MultiTexCoord2f(tile, 0.0f);
		builder.Vertex3f(v0.x, v0.y, v0.z);
		builder.TexCoord2f(u, shape->v1);
		builder.MultiTexCoord2f(tile, detailTileV);
		builder.Vertex3f(v1.x, v1.y, v1.z);
	}
	builder.End();
	builder.SetPipeline(nullptr);

	if (detailShape)
	{
		set_texture_stage_states(DALib::Pipeline, 1, disabled_stage_states);
	}
	DALib::Pipeline->set_render_state(D3DRS_ALPHABLENDENABLE, FALSE);
}

void PlanetRing::draw_clouds(ICamera* camera)
{
	if (loaded && fade > 0.0f)
	{
		for (RingClouds* c : clouds)
		{
			c->draw(camera, nullptr);
		}
	}
}

int PlanetRing::get_piece_count()
{
	return pieceCount;
}

const Vector* PlanetRing::get_piece_position(int piece)
{
	if (piece < pieceCount)
	{
		return &pieces[piece].center;
	}

	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
		"piece num specified in plantary ring is out of range");
	return nullptr;
}

float PlanetRing::get_piece_radius(int piece)
{
	if (piece < pieceCount)
	{
		return pieces[piece].radius;
	}

	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
		"piece num specified in plantary ring is out of range");
	return 0.0f;
}

// 1 in the band (within half its thickness of the ring's plane, between the
// radii), fading to 0 over the transition distance outside it.
float PlanetRing::get_immersion(const Vector& position) const
{
	if (!zone)
	{
		return 0.0f;
	}

	const Vector size = zone->get_size();
	const float outer = size.x;
	const float inner = size.y;
	const float height = size.z;
	const float outerSq = outer * outer;
	const float innerSq = inner * inner;
	const float outerFadeSq = (outer + transitionDistance) * (outer + transitionDistance);
	const float innerFadeSq = (inner - transitionDistance) * (inner - transitionDistance);

	const Transform xform = zone->get_transform();
	const Vector local = xform.inverse_rotate_translate(position);

	float vertical;
	const float y = fabsf(local.y);
	if (y < height)
	{
		vertical = 1.0f;
	}
	else
	{
		vertical = 1.0f - (y - height) / transitionDistance;
	}

	float fade = 0.0f;
	if (vertical > 0.0f)
	{
		const float distanceSq = local.z * local.z + local.x * local.x;
		if (distanceSq > outerFadeSq)
		{
			fade = 0.0f;
		}
		else if (distanceSq > outerSq)
		{
			fade = (outerFadeSq - distanceSq) / (outerFadeSq - outerSq);
		}
		else if (distanceSq > innerSq)
		{
			fade = 1.0f;
		}
		else if (distanceSq > innerFadeSq)
		{
			fade = (distanceSq - innerFadeSq) / (innerSq - innerFadeSq);
		}
	}
	return fade * vertical;
}

float PlanetRing::get_fade()
{
	return fade;
}

const Universe::IZone* PlanetRing::get_zone()
{
	return zone;
}

float PlanetRing::get_sphere(Vector& center)
{
	if (!zone)
	{
		center = Vector(0.0f, 0.0f, 0.0f);
		return 0.0f;
	}

	center = zone->get_position();
	return zone->get_radius();
}

void PlanetRing::set_intensity(float intensity)
{
	for (RingClouds* c : clouds)
	{
		c->set_intensity(intensity);
	}
}

IPlanetRing* PlanetRing_Create()
{
	IPlanetRing* ring = new PlanetRing;
	planetRings.push_back(ring);
	return ring;
}

void PlanetRing_DestroyAll()
{
	for (IPlanetRing* ring : planetRings)
	{
		delete ring;
	}
	planetRings.clear();
}
