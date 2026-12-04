#include <math.h>
#include <stdlib.h>
#include <string.h>

#include <list>
#include <map>
#include <vector>

#include <Common/Archetype.h>
#include <Common/CDynamicAsteroid.h>
#include <Common/CmnAsteroid.h>
#include <Common/Common.h>
#include <Common/CObject.h>
#include <Common/CProjectile.h>
#include <Common/CShip.h>
#include <Common/Exclusion.h>
#include <Common/ExplosionArch.h>
#include <Common/INI_Reader.h>
#include <Common/ObjectType.h>
#include <Common/PhySys.h>
#include <Common/Universe.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <RendComp/IMesh.h>
#include <RendComp/IRenderer.h>
#include <RP9/RenderPipeline.h>
#include <RP9/VertexBufferDesc.h>
#include <RP9/VertexBufferManager.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>
#include <Shading/IMaterial.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "PerfOptions.h"
#include "cmn/CliArch.h"
#include "cmn/EffectArch.h"
#include "cmn/EngineCamera.h"
#include "cmn/EngineLight.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderStates.h"
#include "network/ServerConnect.h"
#include "nn/Player.h"
#include "space/CliAsteroid.h"
#include "space/CreateEffect.h"
#include "space/Explosion.h"
#include "space/GameCamera.h"
#include "space/GameObject.h"
#include "space/Nebula.h"
#include "space/ObjDB.h"
#include "space/Space.h"
#include "space/SpaceMath.h"
#include "space/StarSys.h"

/*
 * space/CliAsteroid.cpp
 *
 * The asteroid fields of the system on the client. A field reads its file
 * ([TexturePanels], [Field], [Band], [ExclusionBand], [AsteroidBillboards],
 * [DynamicAsteroids]) and hands it to Common.dll's CAsteroidField, which
 * decides which cubes around the camera hold asteroids and which of those
 * become objects. The client draws the cubes itself: the meshes of the cube
 * arrangement's asteroids, each turned and moved to its place in the cube, go
 * into one vertex and index array, drawn once per cube with the cube's
 * orientation. The asteroids Common.dll makes into objects (the near ones)
 * are MedAsteroids, not drawn as objects; the mines among them go off when a
 * ship touches them.
 *
 * A field's dynamic asteroids are objects of their own, kept within a sphere
 * in front of the camera and placed again at random when they drift out of
 * it; a shot of the player can knock loot off them.
 *
 * The option Asteroids (the detail) scales the fill distance from 0.65 to 1
 * and the number of dynamic asteroids from a half to all of them.
 */

namespace CliAsteroid
{
	// An asteroid of a field's cube that Common.dll made into an object. It
	// is not drawn as an object (the cube draws it); a mine goes off when a
	// ship touches it.
	struct MedAsteroid : public GameObject
	{
		MedAsteroid() : GameObject(OBJDB_ASTEROID)
		{
		}

		bool find_cobject(const unsigned int& id) override;
		void hit_by_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
			unsigned short other_sub_obj) override;
		void hit_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
			unsigned short other_sub_obj) override;
		void explode(const Vector* position) override;

		bool mine;							// a ship touching it sets it off
	};

	// A field's asteroid that drifts: the manager places it near the camera.
	struct DynamicAsteroid : public GameObject
	{
		DynamicAsteroid(DynamicAsteroidManager* owner) : GameObject(OBJDB_DYNAMIC_ASTEROID), manager(owner)
		{
			alive = false;
			validPos = false;
			alpha = 0.0f;
			archId = 0;
		}

		int get_type(unsigned int& type) const override;
		void make_cobject(Archetype::Root* arch) override;

		bool find_cobject(const unsigned int& id) override
		{
			return false;
		}

		void collide(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
			unsigned short other_sub_obj) override;
		void explode(const Vector* position) override;

		// At the position without rotation, with a random velocity and spin up
		// to the limits.
		void place(const Vector& position, float velocity, float angularVelocity);

		// The archetype's particle effect started on it.
		void start_effect(Archetype::Root* arch);

		// Its collisions on or off (when it has its Common.dll object).
		void set_collisions(bool on)
		{
			if (cobj)
			{
				PhySys::SetCollisionState(cobj, on);
			}
		}

		// Its effect's strength (when it has one).
		void set_strength(float strength)
		{
			if (effect.effect)
			{
				effect.effect->set_strength(strength);
			}
		}

		DynamicAsteroidManager* manager;	// the manager that made it
		bool alive;							// placed and not broken (explode clears it)
		bool validPos;						// placed near the camera
		float alpha;						// 1 near, fading out at the edge of the placement sphere
		unsigned int archId;				// its archetype's id
		EffectInstance effect;
	};
}

// A texture coordinate of a field's vertex.
struct FieldUV
{
	float u, v;
};

// A vertex of a field's meshes (FVF 0x252: position, normal, diffuse colour,
// two texture coordinates).
struct FieldVertex
{
	Vector position;
	Vector normal;
	unsigned long diffuse;
	FieldUV uv[2];
};

// The flexible vertex format of FieldVertex (the renderable meshes copy their
// vertices in it).
static constexpr U32 FIELD_VERTEX_FORMAT = D3DFVF_XYZ | D3DFVF_NORMAL | D3DFVF_DIFFUSE | D3DFVF_TEX2;

static_assert(FIELD_VERTEX_FORMAT == 0x252);

// The vertices and indices of one mesh.
struct ManagerBuffers
{
	ManagerBuffers() = default;
	ManagerBuffers(const ManagerBuffers&) = delete;
	ManagerBuffers& operator=(const ManagerBuffers&) = delete;

	~ManagerBuffers()
	{
		delete[] vertices;
		delete[] indices;
	}

	FieldVertex* vertices = nullptr;
	U32 vertexCount = 0;
	unsigned short* indices = nullptr;
	U32 indexCount = 0;
};

// A field's dynamic asteroids: those of one [DynamicAsteroids] block.
struct DynamicAsteroidManager
{
	DynamicAsteroidManager(CmnAsteroid::CAsteroidField* cmnField);
	~DynamicAsteroidManager();

	CliAsteroid::DynamicAsteroid* create_asteroid();

	// The [DynamicAsteroids] block; the asteroids' array made again, the
	// archetype's mesh read.
	void load(INI_Reader& ini);

	// Each asteroid let go: it vanishes, its place emptied.
	void release_asteroids();

	// The array of count by the density, empty.
	void make_asteroids()
	{
		made = static_cast<int>(count * density + 0.5f);
		asteroids = new CliAsteroid::DynamicAsteroid*[made];
		for (int i = 0; i < made; i++)
		{
			asteroids[i] = nullptr;
		}
	}

	void release_asteroid(int i)
	{
		asteroids[i]->set_vanished(true);
		asteroids[i] = nullptr;
	}

	// The asteroids kept around a point in front of the camera.
	void update(ICamera* camera, float dt, Exclusion::AsteroidExclusionZoneMgr* exclusions);

	// The asteroids drawn (the field's lights set first unless 'lit').
	void draw(ICamera* camera, bool& lit, AsteroidField* field);

	// The asteroids let go and the array made again for the detail: from half
	// to all of them.
	void set_detail(float detail)
	{
		if (asteroids)
		{
			release_asteroids();
		}
		delete[] asteroids;
		asteroids = nullptr;
		density = (1.0f - detail) * 0.5f + detail;
		inverse = 1.0f / density;
		make_asteroids();
	}

	// The field's diffuse and ambient colours by the colour shift, at most 1.
	void set_lighting(const Vector& diffuseColor, const Vector& ambientColor)
	{
		diffuse = modulate(colorShift, diffuseColor);
		ambient = modulate(colorShift, ambientColor);
		saturate(diffuse);
		saturate(ambient);
	}

