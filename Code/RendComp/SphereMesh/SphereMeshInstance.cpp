#include "SphereMeshInstance.h"
#include "SphereMeshArchetype.h"

#include <cmath>

/*
 * SphereMeshInstance.cpp
 *
 * rendcomp.dll - an instance of the SphereMesh render component.
 *
 * Ported from the shipped rendcomp.dll (0x6C2B110 - 0x6C2C640, dalibs
 * Src/RendComp/SphereMesh). The original keeps its sides in a list of
 * pointers and its vertices in three malloc'ed arrays; here the list holds the
 * sides themselves and the arrays are vectors. A second list the original
 * constructs and never touches is gone.
 */

//--------------------------------------------------------------------------//
// The cube
//--------------------------------------------------------------------------//

#define CUBE_FACES		6
#define CUBE_CORNERS	8

// Component of the unit vector to a corner of the cube, 1 / sqrt(3): also the
// cosine of the angle between the middle of a face and its corners.
static const float CUBE_CORNER = 0.57735026f;

// What the cosine of the horizon is tested against before it is cut down to
// CUBE_CORNER (the original compares with this double of fewer digits).
static const double CUBE_CORNER_LIMIT = 0.577350269;

// Outward normal of each face: +Z, +X, -Z, -X, +Y, -Y.
static const float g_faceNormals[CUBE_FACES][3] =
{
	{  0.0f,  0.0f,  1.0f },
	{  1.0f,  0.0f,  0.0f },
	{  0.0f,  0.0f, -1.0f },
	{ -1.0f,  0.0f,  0.0f },
	{  0.0f,  1.0f,  0.0f },
	{  0.0f, -1.0f,  0.0f },
};

// Signs of the corners.
static const float g_cubeCorners[CUBE_CORNERS][3] =
{
	{  1.0f,  1.0f,  1.0f },
	{  1.0f,  1.0f, -1.0f },
	{ -1.0f,  1.0f, -1.0f },
	{ -1.0f,  1.0f,  1.0f },
	{  1.0f, -1.0f,  1.0f },
	{  1.0f, -1.0f, -1.0f },
	{ -1.0f, -1.0f, -1.0f },
	{ -1.0f, -1.0f,  1.0f },
};

// The corners of each face.
static const U32 g_faceCorners[CUBE_FACES][4] =
{
	{ 0, 3, 4, 7 },
	{ 0, 1, 4, 5 },
	{ 1, 2, 5, 6 },
	{ 2, 3, 6, 7 },
	{ 0, 1, 2, 3 },
	{ 4, 5, 6, 7 },
};

// Never set by anything in the DLL: a switch the original has to leave the
// atmosphere shell out.
static bool g_skipAtmosphere = false;

static void set_rotation_about_x(Transform& rotation, float angle)
{
	const float c = static_cast<float>(cos(static_cast<double>(angle)));
	const float s = static_cast<float>(sin(static_cast<double>(angle)));

	rotation.d[1][1] = c;
	rotation.d[1][2] = -s;
	rotation.d[2][1] = s;
	rotation.d[2][2] = c;
}

static void set_rotation_about_y(Transform& rotation, float angle)
{
	const float c = static_cast<float>(cos(static_cast<double>(angle)));
	const float s = static_cast<float>(sin(static_cast<double>(angle)));

	rotation.d[0][0] = c;
	rotation.d[0][2] = s;
	rotation.d[2][0] = -s;
	rotation.d[2][2] = c;
}

// The rotation that turns the tessellated patch, which is made for the +Z
// face, onto the given face of the cube. The angles are single precision, so
// the quarter turns are not exact: their cosines come out as -4.4e-8.
static Transform get_face_rotation(S32 face)
{
	static const float pi = static_cast<float>(3.141592653589793);
	static const float half_pi = static_cast<float>(3.141592653589793 * 0.5);

	Transform rotation;		// identity

	switch (face)
	{
	case 1:
		set_rotation_about_y(rotation, half_pi);
		break;

	case 2:
		set_rotation_about_y(rotation, pi);
		break;

	case 3:
		set_rotation_about_y(rotation, -half_pi);
		break;

	case 4:
		set_rotation_about_x(rotation, -half_pi);
		break;

	case 5:
		set_rotation_about_x(rotation, half_pi);
		break;
	}

	return rotation;
}

