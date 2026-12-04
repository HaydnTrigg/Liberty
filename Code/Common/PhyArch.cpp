#include <string.h>

#include <map>

#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <ReadFile/FileSys.h>

#include "CommonInternal.h"
#include "PhyArch.h"
#include "PhySysIVP.h"

/*
 * PhyArch.cpp
 *
 * The physical parts of an archetype: Archetype::Root keeps a map of them by
 * part id, filled from the archetype's .sur file by LoadSurfaces. A part is
 * the IVP compact surface of its collision geometry, its extents and the
 * hardpoints that belong to it. GetDefaultPart builds one unit pyramid for
 * the archetypes without a surface.
 */

namespace
{
	// The .sur format version LoadSurfaces reads.
	const float SUR_VERSION = 2.0f;

	// The part GetDefaultPart hands out, built on first use.
	PhyArch::Part default_part;
}

PhyArch::Part::Part() : fixed(true), surface(nullptr)
{
}

PhyArch::Part::~Part()
{
	if (surface)
	{
		ivp_free_aligned(surface);
	}
}

// An empty part, as the constructor leaves it (the extents zero).
void PhyArch::Part::clear()
{
	fixed = true;
	P_FREE_ALIGNED(surface);
	extentsMin.zero();
	extentsMax.zero();
	hardpoints.clear();
}

// Frees the surface and copies the other's (a new block of its byte size).
PhyArch::Part& PhyArch::Part::operator=(const Part& other)
{
	P_FREE_ALIGNED(surface);
	fixed = other.fixed;
	extentsMin = other.extentsMin;
	extentsMax = other.extentsMax;
	hardpoints = other.hardpoints;
	if (other.surface)
	{
		surface = static_cast<IVP_Compact_Surface*>(ivp_malloc_aligned(other.surface->byte_size, 16));
		memcpy(surface, other.surface, other.surface->byte_size);
	}
	return *this;
}

// Reads a .sur file into the parts: "vers" 2.0, then per part its id, the
// number of chunks and the chunks - "surf" (the compact surface, its size
// first), "exts" (the extents), "!fxd" (the part is not fixed), "hpid" (the
// hardpoints of the part). The end of the file ends it; a second part of an
// id replaces the first one's data.
bool PhyArch::LoadSurfaces(const char* file, std::map<unsigned int, Part>& parts)
{
	COMPTR<IFileSystem> sur;
	DAFILEDESC desc(file);
	desc.lpImplementation = "DOS";
	if (DALib::Data->CreateInstance(&desc, sur) != GR_OK)
	{
		return false;
	}

	DWORD bytes_read;
	char header[5];
	if (!sur->ReadFile(0, header, 4, &bytes_read) || bytes_read != 4)
	{
		return false;
	}
	header[4] = '\0';

	float version = 1.0f;
	if (_stricmp(header, "vers") == 0)
	{
		if (!sur->ReadFile(0, &version, sizeof(version), &bytes_read) || bytes_read != 4)
		{
			return false;
		}
	}
	if (version != SUR_VERSION)
	{
		COMMON_WARNING("%s uses old format, must be rebuilt to version %f.  Non-ignorable.", file, SUR_VERSION);
		return false;
	}

	while (true)
	{
		unsigned int id;
		if (!sur->ReadFile(0, &id, sizeof(id), &bytes_read) || bytes_read != 4)
		{
			return true;
		}

		const auto inserted = parts.insert(std::pair<const unsigned int, Part>(id, Part()));
		Part& part = inserted.first->second;
		if (!inserted.second)
		{
			COMMON_ERROR("Error reading %s. Duplicate part ids: %u. Second used.", file, id);
			part.clear();
		}

		int count;
		sur->ReadFile(0, &count, sizeof(count), &bytes_read);
		for (int i = 0; i < count; i++)
		{
			char type[5];
			sur->ReadFile(0, type, 4, &bytes_read);
			type[4] = '\0';
			if (_stricmp(type, "surf") == 0)
			{
				int size;
				sur->ReadFile(0, &size, sizeof(size), &bytes_read);
				void* data = ivp_malloc_aligned(size, 16);
				sur->ReadFile(0, data, size, &bytes_read);
				part.surface = static_cast<IVP_Compact_Surface*>(data);
			}
			else if (_stricmp(type, "exts") == 0)
			{
				sur->ReadFile(0, &part.extentsMin, sizeof(Vector), &bytes_read);
				sur->ReadFile(0, &part.extentsMax, sizeof(Vector), &bytes_read);
			}
			else if (_stricmp(type, "!fxd") == 0)
			{
				part.fixed = false;
			}
			else if (_stricmp(type, "hpid") == 0)
			{
				int hardpoints;
				sur->ReadFile(0, &hardpoints, sizeof(hardpoints), &bytes_read);
				for (int j = 0; j < hardpoints; j++)
				{
					unsigned int hardpoint = 0;
					sur->ReadFile(0, &hardpoint, sizeof(hardpoint), &bytes_read);
					part.hardpoints.insert(hardpoint);
				}
			}
			else
			{
				COMMON_ERROR("File(%s) Part(%u) contains unrecognized info type. Aborting.", file, id);
				return false;
			}
		}
	}
}

// A pyramid of unit size (its square base at z = +0.5, its apex at
// z = -0.5) as one convex ledge, its extents the unit cube.
const PhyArch::Part* PhyArch::GetDefaultPart()
{
	if (!default_part.surface)
	{
		IVP_U_Point p[5];
		p[0].set(-0.5f, -0.5f, 0.5f);
		p[1].set(0.5f, -0.5f, 0.5f);
		p[2].set(0.5f, 0.5f, 0.5f);
		p[3].set(-0.5f, 0.5f, 0.5f);
		p[4].set(0.0f, 0.0f, -0.5f);
		IVP_U_Vector<IVP_U_Point> points;
		for (IVP_U_Point& point : p)
		{
			points.add(&point);
		}

		IVP_SurfaceBuilder_Ledge_Soup builder;
		builder.insert_ledge(IVP_SurfaceBuilder_Pointsoup::convert_pointsoup_to_compact_ledge(&points));
		IVP_Template_Surbuild_LedgeSoup templ;
		templ.build_root_convex_hull = IVP_FALSE;
		templ.free_input_compact_ledges = IVP_TRUE;
		templ.link_to_input_compact_ledges = IVP_FALSE;
		templ.merge_points = IVP_SLMP_MERGE_AND_REALLOCATE;
		default_part.surface = builder.compile(&templ);
		default_part.extentsMin = Vector(-0.5f, -0.5f, -0.5f);
		default_part.extentsMax = Vector(0.5f, 0.5f, 0.5f);
	}
	return &default_part;
}