	const Universe::IZone* zone;			// the block's zone, or the field's
	CmnAsteroid::CAsteroidField* field;		// Common.dll's field
	Archetype::Root* arch;					// asteroid (released by the destructor)
	CliAsteroid::DynamicAsteroid** asteroids;
	int count;								// count (10)
	int made;								// count by the density
	float maxVelocity;						// max_velocity (50)
	float maxAngularVelocity;				// max_angular_velocity (5)
	float placementRadius;					// placement_radius (150)
	float placementOffset;					// the sphere's centre in front of the camera: 0.7 placement radii (75)
	Vector cameraPosition;					// draw's camera (the lootable zone is looked up there)
	bool active;							// asteroids are placed: no trade lane, the point in the zone and not excluded
	bool visible;							// an asteroid placed or not faded out
	VertexBufferDesc desc;					// the mesh's vertices
	IMaterial* material;					// the mesh's first face group's
	D3DPRIMITIVETYPE primitiveType;			// the face group's
	ManagerBuffers* buffers;				// the mesh
	int vertexCount;
	int indexCount;
	Vector diffuse;							// set_lighting (1, 1, 1)
	Vector ambient;							// set_lighting (1, 1, 1)
	Vector colorShift;						// color_shift (1, 1, 1)
	float density;							// the share of the asteroids made (1)
	float inverse;							// 1 / density (the loot is scaled by it)
};

// The fields of the system.
static std::list<AsteroidField*> fields;

// The option Asteroids.
static float detail = 1.0f;

// The exclusion zones are sorted for the camera this often (seconds).
static float exclusionInterval = 0.5f;

// The dynamic asteroids fade out over this part of the placement sphere's
// square radius.
static float fadeRange = 0.35f;

// Debugging switches (set them in the debugger): the pieces drawn, the cubes
// culled against the view and faded with their distance, the view frozen
// where it is, the cubes not drawn.
static bool drawPieces = true;
static bool cullCubes = true;
static bool fadeCubes = true;
static bool freezeCubes = false;
static bool noDrawCubes = false;

// Statistics of the last frame: the cubes drawn, the cubes looked at, the
// triangles drawn.
static int cubesDrawn;
static int cubesVisited;
static int trianglesDrawn;

// The description of an array of field vertices.
static void SetVertexDesc(VertexBufferDesc* desc, FieldVertex* vertices, unsigned short count)
{
	desc->flags = VBD_F_AOS;
	desc->Ps.data = &vertices->position;
	desc->Ps.size = sizeof(Vector);
	desc->Ps.stride = sizeof(FieldVertex);
	desc->Ps.indices = nullptr;
	desc->Ps.count = count;
	desc->Ns.data = &vertices->normal;
	desc->Ns.size = sizeof(Vector);
	desc->Ns.stride = sizeof(FieldVertex);
	desc->Ns.indices = nullptr;
	desc->Ns.count = count;
	desc->C0s.data = &vertices->diffuse;
	desc->C0s.size = sizeof(unsigned long);
	desc->C0s.stride = sizeof(FieldVertex);
	desc->C0s.indices = nullptr;
	desc->C0s.count = count;
	for (int i = 0; i < 2; i++)
	{
		desc->MCs[i].data = &vertices->uv[i];
		desc->MCs[i].size = sizeof(FieldUV);
		desc->MCs[i].stride = sizeof(FieldVertex);
		desc->MCs[i].indices = nullptr;
		desc->MCs[i].count = count;
	}
	desc->vertex_format = FIELD_VERTEX_FORMAT;
	desc->num_vertices = count;
}

// An interface of a DA archetype.
template <class T>
static GENRESULT QueryArchetype(ARCHETYPE_INDEX index, const char* iid, COMPTR<T>& out)
{
	return DALib::Engine->query_archetype_interface(index, iid, reinterpret_cast<IDAComponent**>(static_cast<T**>(out)));
}

// A mesh's vertices copied into a vertex buffer.
static GENRESULT FillVertexBuffer(VertexBufferDesc* vertices, VertexBufferAcquire& vb)
{
	GENRESULT result = DALib::VertexBuffer->acquire_vertex_buffer(static_cast<D3DFORMAT>(vertices->vertex_format),
		vertices->num_vertices, &vb);
	if (result >= GR_OK)
	{
		DALib::VertexBuffer->copy_vertex_data(vb.lockptr, vb.vertex_format, vertices, 0, vertices->num_vertices);
		DALib::VertexBuffer->release_vertex_buffer(&vb);
	}
	return result;
}

// The pipeline's transform for an object at 'world' seen through 'view'.
static void SetWorldTransform(const Transform& view, const Transform& world)
{
	U32 viewspaceLights = 1;
	DALib::Pipeline->get_pipeline_state(RP_VIEWSPACE_LIGHTS, &viewspaceLights);
	if (viewspaceLights)
	{
		Transform modelview = view * world;
		DALib::Pipeline->set_modelview(modelview);
	}
	else
	{
		DALib::Pipeline->set_world(world);
		DALib::Pipeline->set_view(view);
	}
}

// The states of lit meshes, alpha blended (alpha reference 5) or opaque (127).
static void SetLitStates(bool translucent)
{
	if (translucent)
	{
		set_render_states(DALib::Pipeline, lit_translucent_states);
		DALib::Pipeline->set_render_state(D3DRS_ALPHAREF, 5);
	}
	else
	{
		set_render_states(DALib::Pipeline, lit_opaque_states);
		DALib::Pipeline->set_render_state(D3DRS_ALPHAREF, 127);
	}
}

bool CliAsteroid_CreateField(const char* file, const char* zoneName)
{
	Universe::IZone* zone = Universe::get_non_const_zone(StarSys_GetSystem(), zoneName);
	if (!zone)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: AsteroidField (%s) linked to missing Zone (%s)",
			__FILE__, __LINE__, file, zoneName);
		return false;
	}
	ZoneShape shape = zone->get_shape();
	if (shape != ZS_SPHERE && shape != ZS_ELLIPSOID)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
			"%s(%d) : *** WARNING: Asteroid field (%s) hooked up to zone (%s) which is not a valid shape", __FILE__, __LINE__,
			file, zoneName);
	}
	AsteroidField* field = new AsteroidField;
	fields.push_back(field);
	field->set_zone(zone);
	field->set_detail(detail);
	field->load(file);
	return true;
}

bool CliAsteroid_DestroyFields()
{
	for (AsteroidField* field : fields)
	{
		delete field;
	}
	fields.clear();
	return true;
}

void CliAsteroid_Update(ICamera* camera, float dt)
{
	if (GetConfigOption(CONFIG_ASTEROIDS))
	{
		for (AsteroidField* field : fields)
		{
			field->update(camera, dt);
		}
	}
}

void CliAsteroid_Draw(ICamera* camera)
{
	if (GetConfigOption(CONFIG_ASTEROIDS))
	{
		trianglesDrawn = 0;
		cubesVisited = 0;
		cubesDrawn = 0;
		for (AsteroidField* field : fields)
		{
			field->draw(camera);
		}
	}
}

int CliAsteroid_GetFieldCount()
{
	return static_cast<int>(fields.size());
}

std::list<AsteroidField*>& Asteroid_GetFields()
{
	return fields;
}

// The field's detail (the option Asteroids).
static void CliAsteroid_SetDetail(float value)
{
	detail = value;
	Space_SetCameraCut();
	for (AsteroidField* field : fields)
	{
		field->set_detail(value);
	}
}

static PerfOptions::Registrar asteroidsOption(new PerfOptions::CallbackClass("Asteroids", CliAsteroid_SetDetail), 1404);

// ---- AsteroidField ---------------------------------------------------------

AsteroidField::AsteroidField() : diffuseColor(1.0f, 1.0f, 1.0f), ambientColor(1.0f, 1.0f, 1.0f)
{
	cmnField = CmnAsteroid::CreateAsteroidField(StarSys_GetSystem());
	if (cmnField)
	{
		cmnField->AddRef();
	}
	else
	{
		GENERAL_ERROR("NO cmn field created for client asteroid field");
	}
	cubeSize = 400;
	fillDist = 1200;
	maxAlpha = 1.0f;
	scale = 1.0f;
	loaded = false;
	containsFog = false;
	emptyFreq = 0.0f;
	ambientIncrease.r = 0;
	ambientIncrease.g = 0;
	ambientIncrease.b = 0;
	exclusions = nullptr;
	material = nullptr;
	vertices = nullptr;
	indices = nullptr;
	indexCount = 0;
	nebula = nullptr;
	exclusionTimer = 100.0f;
	groupPieces = 0;
	zone = nullptr;
	hasBand = false;
	hasExclusionBands = false;
	hasBillboards = false;
	piecesEnabled = true;
	findNebula = true;
}