/*
 * From a camera at 'distance' a sphere shows the points whose direction from
 * the centre makes a cosine of more than radius / distance with the direction
 * to the camera. inv_distance is 1 / distance. Close to the surface the
 * horizon is taken to be no nearer than the corners of a face are to its
 * middle, so that the faces next to the one under the camera still get drawn.
 */
static float get_horizon(float inv_distance, float radius)
{
	float horizon = inv_distance * radius;
	if (horizon > CUBE_CORNER_LIMIT)
	{
		horizon = CUBE_CORNER;
	}
	return horizon;
}

// Works out which corners of a face (unit vectors, in world space) are on the
// camera's side of the horizon.
static void mark_visible_corners(S32 face, const Vector corners[CUBE_CORNERS], const Vector& to_camera, float horizon, bool corner_visible[CUBE_CORNERS])
{
	for (U32 i = 0; i < 4; ++i)
	{
		const U32 corner = g_faceCorners[face][i];
		const Vector& direction = corners[corner];

		corner_visible[corner] = (to_camera.z * direction.z + to_camera.y * direction.y + to_camera.x * direction.x) > horizon;
	}
}

// A face is drawn when the camera is over it or one of its corners is on the
// near side of the horizon.
static bool is_face_visible(S32 face, S32 nearest_face, const bool corner_visible[CUBE_CORNERS])
{
	if (face == nearest_face)
	{
		return true;
	}

	bool visible = false;
	for (U32 i = 0; i < 4; ++i)
	{
		if (corner_visible[g_faceCorners[face][i]])
		{
			visible = true;
		}
	}
	return visible;
}

//--------------------------------------------------------------------------//
// SphereMeshInstance
//--------------------------------------------------------------------------//

SphereMeshInstance::SphereMeshInstance() :
	flags(0),
	radius(1.0f),
	archetype(NULL),
	inst_index(INVALID_INSTANCE_INDEX),
	pixel_error(1.5f),
	min_level(3),
	max_level(9),
	unknown24(0),
	current_level(-1),
	has_atmosphere(false)
{
	memset(&vertices, 0, sizeof(vertices));

	initialize(NULL, INVALID_INSTANCE_INDEX);
}

SphereMeshInstance::~SphereMeshInstance()
{
	cleanup();
}

GENRESULT SphereMeshInstance::initialize(SphereMeshArchetype* _archetype, INSTANCE_INDEX _inst_index)
{
	cleanup();

	archetype = _archetype;
	inst_index = _inst_index;

	has_atmosphere = false;
	flags = 0;
	pixel_error = 1.5f;
	current_level = -1;
	unknown24 = 0;
	min_level = 3;
	max_level = 9;

	memset(&vertices, 0, sizeof(vertices));
	vertices.vertex_format = D3DFVF_XYZ | D3DFVF_NORMAL | D3DFVF_TEX1;

	radius = 1.0f;

	if (archetype != NULL)
	{
		radius = archetype->radius;

		for (const SphereMeshArchetype::Side& side : archetype->sides)
		{
			facegroups.emplace_back();
			facegroups.back().set_material(side.material);
		}

		has_atmosphere = archetype->sides.size() > CUBE_FACES;
	}

	return GR_OK;
}

GENRESULT SphereMeshInstance::cleanup(void)
{
	flags = 0;
	archetype = NULL;
	inst_index = INVALID_INSTANCE_INDEX;

	facegroups.clear();

	points.clear();
	normals.clear();
	texture_coords.clear();

	vertices.Ps.data = NULL;
	vertices.Ns.data = NULL;
	vertices.MCs[0].data = NULL;

	return GR_OK;
}

SphereFaceGroup* SphereMeshInstance::find_side(U32 side)
{
	U32 index = 0;
	for (SphereFaceGroup& group : facegroups)
	{
		if (index == side)
		{
			return &group;
		}
		++index;
	}

	return NULL;
}

//--------------------------------------------------------------------------//
// IDAComponent
//--------------------------------------------------------------------------//

// No reference is added and *instance is left alone for an interface the
// instance does not have.
GENRESULT SphereMeshInstance::QueryInterface(const C8* interface_name, void** instance)
{
	if (strcmp(interface_name, IID_ISphereMesh) == 0)
	{
		*instance = static_cast<ISphereMesh*>(this);
		return GR_OK;
	}

	if (strcmp(interface_name, IID_IMatHookUp) == 0)
	{
		*instance = static_cast<IMatHookUp*>(this);
		return GR_OK;
	}

	return GR_GENERIC;
}

