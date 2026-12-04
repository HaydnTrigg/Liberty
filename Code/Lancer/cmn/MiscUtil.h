#pragma once

#ifndef LANCER_CMN_MISCUTIL_H
#define LANCER_CMN_MISCUTIL_H

#include <vector>

#include <Core/genresult.h>
#include <EngBase/IEngine.h>

/*
 * cmn/MiscUtil.h
 *
 * The client's helpers for model files (an engine instance with its
 * archetype's material libraries and animation scripts), texture and material
 * libraries, the visibility of a sphere for a camera and the strings of the
 * resource DLLs. The unit also defines FmtStr::sprintf (<Common/FmtStr.h>:
 * the client fills a FmtStr's values into its string resource).
 */

class Vector;
struct ICamera;
struct IFileSystem;
struct MaterialLibEntry;
struct ModelAnimations;

namespace Archetype
{
	struct MaterialLibRef;
}

// An instance of a model file: its archetype (loaded, with the file's material
// libraries and 'libs', if it is not loaded yet) through 'archetype' (if not
// null), its animation scripts into 'animations' (if not null). The libraries
// loaded go to 'loaded'; without it they are released at once. 'reserved' is
// not used. -1 on failure.
INSTANCE_INDEX LoadModelInstance(const char* file, IFileSystem* parent, ModelAnimations* animations, int reserved,
	const std::vector<Archetype::MaterialLibRef>* libs, std::vector<MaterialLibEntry*>* loaded, ARCHETYPE_INDEX* archetype);

// A string of the resource DLLs copied into *copy (malloc_wstrcpy: the caller
// frees it with malloc_wstrfree); returns *copy. An error if there is none.
const unsigned short* LoadResourceStringCopy(unsigned short** copy, unsigned int id);

// The string resources the values of a FmtStr are written with (FmtStr::sprintf,
// the story star's log). A faction's and a zone's name have variants (the forms
// of the name a sentence needs) in blocks of 100 / 200 strings, one block per
// variant.
namespace FmtStrIds
{
	inline constexpr unsigned int IDS_FACTION_FIRST = 196846;		// the factions' names
	inline constexpr unsigned int FACTION_COUNT = 100;
	inline constexpr unsigned int IDS_FACTION_VARIANTS = 328680;
	inline constexpr unsigned int IDS_ZONE_FIRST = 261208;			// the zones' names
	inline constexpr unsigned int ZONE_COUNT = 199;
	inline constexpr unsigned int IDS_ZONE_VARIANTS = 331681;		// a zone's variant: IDS_ZONE_VARIANTS + 200 * variant + its index
	inline constexpr unsigned int IDS_SECTOR_VARIANTS = 331680;	// the word "sector" in the variants' blocks
	inline constexpr unsigned int IDS_SECTOR = 13083;				// "Sector"
	inline constexpr unsigned int IDS_SPACE = 1;					// " "
	inline constexpr unsigned int IDS_GRID_LETTERS = 1286;			// "A" - "H": the map grid's columns
	inline constexpr unsigned int IDS_GRID_DIGITS = 1300;			// "0" - "9" (the map grid's rows from "1")
	inline constexpr unsigned int MAP_GRID_CELLS = 64;				// a zone id below it is a cell of the map grid
	inline constexpr unsigned int IDS_INSTALLATIONS = 329680;		// I: an installation's description, 100 per variant
	inline constexpr unsigned int IDS_LOOT = 330680;				// L: a loot description, 100 per variant
	inline constexpr unsigned int DESCRIPTION_COUNT = 100;
	inline constexpr unsigned int IDS_NONE = 2;					// s: a string resource that is left out

	// The string resource FormatNumber writes before a number of %d (empty
	// in the shipped resources), and the length of a buffer for both: the
	// prefix FormatNumber loads (255 characters with the terminator) and the
	// number ("2,147,483,647").
	inline constexpr int IDS_NUMBER_PREFIX = 31;
	inline constexpr int NUMBER_LENGTH = 255 + 16;
}

// A string resource appended at *dst, *dst moved past it; the buffer ends at
// end (a full buffer keeps its last character for the terminator). A warning
// when the string does not load.
void AppendResourceString(unsigned short** dst, unsigned short* end, unsigned int id);

// The texture library of a file; its id.
int LoadTextureLibrary(const char* file);

GENRESULT ReleaseTextureLibrary(int library);

// The material library of a file, validated and updated; its id (-1: none).
int LoadMaterialLibrary(const char* file);

// The sphere is at least partly visible to the camera.
bool IsVisible(ICamera* camera, const Vector& position, float radius);

#endif // LANCER_CMN_MISCUTIL_H