AsteroidField::~AsteroidField()
{
	if (cmnField)
	{
		cmnField->Release();
		cmnField = nullptr;
	}
	if (material)
	{
		material->Release();
		material = nullptr;
	}
	delete[] vertices;
	vertices = nullptr;
	delete[] indices;
	indices = nullptr;
	shapes.unload();
	for (PieceGroup* group : groups)
	{
		delete group;
	}
	groups.clear();
	for (DynamicAsteroidManager* manager : managers)
	{
		delete manager;
	}
	managers.clear();
	exclusions = nullptr;
}

void AsteroidField::load(const char* file)
{
	INI_Reader ini;
	char path[MAX_PATH];
	GetFileSysPath(path, file, DALib::Data);
	cubeSize = 250;
	emptyFreq = 0.0f;
	int lod = 0;
	maxAlpha = 1.0f;
	hasBand = false;
	hasBillboards = false;
	hasExclusionBands = false;
	testPlacement = false;
	if (!zone)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Asteroid field (%s) must be hooked up to a zone",
			__FILE__, __LINE__, file);
	}
	for (PieceGroup* group : groups)
	{
		delete group;
	}
	groups.clear();
	for (DynamicAsteroidManager* manager : managers)
	{
		delete manager;
	}
	managers.clear();

	if (ini.open(path, false))
	{
		loaded = true;
		INI_Reader::State start;
		ini.get_state(start);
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
			else if (ini.is_header("Field"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("cube_size"))
					{
						cubeSize = static_cast<int>(ini.get_value_float(0));
					}
					else if (ini.is_value("fill_dist"))
					{
						fillDist = static_cast<int>(ini.get_value_float(0));
					}
					else if (ini.is_value("LOD"))
					{
						lod = static_cast<int>(ini.get_value_float(0));
					}
					else if (ini.is_value("tint_field"))
					{
						Vector color(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
						ambientColor = diffuseColor = color / 255.0f;
					}
					else if (ini.is_value("diffuse_color"))
					{
						Vector color(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
						diffuseColor = color / 255.0f;
					}
					else if (ini.is_value("ambient_color"))
					{
						Vector color(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
						ambientColor = color / 255.0f;
					}
					else if (ini.is_value("ambient_increase"))
					{
						ambientIncrease.r = static_cast<U8>(static_cast<int>(ini.get_value_float(0)));
						ambientIncrease.g = static_cast<U8>(static_cast<int>(ini.get_value_float(1)));
						ambientIncrease.b = static_cast<U8>(static_cast<int>(ini.get_value_float(2)));
					}
					else if (ini.is_value("empty_cube_frequency"))
					{
						emptyFreq = ini.get_value_float(0);
					}
					else if (ini.is_value("max_alpha"))
					{
						maxAlpha = ini.get_value_float(0);
					}
					else if (ini.is_value("test_asteroid_placement"))
					{
						testPlacement = true;
					}
					else if (ini.is_value("contains_fog_zone"))
					{
						containsFog = true;
					}
				}
			}
			else if (ini.is_header("Band"))
			{
				hasBand = true;
				pieces.load(ini, shapes);
				pieces.set_lighting(diffuseColor, ambientColor);
				pieces.set_color(Vector(ambientIncrease.r / 255.0f, ambientIncrease.g / 255.0f, ambientIncrease.b / 255.0f));
			}
			else if (ini.is_header("ExclusionBand"))
			{
				INI_Reader::State state;
				ini.get_state(state);
				PieceGroup* group = new PieceGroup;
				groups.push_back(group);
				group->load(ini, shapes);
				ini.set_state(state);
				while (ini.read_value())
				{
					if (ini.is_value("zone"))
					{
						const char* name = ini.get_value_string();
						const Universe::IZone* bandZone = Universe::get_zone(StarSys_GetSystem(), name);
						if (!bandZone)
						{
							(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR),
								"%s(%d) : *** ERROR: Exband (exclusion zone band) linked to missing Zone (%s)", __FILE__, __LINE__,
								name);
						}
						else
						{
							group->zone = bandZone;
						}
					}
				}
			}
			else if (ini.is_header("AsteroidBillboards"))
			{
				hasBillboards = true;
				billboards.set_intensity(detail);
				billboards.load(ini, shapes);
				billboards.set_lighting(diffuseColor, ambientColor);
			}
			else if (ini.is_header("DynamicAsteroids"))
			{
				INI_Reader::State state;
				ini.get_state(state);
				DynamicAsteroidManager* manager = new DynamicAsteroidManager(cmnField);
				managers.push_back(manager);
				manager->density = (1.0f - detail) * 0.5f + detail;
				manager->inverse = 1.0f / manager->density;
				manager->load(ini);
				ini.set_state(state);
				bool hasZone = false;
				while (ini.read_value())
				{
					if (ini.is_value("zone"))
					{
						const char* name = ini.get_value_string();
						const Universe::IZone* managerZone = Universe::get_zone(StarSys_GetSystem(), name);
						if (!managerZone)
						{
							(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR),
								"%s(%d) : *** ERROR: DynamicAsteroids, linked to missing Zone (%s)", __FILE__, __LINE__, name);
						}
						else
						{
							manager->zone = managerZone;
							hasZone = true;
						}
					}
				}
				if (!hasZone && zone)
				{
					manager->zone = zone;
				}
				manager->set_lighting(diffuseColor, ambientColor);
			}
		}

		// Common.dll's field reads the file from the start.
		if (cmnField)
		{
			ini.set_state(start);
			cmnField->load(ini, cubeSize);
			cmnField->set_fill_dist(static_cast<int>(fillDist * scale));
			cmnField->set_empty_freq(emptyFreq);
			exclusions = cmnField->get_exclusion_mgr();
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR),
				"%s(%d) : *** ERROR: client asteroid field (%s) must be connected to common asteroid field before calling load",
				__FILE__, __LINE__, file);
		}

		// The billboards' count raised to the exclusion zones' and their
		// density spread over them.
		if (hasBillboards)
		{
			int count = billboards.count;
			if (exclusions)
			{
				int maximum = exclusions->get_max_billboard_count();
				if (count < maximum)
				{
					count = maximum;
				}
				billboards.fieldShare = static_cast<float>(billboards.count) / count;
				billboards.count = count;
				exclusions->normalize_billboard_density(count);
			}
			else
			{
				billboards.fieldShare = 1.0f;
			}
		}
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: asteroid field ini file (%s) could not be opened",
			__FILE__, __LINE__, file);
	}

	// The pieces numbered on from the field's own.
	int first = 0;
	if (hasBand)
	{
		pieces.zone = zone;
		pieces.build();
		first = pieces.count;
	}
	groupPieces = 0;
	if (!groups.empty())
	{
		hasExclusionBands = true;
		for (PieceGroup* group : groups)
		{
			group->set_lighting(diffuseColor, ambientColor);
			group->set_color(Vector(ambientIncrease.r / 255.0f, ambientIncrease.g / 255.0f, ambientIncrease.b / 255.0f));
			group->build();
			group->first = first;
			first += group->count;
			groupPieces += group->count;
		}
	}
	if (hasBillboards)
	{
		billboards.zone = zone;
		billboards.build();
		float closest = fillDist * scale;
		billboards.set_range(closest, cubeSize * 1.25f + closest);
	}
	if (exclusions)
	{
		exclusions->set_max_cliasteroid_exclusion_distance(fillDist * scale * 1.25f);
		exclusions->set_max_dynamicasteroid_exclusion_distance(100.0f);
	}

	// The meshes of the cube arrangement's asteroids (at the LOD, at most the
	// last), each turned and moved to its place in the cube.
	std::list<ManagerBuffers> meshes;
	int vertexCount = 0;
	int totalIndices = 0;
	if (cmnField)
	{
		// As shipped: released without being cleared (load runs once, on a
		// new field, so there is nothing to release).
		if (material)
		{
			material->Release();
		}
		for (const CmnAsteroid::CubeAsteroid& asteroid : cmnField->cubeArch.asteroids)
		{
			COMPTR<IMesh> mesh;
			COMPTR<IRenderableMesh> renderable;
			ARCHETYPE_INDEX index = asteroid.arch->engineIndex;
			if (QueryArchetype(index, IID_IMesh, mesh) < GR_OK)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: IMesh query failed, on asteroid arch (%s)",
					__FILE__, __LINE__, asteroid.arch->archID.get_string());
			}
			if (!mesh)
			{
				continue;
			}

			mesh->lock_facegroup(0, IM_LM_READ);
			if (!material)
			{
				mesh->get_facegroup_material(&material);
			}
			mesh->get_facegroup_primitive_type(&primitiveType);
			mesh->unlock_facegroup();

			S32 lods;
			DALib::Renderer->get_archetype_num_lods(index, &lods);
			if (lod + 1 > lods)
			{
				lod = lods - 1;
			}
			if (lod < 0)
			{
				lod = 0;
			}
			DALib::Renderer->set_archetype_lod(index, lod);

			if (QueryArchetype(index, IID_IRenderableMesh, renderable) < GR_OK)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR),
					"%s(%d) : *** ERROR: IRenderableMesh query failed, on asteroid arch (%s)", __FILE__, __LINE__,
					asteroid.arch->archID.get_string());
			}
			if (!renderable)
			{
				continue;
			}

			ManagerBuffers& buffers = meshes.emplace_back();
			renderable->get_num_vertices(&buffers.vertexCount);
			buffers.vertices = new FieldVertex[buffers.vertexCount];
			vertexCount += buffers.vertexCount;
			renderable->copy_vertices(buffers.vertices, FIELD_VERTEX_FORMAT, 0, buffers.vertexCount);
			renderable->get_num_indices(&buffers.indexCount);
			buffers.indices = new unsigned short[buffers.indexCount];
			renderable->copy_indices(&buffers.indices, buffers.indexCount);
			totalIndices += buffers.indexCount;
			for (U32 i = 0; i < buffers.vertexCount; i++)
			{
				FieldVertex& vertex = buffers.vertices[i];
				vertex.position = asteroid.orient * vertex.position;
				vertex.normal = asteroid.orient * vertex.normal;
				vertex.position += asteroid.pos;
			}
		}
	}
	if (!material)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: no material found for asteroids in field (%s)",
			__FILE__, __LINE__, file);
	}

	// One array of all of them.
	vertices = new FieldVertex[vertexCount];
	indices = new unsigned short[totalIndices];
	int base = 0;
	int offset = 0;
	for (const ManagerBuffers& buffers : meshes)
	{
		memcpy(&vertices[base], buffers.vertices, buffers.vertexCount * sizeof(FieldVertex));
		for (U32 j = 0; j < buffers.indexCount; j++)
		{
			indices[offset + j] = static_cast<unsigned short>(buffers.indices[j] + base);
		}
		base += buffers.vertexCount;
		offset += buffers.indexCount;
	}
	SetVertexDesc(&desc, vertices, static_cast<unsigned short>(vertexCount));
	indexCount = totalIndices;
}