U32 SphereMeshInstance::AddRef(void)
{
	return 1;
}

U32 SphereMeshInstance::Release(void)
{
	return 1;
}

//--------------------------------------------------------------------------//
// ISphereMesh
//--------------------------------------------------------------------------//

GENRESULT SphereMeshInstance::set_pixel_error(float _pixel_error)
{
	pixel_error = _pixel_error;
	return GR_OK;
}

GENRESULT SphereMeshInstance::get_pixel_error(float* out_pixel_error)
{
	*out_pixel_error = pixel_error;
	return GR_OK;
}

GENRESULT SphereMeshInstance::unknown5(U32 value)
{
	unused(value);
	return GR_OK;
}

GENRESULT SphereMeshInstance::unknown6(U32 value)
{
	unused(value);
	return GR_OK;
}

GENRESULT SphereMeshInstance::set_max_tessellation_level(S32 level)
{
	max_level = level;
	flags |= SMI_DIRTY;
	return GR_OK;
}

GENRESULT SphereMeshInstance::get_max_tessellation_level(S32* out_level)
{
	*out_level = max_level;
	return GR_OK;
}

GENRESULT SphereMeshInstance::set_radius(float _radius)
{
	radius = _radius;
	flags |= SMI_DIRTY;
	return GR_OK;
}

GENRESULT SphereMeshInstance::get_radius(float* out_radius)
{
	*out_radius = radius;
	return GR_OK;
}

GENRESULT SphereMeshInstance::set_num_sides(U32 num_sides)
{
	unused(num_sides);
	flags |= SMI_DIRTY;
	return GR_GENERIC;
}

GENRESULT SphereMeshInstance::get_num_sides(U32* out_num_sides)
{
	*out_num_sides = static_cast<U32>(facegroups.size());
	return GR_OK;
}

GENRESULT SphereMeshInstance::set_side_material(U32 side, IMaterial* material)
{
	SphereFaceGroup* group = find_side(side);
	if (group == NULL)
	{
		return GR_GENERIC;
	}

	group->set_material(material);
	return GR_OK;
}

