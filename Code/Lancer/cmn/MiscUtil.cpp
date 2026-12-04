#include <stdlib.h>
#include <wchar.h>

#include <algorithm>
#include <vector>

#include <Common/Archetype.h>
#include <Common/Common.h>
#include <Common/FmtStr.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/Reputation.h>
#include <Common/Universe.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>
#include <ReadFile/FileSys.h>
#include <RendComp/ICamera.h>
#include <Shading/IMaterialLibrary.h>
#include <Shading/ITextureLibrary.h>
#include <x86math/3dMath.h>

#include "cmn/MaterialLib.h"
#include "cmn/MiscUtil.h"
#include "cmn/ResourceString.h"
#include "nn/NN_Inventory.h"
#include "space/ModelAnimations.h"

/*
 * cmn/MiscUtil.cpp
 *
 * The client's helpers for model files, texture and material libraries, the
 * visibility of a sphere for a camera and the strings of the resource DLLs,
 * and FmtStr::sprintf: the client fills a FmtStr's values into its string
 * resource (Common.dll declares the member but leaves it to the client, which
 * has the resource DLLs).
 */

using namespace FmtStrIds;

// A string resource appended at *dst; the buffer ends at end.
void AppendResourceString(unsigned short** dst, unsigned short* end, unsigned int id)
{
	const int length = LoadResourceString(resourceModule, id, reinterpret_cast<wchar_t*>(*dst), static_cast<int>(end - *dst));
	if (!length)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Failed to load ids: %u", __FILE__, __LINE__, id);
	}

	*dst += length;

	// A full buffer keeps its last character for the terminator.
	if (end == *dst)
	{
		--*dst;
		**dst = 0;
		++*dst;
	}
}

namespace
{
	// The name of a reputation: a faction member without one gets the name
	// made from its name parts (the second one formatted). Appended at *dst;
	// the buffer ends at end.
	void AppendReputationName(int rep, unsigned short** dst, unsigned short* end)
	{
		FmtStr first;
		FmtStr last;
		const unsigned short* name;
		Reputation::Vibe::GetName(rep, first, last, name);

		unsigned short buffer[24];
		if (name == nullptr || *name == 0)
		{
			last.sprintf(buffer, 24);
			Reputation::Vibe::SetName(rep, first, last, buffer);
			name = buffer;
		}

		// As much of the name as fits before the terminator.
		const size_t length = (std::min)(wcslen(reinterpret_cast<const wchar_t*>(name)), static_cast<size_t>(end - *dst - 1));
		wmemcpy(reinterpret_cast<wchar_t*>(*dst), reinterpret_cast<const wchar_t*>(name), length);
		*dst += length;
		**dst = 0;
	}
}

INSTANCE_INDEX LoadModelInstance(const char* file, IFileSystem* parent, ModelAnimations* animations, int reserved,
	const std::vector<Archetype::MaterialLibRef>* libs, std::vector<MaterialLibEntry*>* loaded, ARCHETYPE_INDEX* archetype)
{
	INSTANCE_INDEX instance = INVALID_INSTANCE_INDEX;
	const ARCHETYPE_INDEX arch = DALib::Engine->get_archetype_by_name(PartName(file));
	if (arch != INVALID_ARCHETYPE_INDEX)
	{
		// Loaded already: an instance, and the animation scripts read again.
		if (archetype)
		{
			*archetype = arch;
		}

		instance = DALib::Engine->create_instance2(arch, nullptr);
		DALib::Engine->release_archetype(arch);
		if (animations)
		{
			IFileSystem* fs;
			DAEngine_create_filesystem(file, &fs, nullptr);
			animations->set_scripts(DALib::Anim->create_script_set_arch(fs));
			DAEngine_release_filesystem(&fs);
		}

		return instance;
	}

	IFileSystem* fs;
	DAEngine_create_filesystem(file, &fs, nullptr);
	if (!fs)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: file (%s) does not exist.", __FILE__, __LINE__, file);
		return instance;
	}

	// (The archetype is not loaded here: the shipped code passes its -1 as the size.)
	MaterialLibEntry* lib = MaterialLib_LoadFrom(fs, file, true, -1);
	MaterialLibEntry* libList[5];
	const int count = MaterialLib_LoadList(libs, libList, 5);

	ARCHETYPE_INDEX loadedArch;
	const bool ok = Archetype::Load(fs, &loadedArch, nullptr);
	if (!ok)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: couldnt load archetype (%s) .", __FILE__, __LINE__, file);
	}
	else
	{
		if (archetype)
		{
			*archetype = loadedArch;
		}

		instance = DALib::Engine->create_instance2(loadedArch, nullptr);
		DALib::Engine->release_archetype(loadedArch);
		if (animations)
		{
			animations->set_scripts(DALib::Anim->create_script_set_arch(fs));
		}
	}

	DAEngine_release_filesystem(&fs);

	if (ok && loaded)
	{
		loaded->push_back(lib);
		for (int i = 0; i < count; i++)
		{
			loaded->push_back(libList[i]);
		}
	}
	else
	{
		MaterialLib_Release(&lib);
		for (int i = 0; i < count; i++)
		{
			MaterialLib_Release(&libList[i]);
		}
	}

	return instance;
}