void AsteroidField::update(ICamera* camera, float dt)
{
	if (findNebula && zone)
	{
		nebula = StarSys_FindZone(zone->get_position(), nullptr, nullptr);
	}
	findNebula = false;

	Vector position = camera->get_position();
	if (!GetConfigOption(CONFIG_ASTEROIDS))
	{
		return;
	}

	// The exclusion zones sorted for the camera now and then, and at a cut.
	exclusionTimer += dt;
	if (exclusionTimer > exclusionInterval || static_cast<EngineCamera*>(camera)->cut)
	{
		exclusionTimer = 0.0f;
		if (exclusions)
		{
			exclusions->sort(&position);
		}
	}

	if (GetConfigOption(CONFIG_OBJECTS) && cmnField)
	{
		// Common.dll's changes, by cube.
		for (CmnAsteroid::asteroid_marker* marker = cmnField->get_changes(); marker; marker = marker->next)
		{
			auto [found, created] = cubes.try_emplace(marker->cube);
			CliAsteroid::AsteroidCube* cube = &found->second;
			if (created)
			{
				CmnAsteroid::CAsteroidCube* cmnCube = cmnField->find_cube(marker->cube);
				if (cmnCube)
				{
					cube->cmnCube = cmnCube;
					cube->id = cmnCube->get_id();
					cube->orient = cmnCube->orient;
					cube->pos = cmnCube->pos;
					cube->cubeSize = cubeSize;
				}
				else
				{
					GENERAL_WARNING("no cmn cube found");
				}
			}
			cube->update(marker);
		}

		// The cubes without asteroids dropped.
		for (auto it = cubes.begin(); it != cubes.end();)
		{
			if (it->second.asteroids.empty())
			{
				it = cubes.erase(it);
			}
			else
			{
				++it;
			}
		}

		for (DynamicAsteroidManager* manager : managers)
		{
			manager->update(camera, dt, exclusions);
		}
	}

	const int terrain = GetConfigOption(CONFIG_ASTEROID_EXT);
	if (GetConfigOption(CONFIG_EFFECTS) && cmnField && terrain > 0 && terrain < 3)
	{
		if (hasBand)
		{
			pieces.update(position);
		}
		if (hasExclusionBands)
		{
			float fraction = cmnField->near_field_fraction(position, 1000.0f);
			for (PieceGroup* group : groups)
			{
				group->nearFraction = fraction;
				group->update(position);
			}
		}
	}
}

void AsteroidField::draw(ICamera* camera)
{
	bool lit = false;
	Vector position = camera->get_position();
	if (hasBillboards && GetConfigOption(CONFIG_ASTEROID_EXT) > 1 && GetConfigOption(CONFIG_EFFECTS) &&
		billboards.in_range(position))
	{
		set_lights(camera, 100.0f);
		lit = true;
		billboards.draw(camera, exclusions, 2);
	}
	if (GetConfigOption(CONFIG_ASTEROIDS) && GetConfigOption(CONFIG_OBJECTS) && cmnField && cmnField->near_field(position))
	{
		if (!lit)
		{
			set_lights(camera, 100.0f);
			lit = true;
		}
		draw_cubes(camera);
		// Translucent cubes turned the lights off.
		if (maxAlpha < 1.0f)
		{
			lit = false;
		}
	}
	for (DynamicAsteroidManager* manager : managers)
	{
		manager->draw(camera, lit, this);
	}
}

// The lights for a point ahead of the camera (the distance along its view
// axis): the field's nebula (with contains_fog_zone the camera's nebula and
// its fog), the field's ambient increase added to the pipeline's ambient
// light (at most 255 each).
void AsteroidField::set_lights(ICamera* camera, float distance)
{
	Vector offset = camera->get_orientation().get_k() * distance;
	float fog = 1.0f;
	if (containsFog)
	{
		if (cameraNebula && cameraNebulaState)
		{
			nebula = cameraNebula;
			fog = cameraNebula->get_fog_amount();
		}
		else
		{
			nebula = nullptr;
		}
	}
	StarSys_LightObject(offset + camera->get_position(), 250.0f, camera, nebula, fog, true);

	RGB color;
	EngineLight::get_ambient(&color.r);
	int r = ambientIncrease.r + color.r;
	int g = ambientIncrease.g + color.g;
	int b = ambientIncrease.b + color.b;
	color.r = static_cast<U8>(r > 255 ? 255 : r);
	color.g = static_cast<U8>(g > 255 ? 255 : g);
	color.b = static_cast<U8>(b > 255 ? 255 : b);
	EngineLight::set_ambient(color);
}

