#pragma once

#ifndef LANCER_CMN_MATERIALLIB_H
#define LANCER_CMN_MATERIALLIB_H

#include <vector>

/*
 * cmn/MaterialLib.h
 *
 * The register of the loaded model files' libraries ("MaterialLib::Load" in
 * its messages): one entry per file (by the CRC of its name), shared and
 * reference counted, holding what the file gave the texture library, the
 * material library, the material animations and the VMesh library. A file
 * that gives none of them is not kept. The register is locked while it
 * changes. The entry (MaterialLibEntry) is the unit's own; its users hold
 * pointers.
 */

struct IFileSystem;
struct MaterialLibEntry;

namespace Archetype
{
	struct MaterialLibRef;
}

// The libraries of a file, with a reference (null: no file name). 'id' is the
// largest texture size while the texture detail option is reduced: 0 loads
// no textures, below 0 means 128. 'activate' validates and updates the
// materials.
MaterialLibEntry* MaterialLib_Load(const char* file, bool activate, int id);

// The same from a file already open ('file' names the entry; null: the file
// gave nothing).
MaterialLibEntry* MaterialLib_LoadFrom(IFileSystem* fs, const char* file, bool activate, int id);

// The material libraries of a client archetype, activated, into 'loaded' (at
// most 'max', an error if there are more); the number loaded.
int MaterialLib_LoadList(const std::vector<Archetype::MaterialLibRef>* libs, MaterialLibEntry** loaded, unsigned int max);

// Validates and updates the entry's materials; 0 (-1: no entry).
int MaterialLib_Activate(MaterialLibEntry* lib);

// One reference less (the libraries go with the last); *lib null after. The
// references left (-1: no entry).
int MaterialLib_Release(MaterialLibEntry** lib);

// Unloads and forgets every entry; their number.
int MaterialLib_ReleaseAll();

// The texture and material animations of every library.
void MaterialLib_Update(float dt);

#endif // LANCER_CMN_MATERIALLIB_H
