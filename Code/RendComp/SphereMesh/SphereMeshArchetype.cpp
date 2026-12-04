#include "SphereMeshArchetype.h"
#include "SphereMeshInstance.h"

/*
 * SphereMeshArchetype.cpp
 *
 * rendcomp.dll - the archetype of the SphereMesh render component.
 *
 * Ported from the shipped rendcomp.dll (0x6C2A950 - 0x6C2B100, dalibs
 * Src/RendComp/SphereMesh/SphereMeshArchetype.cpp). The original keeps the
 * materials and their names in two arrays of "Sides" entries; here they are
 * one vector of sides.
 */

#define SPHERE_DIRECTORY			"Sphere"
#define SPHERE_RADIUS_FILE			"Radius"
#define SPHERE_SIDES_FILE			"Sides"
#define SPHERE_MATERIAL_FILE_FORMAT	"M%d"

// Longest material name read from the file, with the NUL.
#define SPHERE_MATERIAL_NAME_LEN	64

// The side after the six faces of the cube: the atmosphere shell, when its
// material is an AtmosphereMaterial.
#define SPHERE_ATMOSPHERE_SIDE		6
#define ATMOSPHERE_MATERIAL_TYPE	"AtmosphereMaterial"

// The "Scale" option of shading.dll's AtmosphereMaterial: the size of the
// shell relative to the planet.
#define ATMOSPHERE_OPTION_SCALE		8

//--------------------------------------------------------------------------//
// File readers
//--------------------------------------------------------------------------//

// Reads a child file that holds exactly one Type. out_value is left alone
// when the file is missing or has another size.
template <class Type>
static bool read_type(IFileSystem* filesys, const char* key, Type* out_value)
{
	DAFILEDESC desc(key);
	bool ok = false;

	HANDLE file = filesys->OpenChild(&desc);
	if (file != INVALID_HANDLE_VALUE)
	{
		Type value;
		DWORD bytes_read = 0;

		ok = filesys->ReadFile(file, &value, sizeof(Type), &bytes_read, NULL) && bytes_read == sizeof(Type);
		if (ok)
		{
			*out_value = value;
		}

		filesys->CloseHandle(file);
	}

	return ok;
}

// Reads a child file as a string, cut to max_string_len - 1 characters.
static bool read_string(IFileSystem* filesys, const char* key, U32 max_string_len, char* out_string)
{
	DAFILEDESC desc(key);
	bool ok = false;

	HANDLE file = filesys->OpenChild(&desc);
	if (file != INVALID_HANDLE_VALUE)
	{
		const DWORD file_size = filesys->GetFileSize(file, NULL);
		const DWORD bytes_to_read = (file_size < max_string_len - 1) ? file_size : max_string_len - 1;
		DWORD bytes_read = 0;

		ok = filesys->ReadFile(file, out_string, bytes_to_read, &bytes_read, NULL) && bytes_read == bytes_to_read;
		if (ok)
		{
			out_string[bytes_read] = 0;
		}

		filesys->CloseHandle(file);
	}

	return ok;
}

//--------------------------------------------------------------------------//
// SphereMeshArchetype
//--------------------------------------------------------------------------//

SphereMeshArchetype::SphereMeshArchetype() :
	radius(-1.0f),
	atmosphere_scale(1.0f)
{
	initialize();
}

SphereMeshArchetype::~SphereMeshArchetype()
{
	cleanup();
}

GENRESULT SphereMeshArchetype::initialize(void)
{
	if (cleanup() < GR_OK)
	{
		return GR_GENERIC;
	}

	return GR_OK;
}

GENRESULT SphereMeshArchetype::cleanup(void)
{
	radius = -1.0f;

	for (Side& side : sides)
	{
		if (side.material != NULL)
		{
			side.material->Release();
			side.material = NULL;
		}
	}
	sides.clear();

	return GR_OK;
}

//--------------------------------------------------------------------------//
// IDAComponent
//--------------------------------------------------------------------------//

// No reference is added and *instance is left alone for an interface the
// archetype does not have.
GENRESULT SphereMeshArchetype::QueryInterface(const C8* interface_name, void** instance)
{
	if (strcmp(interface_name, IID_IMatHookUp) != 0)
	{
		return GR_GENERIC;
	}

	*instance = static_cast<IMatHookUp*>(this);
	return GR_OK;
}

U32 SphereMeshArchetype::AddRef(void)
{
	return 1;
}

U32 SphereMeshArchetype::Release(void)
{
	return 1;
}

//--------------------------------------------------------------------------//
// IMatHookUp
//--------------------------------------------------------------------------//

GENRESULT SphereMeshArchetype::hook_up(void)
{
	if (material_library.ptr == NULL)
	{
		return GR_GENERIC;
	}

	bool material_missing = false;

	for (Side& side : sides)
	{
		IMaterial* old_material = side.material;

		CRCString name;
		name.pString = side.has_name ? side.material_name.c_str() : NULL;
		name.CRC = DACOM_CRC::GetCRC32(name.pString);

		if (material_library->find_material(&name, &side.material) != GR_OK)
		{
			side.material = NULL;
			material_missing = true;
		}

		if (old_material != NULL)
		{
			old_material->Release();
		}
	}

	return material_missing ? GR_GENERIC : GR_OK;
}

//--------------------------------------------------------------------------//
// Loading
//--------------------------------------------------------------------------//