// One piece of the field (the z items draw them in their order): of its own
// pieces or of the group that holds it, alpha blended, without depth test or
// lighting, with the far clip out to the clip of space.
void AsteroidField::draw_cube(ICamera* camera, int cube)
{
	const int terrain = GetConfigOption(CONFIG_ASTEROID_EXT);
	if (!(hasBand || hasExclusionBands) || !terrain || !GetConfigOption(CONFIG_EFFECTS) || terrain >= 3 || !piecesEnabled)
	{
		return;
	}

	EngineCamera* engineCamera = static_cast<EngineCamera*>(camera);
	Vector position = camera->get_position();
	float znear = camera->get_znear();
	float zfar = camera->get_zfar();
	engineCamera->set_clip(znear, cameraMaxZFar);
	if (drawPieces)
	{
		glDisable(GL_LIGHTING);
		glDisable(GL_CULL_FACE);
		glDepthMask(0);
		glDisable(GL_DEPTH_TEST);
		glEnable(GL_BLEND);
		glCamera(camera);
		glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
		U32 alphaRef = 0;
		DALib::Pipeline->get_render_state(D3DRS_ALPHAREF, &alphaRef);
		DALib::Pipeline->set_render_state(D3DRS_ALPHAREF, 5);
		if (cube < pieces.first + pieces.count)
		{
			pieces.draw_piece(position, cube);
		}
		else
		{
			for (PieceGroup* group : groups)
			{
				if (cube >= group->first && cube < group->first + group->count)
				{
					group->draw_piece(position, cube);
					break;
				}
			}
		}
		glDisable(GL_BLEND);
		glEnable(GL_DEPTH_TEST);
		glDepthMask(1);
		glEnable(GL_CULL_FACE);
		DALib::Pipeline->set_render_state(D3DRS_ALPHAREF, alphaRef);
	}
	engineCamera->set_clip(znear, zfar);
	glCamera(camera);
}

// A coordinate of the box of cubes: away from zero past a tenth, to an
// integer.
static int CubeCoordinate(float v)
{
	return static_cast<int>(v > 0.0f ? v + 0.1f : v - 0.1f);
}

// The box of cubes widened to a coordinate.
static void Widen(int value, int& low, int& high)
{
	if (value < low)
	{
		low = value;
	}
	else if (value > high)
	{
		high = value;
	}
}

// The cubes of Common.dll's field around the view. The box of cubes reaches
// from the cube behind the camera (a cube's length and a quarter) to the
// view's four corners at the fill distance. Each cube of the box that lies
// within the view's side planes (seen from a point behind the camera), in the
// zone, is not excluded (an exclusion zone may give its own empty frequency)
// and not empty is drawn: alpha blended below max_alpha 1 and faded out over
// the last half cube of the fill distance. Then the camera's own cube unless
// it was drawn.
void AsteroidField::draw_cubes(ICamera* camera)
{
	if (!cmnField || testPlacement)
	{
		return;
	}

	// The view kept while freezeCubes is set.
	static Matrix frozenOrientation;
	static Vector frozenPosition;

	Transform view = camera->get_inverse_transform();
	float fovx = camera->get_fovx() * PI / 180.0f;
	float fovy = camera->get_fovy() * PI / 180.0f;
	const float sinx = sinf(PI / 2 - fovx);
	const float cosx = cosf(PI / 2 - fovx);
	const float siny = sinf(PI / 2 - fovy);
	const float cosy = cosf(PI / 2 - fovy);
	Matrix orientation = camera->get_orientation();
	Vector cameraPosition = camera->get_position();

	Vector i, j, k, position;
	if (freezeCubes)
	{
		i = frozenOrientation.get_i();
		j = frozenOrientation.get_j();
		k = frozenOrientation.get_k();
		position = frozenPosition;
	}
	else
	{
		frozenOrientation = orientation;
		frozenPosition = cameraPosition;
		i = orientation.get_i();
		j = orientation.get_j();
		k = orientation.get_k();
		position = cameraPosition;
	}

	// The view's side planes.
	Vector left = i * -sinx - k * cosx;
	Vector right = i * sinx - k * cosx;
	Vector bottom = j * -siny - k * cosy;
	Vector top = j * siny - k * cosy;

	// The box: the cube behind the camera, the corners of the view at the
	// fill distance.
	float reach = cubeSize * 1.25f;
	Vector behind = position + k * reach;
	float tanx = tanf(fovx);
	float tany = tanf(fovy);
	double dist = fillDist * scale;
	int halfWidth = static_cast<int>(tanx * dist);
	int halfHeight = static_cast<int>(tany * dist);
	Vector closest = cmnField->closest_cube_pos(position + k * static_cast<float>(cubeSize));
	int minX, maxX, minY, maxY, minZ, maxZ;
	minX = maxX = CubeCoordinate(closest.x);
	minY = maxY = CubeCoordinate(closest.y);
	minZ = maxZ = CubeCoordinate(closest.z);
	Vector ahead = -k * (fillDist * scale);
	Vector across = i * static_cast<float>(halfWidth);
	Vector up = j * static_cast<float>(halfHeight);
	Vector farCenter = ahead + position;
	const Vector corners[4] =
	{
		farCenter + across + up,
		farCenter + across - up,
		farCenter - across - up,
		farCenter - across + up,
	};
	for (const Vector& corner : corners)
	{
		Vector cube = cmnField->closest_cube_pos(corner);
		Widen(CubeCoordinate(cube.x), minX, maxX);
		Widen(CubeCoordinate(cube.y), minY, maxY);
		Widen(CubeCoordinate(cube.z), minZ, maxZ);
	}

	int drawn = 0;
	int visited = 0;
	U32 alphaRef = 0;
	DALib::Pipeline->get_render_state(D3DRS_ALPHAREF, &alphaRef);
	bool blending = maxAlpha < 1.0f;
	const bool translucent = maxAlpha < 1.0f;
	U32 zwrite = 0;
	DALib::Pipeline->get_render_state(D3DRS_ZWRITEENABLE, &zwrite);
	if (translucent)
	{
		DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, FALSE);
		EngineLight::disable_all();
		RGB white = { 255, 255, 255 };
		EngineLight::set_ambient(white);
	}

	// The field's colours (the ambient one only with lighting on and opaque).
	D3DMATERIAL8 mat;
	memset(&mat, 0, sizeof(mat));
	mat.Diffuse.r = diffuseColor.x;
	mat.Diffuse.g = diffuseColor.y;
	mat.Diffuse.b = diffuseColor.z;
	if (GetConfigOption(CONFIG_LIGHTING) && !translucent)
	{
		mat.Ambient.r = ambientColor.x;
		mat.Ambient.g = ambientColor.y;
		mat.Ambient.b = ambientColor.z;
	}
	else
	{
		mat.Ambient = mat.Diffuse;
	}

	float halfCube = cubeSize * 0.5f;
	float fadeEnd = fillDist * scale + reach;
	float fadeStart = fadeEnd - halfCube;
	unsigned long cameraCube = CmnAsteroid::compute_cube_id(cmnField->closest_cube_pos(cameraPosition));
	bool inside = false;
	bool first = true;
	VertexBufferAcquire vb;

	// (With cullCubes clear the shipped code faded by the depth of an earlier
	// cube, uninitialised for the first; here it starts at 0.)
	double depth = 0.0;

	for (int x = minX; x <= maxX; x += cubeSize)
	{
		for (int y = minY; y <= maxY; y += cubeSize)
		{
			for (int z = minZ; z <= maxZ; z += cubeSize)
			{
				Vector center = cmnField->closest_cube_pos(Vector(static_cast<float>(x), static_cast<float>(y),
					static_cast<float>(z)));
				Vector offset = center - behind;
				visited++;
				if (cullCubes)
				{
					depth = fabs(dot_product(offset, -k));
					if (depth > fadeEnd)
					{
						continue;
					}
					double inverse = 1.0 / depth;
					float h = static_cast<float>(dot_product(offset, i) * inverse);
					if (!(fabsf(h) <= tanx))
					{
						if (h > 0.0f)
						{
							if (dot_product(left, offset) < 0.0f)
							{
								continue;
							}
						}
						else if (dot_product(right, offset) < 0.0f)
						{
							continue;
						}
					}
					float v = static_cast<float>(dot_product(offset, j) * inverse);
					if (!(fabsf(v) <= tany))
					{
						if (v > 0.0f)
						{
							if (dot_product(bottom, offset) < 0.0f)
							{
								continue;
							}
						}
						else if (dot_product(top, offset) < 0.0f)
						{
							continue;
						}
					}
				}
				if (!(zone->get_immersion(center) > 0.001f))
				{
					continue;
				}
				bool allowed = true;
				float frequency = emptyFreq;
				if (exclusions)
				{
					float value = -1.0f;
					allowed = !exclusions->is_excluded(center, static_cast<Exclusion::ExcludeObjectType>(0), &value);
					if (allowed && value >= 0.0f)
					{
						frequency = value;
					}
				}
				unsigned long id = CmnAsteroid::compute_cube_id(center);
				if (!id || !allowed)
				{
					continue;
				}
				if (id == cameraCube)
				{
					inside = true;
				}
				orientation.set_identity();
				if (!CmnAsteroid::compute_cube_orientation(id, &orientation, cmnField->get_axis_rotations(), frequency))
				{
					continue;
				}

				// The vertex buffer filled and the states set at the first cube.
				if (first)
				{
					first = false;
					if (FillVertexBuffer(&desc, vb) < GR_OK)
					{
						GENERAL_WARNING("Vertex buffer copy in asteroid field failed");
						return;
					}
					if (material)
					{
						material->apply(nullptr);
					}
					set_render_states(DALib::Pipeline, no_vertex_color_states);
					SetLitStates(maxAlpha < 1.0);
				}

				SetWorldTransform(view, Transform(orientation, center));

				if (fadeStart < depth)
				{
					float alpha = static_cast<float>((fadeEnd - depth) / halfCube * maxAlpha);
					if (alpha > maxAlpha)
					{
						alpha = maxAlpha;
					}
					else if (alpha < 0.0f)
					{
						alpha = 0.0f;
					}
					mat.Diffuse.a = alpha;
					if (mat.Diffuse.a <= 0.001f)
					{
						continue;
					}
				}
				else
				{
					mat.Diffuse.a = maxAlpha;
				}

				if (fadeCubes)
				{
					if (1.0 > mat.Diffuse.a)
					{
						if (!blending)
						{
							SetLitStates(true);
							blending = true;
						}
					}
					else
					{
						SetLitStates(false);
						blending = false;
					}
				}
				DALib::Pipeline->set_material(&mat);
				if (!noDrawCubes)
				{
					DALib::Pipeline->draw_indexed_primitive_vb(primitiveType, vb.vertex_buffer, vb.lock_offset, desc.num_vertices,
						indices, indexCount, 0);
				}
				drawn++;
			}
		}
	}

	// The camera's own cube, unless it was drawn.
	if (!inside && cameraCube)
	{
		Vector center = cmnField->closest_cube_pos(cameraPosition);
		bool allowed = zone->get_immersion(center) > 0.001f;
		float frequency = emptyFreq;
		if (allowed && exclusions)
		{
			float value = -1.0f;
			allowed = !exclusions->is_excluded(center, static_cast<Exclusion::ExcludeObjectType>(0), &value);
			if (allowed && value >= 0.0f)
			{
				frequency = value;
			}
		}
		orientation.set_identity();
		if (allowed && CmnAsteroid::compute_cube_orientation(cameraCube, &orientation, cmnField->get_axis_rotations(), frequency))
		{
			if (first)
			{
				if (FillVertexBuffer(&desc, vb) < GR_OK)
				{
					GENERAL_WARNING("Vertex buffer copy in asteroid field failed");
					return;
				}
				if (material)
				{
					material->apply(nullptr);
				}
				set_render_states(DALib::Pipeline, no_vertex_color_states);
				SetLitStates(maxAlpha < 1.0);
			}

			SetWorldTransform(view, Transform(orientation, center));

			mat.Diffuse.a = maxAlpha;
			if (fadeCubes)
			{
				if (1.0 > mat.Diffuse.a)
				{
					if (!blending)
					{
						SetLitStates(true);
					}
				}
				else
				{
					SetLitStates(false);
				}
			}
			DALib::Pipeline->set_material(&mat);
			if (!noDrawCubes)
			{
				DALib::Pipeline->draw_indexed_primitive_vb(primitiveType, vb.vertex_buffer, vb.lock_offset, desc.num_vertices,
					indices, indexCount, 0);
			}
			drawn++;
		}
	}
	DALib::Pipeline->set_render_state(D3DRS_ALPHAREF, alphaRef);
	DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, zwrite);
	cubesDrawn += drawn;
	cubesVisited += visited;
	trianglesDrawn += indexCount / 3 * drawn;
}