const unsigned short* LoadResourceStringCopy(unsigned short** copy, unsigned int id)
{
	wchar_t buffer[1024];
	if (LoadResourceString(resourceModule, id, buffer, 1024) == 0)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Failed to find string resource %d\n", __FILE__, __LINE__, id);
	}

	return malloc_wstrcpy(copy, reinterpret_cast<const unsigned short*>(buffer));
}

int LoadTextureLibrary(const char* file)
{
	IFileSystem* fs;
	U32 library = static_cast<U32>(-1);
	DAEngine_create_filesystem(file, &fs, "UTF");
	DALib::TextureLib->load_library(fs, &library);
	DAEngine_release_filesystem(&fs);
	return library;
}

GENRESULT ReleaseTextureLibrary(int library)
{
	return DALib::TextureLib->free_library(library);
}

int LoadMaterialLibrary(const char* file)
{
	IFileSystem* fs;
	U32 library = static_cast<U32>(-1);
	DAEngine_create_filesystem(file, &fs, nullptr);
	DALib::MaterialLib->load_library(fs, &library);
	DALib::MaterialLib->verify_library(library, 0, 1.0f);
	DALib::MaterialLib->update_library(library, 0.0f);
	DAEngine_release_filesystem(&fs);
	return library;
}

bool IsVisible(ICamera* camera, const Vector& position, float radius)
{
	const Vector view = camera->get_inverse_transform().rotate_translate(position);
	return camera->object_visibility(view, radius) >= VS_PARTIALLY_VISIBLE;
}