GENRESULT SphereMeshArchetype::load(IFileSystem* filesys, IRenderPipeline8B* renderpipeline, IVertexBufferManager* vbuffermanager, IMaterialLibrary* library)
{
	unused(renderpipeline);
	unused(vbuffermanager);

	atmosphere_scale = 1.0f;

	if (!filesys->SetCurrentDirectory(SPHERE_DIRECTORY))
	{
		return GR_GENERIC;
	}

	if (!read_type(filesys, SPHERE_RADIUS_FILE, &radius))
	{
		GENERAL_WARNING("SphereMeshArchetype: load: no radius! invalid sphere file?");
	}

	U32 num_sides = 0;
	if (!read_type(filesys, SPHERE_SIDES_FILE, &num_sides))
	{
		GENERAL_WARNING("SphereMeshArchetype: load: no sides! invalid sphere file?");
		num_sides = 0;
	}

	if (num_sides != 0)
	{
		sides.resize(num_sides);

		for (U32 i = 0; i < num_sides; ++i)
		{
			char key[256];
			sprintf(key, SPHERE_MATERIAL_FILE_FORMAT, i);

			char material_name[SPHERE_MATERIAL_NAME_LEN];
			if (read_string(filesys, key, sizeof(material_name), material_name))
			{
				sides[i].material_name = _strlwr(material_name);
				sides[i].has_name = true;
			}
			else
			{
				GENERAL_WARNING("SphereMeshArchetype: load: material name not found! invalid sphere file?");
			}
		}

		material_library = library;
		hook_up();

		// An atmosphere makes the sphere that much bigger.
		IMaterial* atmosphere = (num_sides > SPHERE_ATMOSPHERE_SIDE) ? sides[SPHERE_ATMOSPHERE_SIDE].material : NULL;
		if (atmosphere != NULL)
		{
			char material_type[128];
			material_type[0] = 0;
			atmosphere->get_type(material_type, sizeof(material_type));

			if (strcmp(material_type, ATMOSPHERE_MATERIAL_TYPE) == 0)
			{
				U32 num_options = 0;
				atmosphere->get_num_material_options(&num_options);

				if (num_options > ATMOSPHERE_OPTION_SCALE)
				{
					MATERIAL_OPTION_VALUE scale = {};
					atmosphere->get_material_option_value(ATMOSPHERE_OPTION_SCALE, &scale);

					atmosphere_scale = scale.f;

					// Give back what a value of another type would own.
					switch (scale.type)
					{
					case MOV_STRING:
					case MOV_TEXTURE_NAME:
						if (scale.string != NULL)
						{
							HeapFree(GetProcessHeap(), 0, scale.string);
						}
						break;

					case MOV_COMPONENT:
						if (scale.component != NULL)
						{
							scale.component->Release();
						}
						break;
					}
				}
			}
		}
	}

	filesys->SetCurrentDirectory("..");

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Archetype operations
//--------------------------------------------------------------------------//

GENRESULT SphereMeshArchetype::clone(SphereMeshArchetype** out_archetype)
{
	unused(out_archetype);
	return GR_GENERIC;
}

GENRESULT SphereMeshArchetype::split(const Vector& plane_normal, float plane_d, U32 split_flags, SphereMeshArchetype** out_archetype_0, SphereMeshArchetype** out_archetype_1) const
{
	unused(plane_normal);
	unused(plane_d);
	unused(split_flags);
	unused(out_archetype_0);
	unused(out_archetype_1);
	return GR_GENERIC;
}

GENRESULT SphereMeshArchetype::create_instance(INSTANCE_INDEX inst_index, SphereMeshInstance** out_instance)
{
	*out_instance = NULL;

	SphereMeshInstance* instance = new SphereMeshInstance();

	// (initialize never fails; the original would leave the instance behind.)
	if (instance->initialize(this, inst_index) < GR_OK)
	{
		return GR_GENERIC;
	}

	*out_instance = instance;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Archetype queries
//--------------------------------------------------------------------------//

GENRESULT SphereMeshArchetype::get_bounding_box(float* out_box)
{
	if (!(radius >= 0.0))
	{
		memset(out_box, 0, 6 * sizeof(float));
		return GR_GENERIC;
	}

	const float extent = atmosphere_scale * radius;

	out_box[BBOX_MAX_X] = extent;
	out_box[BBOX_MIN_X] = -extent;
	out_box[BBOX_MAX_Y] = extent;
	out_box[BBOX_MIN_Y] = -extent;
	out_box[BBOX_MAX_Z] = extent;
	out_box[BBOX_MIN_Z] = -extent;

	return GR_OK;
}

// A radius that was never loaded (negative) is handed back as it is.
GENRESULT SphereMeshArchetype::get_bounding_sphere(Vector* out_center, float* out_radius)
{
	out_center->zero();

	if (!(radius >= 0.0f))
	{
		*out_radius = radius;
	}
	else
	{
		*out_radius = atmosphere_scale * radius;
	}

	return GR_OK;
}

GENRESULT SphereMeshArchetype::get_centroid(Vector* out_centroid)
{
	out_centroid->zero();
	return GR_OK;
}

U32 SphereMeshArchetype::get_num_mesh_faces(void)
{
	return 0;
}

U32 SphereMeshArchetype::get_num_mesh_vertices(void)
{
	return 0;
}