int AsteroidField::get_cube_count()
{
	return groupPieces + pieces.count;
}

Vector AsteroidField::get_piece_pos(int piece)
{
	if (piece < pieces.count && piece >= 0)
	{
		return pieces.get_piece_pos(piece);
	}
	for (PieceGroup* group : groups)
	{
		if (piece >= group->first && piece < group->first + group->count)
		{
			return group->get_piece_pos(piece);
		}
	}
	GENERAL_WARNING("bad piece number supplied to get_piece_pos in asteroid field");
	return Vector(0.0f, 0.0f, 0.0f);
}

float AsteroidField::get_piece_radius(int piece)
{
	if (piece < pieces.count && piece >= 0)
	{
		return pieces.get_piece_radius(piece);
	}
	for (PieceGroup* group : groups)
	{
		if (piece >= group->first && piece < group->first + group->count)
		{
			return group->get_piece_radius(piece);
		}
	}
	GENERAL_WARNING("bad piece number supplied to get_piece_radius in asteroid field");
	return 1.0f;
}

// The scale from 0.65 to 1: Common.dll's fill distance, the billboards' range
// and intensity, the exclusion distance, the dynamic asteroids' density.
void AsteroidField::set_detail(float value)
{
	scale = (1.0f - value) * 0.65f + value;
	if (loaded && cmnField)
	{
		cmnField->set_fill_dist(static_cast<int>(fillDist * scale));
		if (hasBillboards)
		{
			float closest = fillDist * scale;
			billboards.set_range(closest, cubeSize * 1.25f + closest);
			billboards.set_intensity(value);
		}
		if (exclusions)
		{
			exclusions->set_max_cliasteroid_exclusion_distance(fillDist * scale * 1.25f);
		}
		for (DynamicAsteroidManager* manager : managers)
		{
			manager->set_detail(value);
		}
	}
}

// ---- The cubes' asteroids --------------------------------------------------

CliAsteroid::AsteroidCube::AsteroidCube()
{
	id = 0;
	cubeSize = 250;
}

CliAsteroid::AsteroidCube::~AsteroidCube()
{
	for (auto& asteroid : asteroids)
	{
		asteroid.second->set_vanished(true);
	}
	asteroids.clear();
}

// One of Common.dll's changes of the cube: an asteroid created gets its
// object (a MedAsteroid on Common.dll's object, listed in the database), one
// gone vanishes.
void CliAsteroid::AsteroidCube::update(CmnAsteroid::asteroid_marker* marker)
{
	auto it = asteroids.find(marker->id);
	if (marker->active)
	{
		if (it == asteroids.end())
		{
			MedAsteroid* asteroid = new MedAsteroid;
			asteroids.emplace(marker->id, asteroid);
			asteroid->find_cobject(marker->object);
			asteroid->on_created();
			asteroid->mine = marker->instantKill;
			ObjDB_Add(asteroid, false);
		}
		else
		{
			GENERAL_WARNING("asteroid cube told to create asteroid that already exists");
		}
	}
	else if (it != asteroids.end())
	{
		it->second->set_vanished(true);
		asteroids.erase(it);
	}
	else
	{
		GENERAL_WARNING("asteroid cube told to delete asteroid that does not exist");
	}
}

bool CliAsteroid::MedAsteroid::find_cobject(const unsigned int& id)
{
	CBase::cobject(CObject::Find(id, CObject::CASTEROID_OBJECT));
	if (cobj)
	{
		advise(true);
	}
	return cobj != nullptr;
}

// A mine that a ship touches goes off at the point.
void CliAsteroid::MedAsteroid::hit_by_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
	unsigned short other_sub_obj)
{
	if (mine && CShip::cast(other))
	{
		explode(&info.position);
	}
	else
	{
		GameObject::hit_by_object(info, sub_obj, other, other_sub_obj);
	}
}

// A mine reports the touch to the server: in single player, or for the
// player's own objects.
void CliAsteroid::MedAsteroid::hit_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
	unsigned short other_sub_obj)
{
	if (mine)
	{
		if (other->get_id() && (SinglePlayer() || other->owner_player() == clientID))
		{
			SSPBadLandsObjCollisionInfo hit;
			hit.unknown00 = get_id();
			hit.unknown04 = other->get_id();
			hit.unknown08 = other_sub_obj;
			g_pServer->SPBadLandsObjCollision(hit, clientID);
		}
	}
	else
	{
		GameObject::hit_object(info, sub_obj, other, other_sub_obj);
	}
}