// The string resource strid with the values filled in. A value is written
// %<type><index>[v<variant>]: s a string resource, d a number, S a system, B
// a base, R a reputation (a character's name), F a faction, G a good, N a
// nav marker, Z a zone (or a cell of the map grid), ! a nested FmtStr, I / L
// an installation / loot description. Returns the characters written.
int FmtStr::sprintf(unsigned short* buffer, int count) const
{
	unsigned short* const start = buffer;
	unsigned short* const end = buffer + count;
	if (end == buffer)
	{
		return 0;
	}

	*buffer = 0;
	if (strid == 0)
	{
		return 0;
	}

	wchar_t format[4096];
	LoadResourceString(resourceModule, strid, format, 4096);

	const wchar_t* p = format;
	bool percent = false;
	bool tooLong = true;
	while (buffer < end)
	{
		const wchar_t c = *p;
		if (c == 0)
		{
			tooLong = false;
			break;
		}

		p++;
		if (c == '%')
		{
			percent = true;
			continue;
		}

		if (!percent)
		{
			*buffer++ = c;
			if (buffer == end)
			{
				tooLong = false;
				break;
			}

			*buffer = 0;
			continue;
		}

		// The value's index (at most 63 digits) and its variant.
		percent = false;
		wchar_t digits[64];
		unsigned int n = 0;
		while (*p >= '0' && *p <= '9')
		{
			digits[n++] = *p;
			if (n >= 63)
			{
				break;
			}

			p++;
		}

		digits[n] = 0;
		const unsigned char index = static_cast<unsigned char>(_wtoi(digits));

		int variant = -1;
		if (*p == 'v')
		{
			const char v = static_cast<char>(p[1]);
			if (v >= '0' && v <= '9')
			{
				p += 2;
				variant = v - '0';
			}
		}

		const Val* val = find_val(index, c);
		if (val == nullptr)
		{
			continue;
		}

		const unsigned int value = static_cast<unsigned int>(reinterpret_cast<uintptr_t>(val->value));
		switch (c)
		{
		case 's':
			if (value != IDS_NONE)
			{
				AppendResourceString(&buffer, end, value);
			}
			break;

		case 'd':
			{
				wchar_t number[NUMBER_LENGTH];
				FormatNumber(number, static_cast<int>(value), IDS_NUMBER_PREFIX);
				const size_t length = wcslen(number);
				if (buffer + length < end)
				{
					wcscat(reinterpret_cast<wchar_t*>(buffer), number);
					buffer += length;
				}
			}
			break;

		case 'S':
			if (const Universe::ISystem* system = Universe::get_system(value))
			{
				AppendResourceString(&buffer, end, system->get_name());
			}
			break;

		case 'B':
			if (Universe::IBase* base = Universe::get_base(value))
			{
				AppendResourceString(&buffer, end, base->get_name());
			}
			break;

		case 'R':
			AppendReputationName(static_cast<int>(value), &buffer, end);
			break;

		case 'F':
			{
				const unsigned int id = Reputation::get_name(value);
				if (id == static_cast<unsigned int>(-1))
				{
					break;
				}

				if (variant < 0)
				{
					AppendResourceString(&buffer, end, id);
				}
				else if (id - IDS_FACTION_FIRST < FACTION_COUNT)
				{
					AppendResourceString(&buffer, end, FACTION_COUNT * variant + (id - IDS_FACTION_FIRST) + IDS_FACTION_VARIANTS);
				}
			}
			break;

		case 'G':
			if (const GoodInfo* good = GoodList::find_by_id(value))
			{
				AppendResourceString(&buffer, end, good->idsName);
			}
			break;

		case 'N':
			if (val->value)
			{
				AppendResourceString(&buffer, end, static_cast<const NavMarker*>(val->value)->idsName);
			}
			break;

		case 'Z':
			{
				// A zone's name, else the cell of the map grid ("Sector"
				// with the column and the row).
				const Universe::IZone* zone = Universe::get_zone(value);
				if (zone != nullptr)
				{
					const unsigned int name = zone->get_name();
					if (variant < 0)
					{
						AppendResourceString(&buffer, end, name);
					}
					else if (name - IDS_ZONE_FIRST < ZONE_COUNT)
					{
						AppendResourceString(&buffer, end, 200 * variant + (name - IDS_ZONE_FIRST) + IDS_ZONE_VARIANTS);
					}
				}
				else if (value < MAP_GRID_CELLS)
				{
					const unsigned int row = ((value >> 3) & 7) + IDS_GRID_LETTERS;
					const unsigned int column = (value & 7) + IDS_GRID_DIGITS;
					AppendResourceString(&buffer, end, variant < 0 ? IDS_SECTOR : 200 * variant + IDS_SECTOR_VARIANTS);
					AppendResourceString(&buffer, end, IDS_SPACE);
					AppendResourceString(&buffer, end, column);
					AppendResourceString(&buffer, end, row);
				}
			}
			break;

		case '!':
			if (val->value)
			{
				const FmtStr* nested = static_cast<const FmtStr*>(val->value);
				buffer += nested->sprintf(buffer, static_cast<int>(end - buffer));
			}
			break;

		case 'I':
			if (value < DESCRIPTION_COUNT)
			{
				const int v = variant > 0 ? variant : 0;
				AppendResourceString(&buffer, end, DESCRIPTION_COUNT * v + value + IDS_INSTALLATIONS);
			}
			break;

		case 'L':
			if (value < DESCRIPTION_COUNT)
			{
				const int v = variant > 0 ? variant : 0;
				AppendResourceString(&buffer, end, DESCRIPTION_COUNT * v + value + IDS_LOOT);
			}
			break;
		}
	}

	if (tooLong)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: FmtStr::sprintf(): mad_lib %u (%S) was too long, please shorten", __FILE__, __LINE__, strid, start);
	}

	if (buffer >= end)
	{
		buffer = end - 1;
	}

	*buffer = 0;
	return static_cast<int>(buffer - start);
}