GENRESULT SphereMeshInstance::get_side_material(U32 side, IMaterial** out_material)
{
	*out_material = NULL;

	SphereFaceGroup* group = find_side(side);
	if (group == NULL)
	{
		return GR_GENERIC;
	}

	*out_material = group->material;
	if (group->material != NULL)
	{
		group->material->AddRef();
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// IMatHookUp
//--------------------------------------------------------------------------//

GENRESULT SphereMeshInstance::hook_up(void)
{
	if (archetype == NULL)
	{
		return GR_GENERIC;
	}

	archetype->hook_up();

	FACEGROUP_LIST::iterator group = facegroups.begin();
	for (const SphereMeshArchetype::Side& side : archetype->sides)
	{
		if (group == facegroups.end())
		{
			break;
		}

		group->set_material(side.material);
		++group;
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Tessellation
//--------------------------------------------------------------------------//

/*
 * A chord whose half spans the angle a lies radius * (1 - cos a) inside the
 * sphere; 'angle' is that a for the error allowed. An edge of a face is a
 * quarter turn in 2^(level / 2) segments, and the level is the one whose
 * segments span about that angle: 2 * log2((pi / 2) / angle), rounded.
 *
 * The ratio is formed in single precision, as the x87 of the running game
 * does; an error too small for it to tell from none ends up at the lowest
 * level like no error at all.
 */
void SphereMeshInstance::update_tessellation(float error)
{
	const double angle = acos(1.0f - error / radius);
	const double exact_level = 2.0 * (log10((3.141592653589793 * 0.5) / angle) / log10(2.0)) + 0.5;

	// No error at all gives an infinite level and a sphere without a radius
	// none; either counts as level 0, as it does in the original.
	S32 level = std::isfinite(exact_level) ? static_cast<S32>(exact_level) : 0;

	if (level < min_level)
	{
		level = min_level;
	}
	if (max_level < level)
	{
		level = max_level;
	}

	if (level == current_level && (flags & SMI_DIRTY) == 0)
	{
		return;
	}

	current_level = level;

	// What SphereFaceGroup::tessellate makes of the level.
	const S32 segments = 1 << (level / 2);
	U32 num_vertices = (segments + 1) * (segments + 1);
	if ((level % 2) != 0)
	{
		num_vertices += segments * segments;
	}

	points.resize(num_vertices);
	normals.resize(num_vertices);
	texture_coords.resize(num_vertices * 2);

	vertices.Ps.data = points.data();
	vertices.Ns.data = normals.data();
	vertices.MCs[0].data = texture_coords.data();
	vertices.num_vertices = 0;

	SphereFaceGroup& geometry = facegroups.front();
	geometry.tessellate(radius, 0, level, 0, num_vertices, &vertices);

	vertices.num_vertices = geometry.num_vertices;

	vertices.Ps.count = geometry.num_vertices;
	vertices.Ps.stride = sizeof(Vector);
	vertices.Ps.size = sizeof(Vector);

	vertices.Ns.count = geometry.num_vertices;
	vertices.Ns.stride = sizeof(Vector);
	vertices.Ns.size = sizeof(Vector);

	vertices.MCs[0].count = geometry.num_vertices;
	vertices.MCs[0].stride = 2 * sizeof(float);
	vertices.MCs[0].size = 2 * sizeof(float);

	flags = (flags & ~SMI_DIRTY) | SMI_TESSELLATED;
}

//--------------------------------------------------------------------------//
// Rendering
//--------------------------------------------------------------------------//

void SphereMeshInstance::draw_side(IMaterial* material, MaterialContext* context, const SphereFaceGroup& geometry)
{
	if (material == NULL)
	{
		return;
	}

	material->apply(context);
	material->render(context, D3DPT_TRIANGLELIST, geometry.start_vertex, geometry.num_vertices, 0, static_cast<U32>(geometry.indices.size()), 0);
	material->unapply(context);
}

bool SphereMeshInstance::render(ICamera* camera, const Transform* transform, IMaterial* material_override)
{
	// The original works the view space transform of the instance out here,
	// with 'transform' applied on top of the engine's when there is one, and
	// from it the view space position of the centre - and then uses neither.
	// The sides are placed with the transform the engine has for the instance.
	unused(transform);

	if (archetype == NULL || inst_index == INVALID_INSTANCE_INDEX)
	{
		return false;
	}

	// An instance without sides has no patch to tessellate (the original runs
	// off the end of its empty list here).
	if (facegroups.empty())
	{
		return false;
	}

	const Transform& world_to_view = camera->get_inverse_transform();
	const Transform& object_to_world = g_engine->get_transform(inst_index);

	// Culling goes by the size of the archetype, whatever set_radius did.
	const float planet_radius = archetype->radius;
	const float atmosphere_radius = archetype->atmosphere_scale * archetype->radius;

	// The cube in world space. The corners are only turned as they are needed.
	const Matrix orientation(object_to_world);

	Vector face_normals[CUBE_FACES];
	for (U32 face = 0; face < CUBE_FACES; ++face)
	{
		face_normals[face] = mul(orientation, Vector(g_faceNormals[face][0], g_faceNormals[face][1], g_faceNormals[face][2]));
	}

	Vector corners[CUBE_CORNERS];
	bool corner_visible[CUBE_CORNERS];
	for (U32 corner = 0; corner < CUBE_CORNERS; ++corner)
	{
		corners[corner].set(CUBE_CORNER * g_cubeCorners[corner][0], CUBE_CORNER * g_cubeCorners[corner][1], CUBE_CORNER * g_cubeCorners[corner][2]);
		corner_visible[corner] = false;
	}

	// Direction and distance from the centre of the sphere to the camera.
	const Vector& camera_position = camera->get_position();

	Vector to_camera(
		camera_position.x - object_to_world.translation.x,
		camera_position.y - object_to_world.translation.y,
		camera_position.z - object_to_world.translation.z);

	const float distance = sqrtf(to_camera.x * to_camera.x + to_camera.z * to_camera.z + to_camera.y * to_camera.y);
	const float inv_distance = 1.0f / distance;

	to_camera.x *= inv_distance;
	to_camera.y *= inv_distance;
	to_camera.z *= inv_distance;

	// The face the camera is over. There is none when the camera sits in the
	// centre of the sphere (the direction is not a number then); the original
	// goes on with whatever is on its stack, here nothing is drawn.
	S32 nearest_face = -1;
	float nearest_dot = -1.0f;

	for (S32 face = 0; face < CUBE_FACES; ++face)
	{
		const Vector& normal = face_normals[face];
		const float dot = to_camera.x * normal.x + to_camera.z * normal.z + to_camera.y * normal.y;

		if (dot > nearest_dot)
		{
			nearest_dot = dot;
			nearest_face = face;
		}
	}

	// Which corners of that face are on the near side of the horizon. The
	// other four are never looked at: they stay invisible.
	if (nearest_face >= 0)
	{
		for (U32 i = 0; i < 4; ++i)
		{
			const U32 corner = g_faceCorners[nearest_face][i];
			corners[corner] = mul(orientation, corners[corner]);
		}

		mark_visible_corners(nearest_face, corners, to_camera, get_horizon(inv_distance, planet_radius), corner_visible);
	}

	// Tessellate for the size of a pixel at the distance of the centre.
	const float hpc = camera->get_hpc();
	const float znear = camera->get_znear();

	update_tessellation((distance * pixel_error) / (znear * hpc));

	// Put the patch into a vertex buffer for the materials to draw from.
	VertexBufferAcquire buffer = {};

	if (g_vbuffermanager->acquire_vertex_buffer(static_cast<D3DFORMAT>(vertices.vertex_format), vertices.num_vertices, &buffer) >= GR_OK)
	{
		g_vbuffermanager->copy_vertex_data(buffer.lockptr, buffer.vertex_format, &vertices, 0, vertices.num_vertices);
		g_vbuffermanager->release_vertex_buffer(&buffer);
	}
	else
	{
		buffer.vertex_buffer = 0;
	}

	MaterialContextVB context_buffer;
	context_buffer.handle = buffer.vertex_buffer;
	context_buffer.unknown4 = buffer.vertex_format;
	context_buffer.base_vertex = buffer.lock_offset;

	const SphereFaceGroup& geometry = facegroups.front();

	MaterialContext context = {};
	context.inst_index = inst_index;		// the instance being drawn
	context.world_to_view = &world_to_view;
	context.vertices = &vertices;
	context.indices = geometry.indices.data();
	context.vertex_buffer = &context_buffer;

	// The six sides: the one patch turned onto each face of the cube, with
	// the materials taken in turn (and over again when there are fewer).
	FACEGROUP_LIST::iterator side = facegroups.begin();

	for (S32 face = 0; face < CUBE_FACES; ++face)
	{
		IMaterial* material = side->material;

		// With an override the context carries the material it stands in for.
		context.material = nullptr;
		if (material_override != NULL)
		{
			context.material = material;
			material = material_override;
		}

		if (is_face_visible(face, nearest_face, corner_visible))
		{
			const Transform face_to_world = object_to_world * get_face_rotation(face);

			U32 viewspace_lights = 1;
			g_renderpipeline->get_pipeline_state(RP_VIEWSPACE_LIGHTS, &viewspace_lights);

			if (viewspace_lights != 0)
			{
				const Transform face_to_view = world_to_view * face_to_world;
				g_renderpipeline->set_modelview(face_to_view);
			}
			else
			{
				g_renderpipeline->set_world(face_to_world);
			}

			context.object_to_world = &face_to_world;
			draw_side(material, &context, geometry);
		}

		if (++side == facegroups.end())
		{
			side = facegroups.begin();
		}
	}

	// The atmosphere: the same patches again with the material of the seventh
	// side, which makes a shell of them. It reaches further out, so its
	// horizon is further round the planet.
	if (has_atmosphere && material_override == NULL && !g_skipAtmosphere)
	{
		IMaterial* atmosphere = side->material;

		context.material = nullptr;

		if (nearest_face >= 0)
		{
			mark_visible_corners(nearest_face, corners, to_camera, get_horizon(inv_distance, atmosphere_radius), corner_visible);
		}

		// The atmosphere material asks the engine for the bounds of the instance.
		context.unknown20 = reinterpret_cast<uintptr_t>(g_engine);

		for (S32 face = 0; face < CUBE_FACES; ++face)
		{
			if (is_face_visible(face, nearest_face, corner_visible))
			{
				const Transform face_to_world = object_to_world * get_face_rotation(face);

				context.object_to_world = &face_to_world;
				draw_side(atmosphere, &context, geometry);
			}
		}
	}

	return true;
}