// Its explosion's action at the position (null: its own), unless one runs.
// The explosion must have no process.
void CliAsteroid::MedAsteroid::explode(const Vector* position)
{
	if (actions.get_action_count() != 0)
	{
		return;
	}
	if (!explosion)
	{
		GENERAL_WARNING("asteroid_mine told to explode but has no explosion archetype");
		return;
	}
	if (explosion->process != 2)
	{
		GENERAL_WARNING("Explosion process for asteroid should be set to none");
		return;
	}
	actions.add(Explosion_CreateAction(explosion, this, position ? *position : get_position()));
}

int CliAsteroid::DynamicAsteroid::get_type(unsigned int& type) const
{
	type = OBJ_ASTEROID;
	return 0;
}

void CliAsteroid::DynamicAsteroid::make_cobject(Archetype::Root* arch)
{
	create_cobject(CObject::CDYNAMICASTEROID_OBJECT, arch);
	cobj->open(arch);
	archId = arch->get_id();
}

// The random velocity: each axis' random part squared, its sign kept.
void CliAsteroid::DynamicAsteroid::place(const Vector& position, float velocity, float angularVelocity)
{
	Matrix orientation;
	orientation.set_identity();
	PhySys::BeamR(cobj, position, orientation, true);

	float x = static_cast<float>(frand() * 2.0 - 1.0);
	float y = static_cast<float>(frand() * 2.0 - 1.0);
	float z = static_cast<float>(frand() * 2.0 - 1.0);
	Vector direction;
	direction.x = x > 0.0f ? x * x : -(x * x);
	direction.y = y > 0.0f ? y * y : -(y * y);
	direction.z = z > 0.0f ? z * z : -(z * z);
	direction *= velocity;
	Vector current = PhySys::GetVelocity(cobj);
	PhySys::AddToVelocity(cobj, direction - current);

	Vector spin = PhySys::GetAngularVelocityOS(cobj);
	float r = static_cast<float>(frand());
	float s = static_cast<float>(frand());
	Vector target;
	target.x = s * angularVelocity * 2.0f - angularVelocity;
	target.y = r * angularVelocity * 2.0f - angularVelocity;
	target.z = rand() * angularVelocity * (2.0f / 32768) - angularVelocity;
	PhySys::AddToAngularVelocityOS(cobj, target - spin);

	set_strength(0.0f);
}

// The other object hears of the collision. A projectile breaks the asteroid
// (when it can go) at the point; one of the player's ship may knock loot off
// it: with the chance of the lootable zone at the manager's position, its
// dynamic loot container and commodity, a count between the zone's limits
// (more at a lower detail), asked of the server.
void CliAsteroid::DynamicAsteroid::collide(const CollisionInfo& info, unsigned short sub_obj, GameObject* other,
	unsigned short other_sub_obj)
{
	other->hit_by_object(info, other_sub_obj, this, SUBOBJ_ID_NONE);
	if (!alive)
	{
		return;
	}
	CProjectile* projectile = CProjectile::cast(other);
	if (!projectile)
	{
		return;
	}
	explode(&info.position);
	if (projectile->owner != playerShip || !manager)
	{
		return;
	}
	const Universe::IZone* lootZone = manager->field->get_lootable_zone(manager->cameraPosition);
	if (!lootZone)
	{
		return;
	}
	const CmnAsteroid::LootableZone* loot = lootZone->get_lootable();
	if (loot && frand() < 1.0f / loot->dynamicLootDifficulty)
	{
		float min = static_cast<float>(loot->dynamicLootCountMin);
		float range = loot->dynamicLootCountMax - min;
		float scale = manager->inverse;
		int count = static_cast<int>(rand() * scale * range * (1.0f / 32768) + min + 0.5f);
		g_pServer->MineAsteroid(StarSys_GetSystem(), get_position(), loot->dynamicLootContainer.id,
			loot->dynamicLootCommodity.id, count, clientID);
	}
}

// No more collisions, its effect off its list, its explosion's action at the
// position (null: its own). The explosion must have no process.
void CliAsteroid::DynamicAsteroid::explode(const Vector* position)
{
	alive = false;
	set_collisions(false);
	effects.remove(effect);
	Vector pos = position ? *position : get_position();
	if (explosion)
	{
		if (explosion->process != 2)
		{
			GENERAL_WARNING("Explosion process for dynamic asteroid should be set to NONE");
			return;
		}
		actions.add(Explosion_CreateAction(explosion, this, pos));
	}
}

void CliAsteroid::DynamicAsteroid::start_effect(Archetype::Root* arch)
{
	if (effect.alive())
	{
		GENERAL_WARNING("dynamic asteroid effect already created");
		effects.remove(effect);
	}
	const Archetype::CliDynamicAsteroid* cli = static_cast<const Archetype::CliDynamicAsteroid*>(arch->cliObj);
	if (cli && cli->hasParticleEffect)
	{
		Transform transform;
		basicEffectFactory.create(cli->particleEffect, this, get_index(), transform, &effect);
	}
}

// ---- DynamicAsteroidManager ------------------------------------------------

DynamicAsteroidManager::DynamicAsteroidManager(CmnAsteroid::CAsteroidField* cmnField) : field(cmnField),
	diffuse(1.0f, 1.0f, 1.0f), ambient(1.0f, 1.0f, 1.0f), colorShift(1.0f, 1.0f, 1.0f)
{
	maxVelocity = 50.0f;
	maxAngularVelocity = 5.0f;
	count = 10;
	placementRadius = 150.0f;
	placementOffset = 75.0f;
	arch = nullptr;
	asteroids = nullptr;
	active = false;
	visible = false;
	zone = nullptr;
	material = nullptr;
	buffers = nullptr;
	density = 1.0f;
	if (!field)
	{
		GENERAL_ERROR("NULL common field passed to dynamic asteroid manager");
	}
}

DynamicAsteroidManager::~DynamicAsteroidManager()
{
	if (arch)
	{
		arch->Release();
	}
	if (asteroids)
	{
		release_asteroids();
	}
	delete[] asteroids;
	asteroids = nullptr;
	if (material)
	{
		material->Release();
		material = nullptr;
	}
	delete buffers;
}

void DynamicAsteroidManager::load(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ini.is_value("asteroid"))
		{
			const char* name = ini.get_value_string(0);
			arch = Archetype::GetDynamicAsteroid(Archetype::GetDynamicAsteroidID(ID_String(name)));
			if (!arch)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: dynamic asteroid archetype (%s) not found",
					__FILE__, __LINE__, name);
			}
			else
			{
				arch->load();
				if (arch->cliObj)
				{
					arch->cliObj->load(false);
				}
			}
		}
		else if (ini.is_value("count"))
		{
			count = static_cast<int>(ini.get_value_float(0));
		}
		else if (ini.is_value("placement_radius"))
		{
			placementRadius = ini.get_value_float(0);
			placementOffset = static_cast<float>(placementRadius * 0.7);
		}
		else if (ini.is_value("max_velocity"))
		{
			maxVelocity = ini.get_value_float(0);
		}
		else if (ini.is_value("max_angular_velocity"))
		{
			maxAngularVelocity = ini.get_value_float(0);
		}
		else if (ini.is_value("color_shift"))
		{
			colorShift = Vector(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
		}
	}

	release_asteroids();
	delete[] asteroids;
	asteroids = nullptr;
	make_asteroids();

	if (material)
	{
		material->Release();
		material = nullptr;
	}
	delete buffers;
	buffers = nullptr;
	vertexCount = 0;
	indexCount = 0;
	if (arch)
	{
		COMPTR<IMesh> mesh;
		COMPTR<IRenderableMesh> renderable;
		ARCHETYPE_INDEX index = arch->engineIndex;
		if (QueryArchetype(index, IID_IMesh, mesh) < GR_OK)
		{
			return;
		}
		mesh->lock_facegroup(0, IM_LM_READ);
		if (!material)
		{
			mesh->get_facegroup_material(&material);
		}
		mesh->get_facegroup_primitive_type(&primitiveType);
		mesh->unlock_facegroup();
		DALib::Renderer->set_archetype_lod(index, 0);

		if (QueryArchetype(index, IID_IRenderableMesh, renderable) < GR_OK)
		{
			return;
		}
		buffers = new ManagerBuffers;
		renderable->get_num_vertices(&buffers->vertexCount);
		buffers->vertices = new FieldVertex[buffers->vertexCount];
		vertexCount += buffers->vertexCount;
		renderable->copy_vertices(buffers->vertices, FIELD_VERTEX_FORMAT, 0, buffers->vertexCount);
		renderable->get_num_indices(&buffers->indexCount);
		buffers->indices = new unsigned short[buffers->indexCount];
		renderable->copy_indices(&buffers->indices, buffers->indexCount);
		indexCount += buffers->indexCount;
	}

	if (!buffers)
	{
		return;
	}
	SetVertexDesc(&desc, buffers->vertices, static_cast<unsigned short>(vertexCount));
}

void DynamicAsteroidManager::release_asteroids()
{
	if (asteroids)
	{
		for (int i = 0; i < made; i++)
		{
			if (asteroids[i])
			{
				release_asteroid(i);
			}
		}
	}
}

// Without the option the asteroids vanish. Else, around a point in front of
// the camera, active unless there is no mesh, the player's ship is in a trade
// lane or the point is outside the zone or excluded: an asteroid placed is
// kept up to 1.05 placement radii (fading out over the last part of the
// square), else it is placed again at random on the placement sphere, its
// effect started. When not active the asteroids vanish.
void DynamicAsteroidManager::update(ICamera* camera, float dt, Exclusion::AsteroidExclusionZoneMgr* exclusions)
{
	if (!GetConfigOption(CONFIG_DYN_ASTEROIDS))
	{
		if (asteroids)
		{
			release_asteroids();
			delete[] asteroids;
			asteroids = nullptr;
		}
		return;
	}

	if (!asteroids)
	{
		make_asteroids();
	}

	Vector center = camera->get_position() + camera->get_orientation().get_k() * -placementOffset;

	CShip* ship = CShip::cast(Space_GetPlayer());
	if (ship && ship->is_using_tradelane())
	{
		active = false;
	}
	else if (!buffers || (zone && !(zone->get_immersion(center) > 0.001f)))
	{
		active = false;
	}
	else
	{
		active = true;
	}
	if (active && exclusions)
	{
		active = !exclusions->is_excluded(center, static_cast<Exclusion::ExcludeObjectType>(3), nullptr);
	}

	float radiusSq = placementRadius * placementRadius;
	double outerSq = 1.05f * radiusSq;
	double fadeSq = radiusSq * fadeRange;
	double innerSq = outerSq - fadeSq;
	visible = false;

	for (int i = 0; i < made; i++)
	{
		CliAsteroid::DynamicAsteroid* asteroid = asteroids[i];
		if (asteroid && asteroid->validPos)
		{
			float distSq = (asteroid->get_position() - center).magnitude_squared();
			if (distSq > outerSq)
			{
				asteroid->validPos = false;
			}
			else
			{
				if (asteroid->alive)
				{
					float alpha = 1.0f;
					if (distSq > innerSq)
					{
						alpha = static_cast<float>((outerSq - distSq) / fadeSq);
					}
					asteroid->alpha = alpha;
					if (alpha > 0.005f)
					{
						visible = true;
					}
				}
				continue;
			}
		}

		if (active)
		{
			if (!asteroids[i])
			{
				asteroids[i] = create_asteroid();
			}
			asteroid = asteroids[i];
			if (!asteroid)
			{
				GENERAL_WARNING("dynamic asteroid not created");
			}
			if (asteroid->validPos)
			{
				GENERAL_WARNING("dynamic asteroid should be flagged as !valid_pos");
			}

			Vector position = center + random_on_unit_sphere() * placementRadius;
			asteroid->effects.remove(asteroid->effect);
			asteroid->set_collisions(false);
			asteroid->place(position, maxVelocity, maxAngularVelocity);
			asteroid->set_collisions(true);
			asteroid->start_effect(arch);
			asteroid->validPos = true;
			asteroid->alive = true;
			// On the placement sphere: in the fade band.
			asteroid->alpha = static_cast<float>((outerSq - radiusSq) / fadeSq);
			visible = true;
		}
		else if (asteroid)
		{
			release_asteroid(i);
		}
	}
}

// The camera's position kept (the loot's zone is looked up there). When an
// asteroid can be seen the mesh goes into a vertex buffer, drawn for each
// asteroid that can go and has not faded out, lit by the field: alpha blended
// while it fades, else opaque; its effect's strength its alpha.
void DynamicAsteroidManager::draw(ICamera* camera, bool& lit, AsteroidField* owner)
{
	if (!GetConfigOption(CONFIG_DYN_ASTEROIDS) || !asteroids || !camera)
	{
		return;
	}
	cameraPosition = camera->get_position();
	if (!visible)
	{
		return;
	}

	VertexBufferAcquire vb;
	if (FillVertexBuffer(&desc, vb) < GR_OK)
	{
		GENERAL_WARNING("could not lock the vertex buffer for dynamic asteroids");
		return;
	}

	if (material)
	{
		material->apply(nullptr);
	}
	set_render_states(DALib::Pipeline, lit_opaque_states);
	U32 alphaRef = 0;
	DALib::Pipeline->get_render_state(D3DRS_ALPHAREF, &alphaRef);
	DALib::Pipeline->set_render_state(D3DRS_ALPHAREF, 5);

	bool translucent = false;
	D3DMATERIAL8 mat;
	memset(&mat, 0, sizeof(mat));
	mat.Diffuse.r = diffuse.x;
	mat.Diffuse.g = diffuse.y;
	mat.Diffuse.b = diffuse.z;
	if (GetConfigOption(CONFIG_LIGHTING))
	{
		mat.Ambient.r = ambient.x;
		mat.Ambient.g = ambient.y;
		mat.Ambient.b = ambient.z;
	}
	else
	{
		mat.Ambient = mat.Diffuse;
	}

	Transform view = camera->get_inverse_transform();
	for (int i = 0; i < made; i++)
	{
		CliAsteroid::DynamicAsteroid* asteroid = asteroids[i];
		if (!asteroid || !asteroid->alive || asteroid->alpha <= 0.005f)
		{
			continue;
		}

		if (!lit)
		{
			owner->set_lights(camera, 100.0f);
			lit = true;
		}

		SetWorldTransform(view, asteroid->get_transform());

		mat.Diffuse.a = asteroid->alpha;
		if (1.0 > mat.Diffuse.a)
		{
			if (!translucent)
			{
				SetLitStates(true);
				translucent = true;
			}
		}
		else
		{
			SetLitStates(false);
			translucent = false;
		}
		DALib::Pipeline->set_material(&mat);
		DALib::Pipeline->draw_indexed_primitive_vb(primitiveType, vb.vertex_buffer, vb.lock_offset, desc.num_vertices,
			buffers->indices, buffers->indexCount, 0);
		asteroid->set_strength(mat.Diffuse.a);
		asteroid->effects.purge();
	}
	DALib::Pipeline->set_render_state(D3DRS_ALPHAREF, alphaRef);
	set_render_states(DALib::Pipeline, lit_opaque_states);
}

// An asteroid made: its Common.dll object started in the system without
// velocity and without collisions, listed in the database.
CliAsteroid::DynamicAsteroid* DynamicAsteroidManager::create_asteroid()
{
	CliAsteroid::DynamicAsteroid* asteroid = new CliAsteroid::DynamicAsteroid(this);
	asteroid->make_cobject(arch);
	CDynamicAsteroid::CreateParms parms;
	parms.velocity = Vector(0.0f, 0.0f, 0.0f);
	parms.angularVelocity = Vector(0.0f, 0.0f, 0.0f);
	parms.system = StarSys_GetSystem();
	CDynamicAsteroid::cast(asteroid)->init(parms);
	asteroid->set_collisions(false);
	asteroid->on_created();
	ObjDB_Add(asteroid, false);
	asteroid->alive = false;
	asteroid->validPos = false;
	return asteroid;
}
