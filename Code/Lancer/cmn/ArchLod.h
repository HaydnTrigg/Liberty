#pragma once

#ifndef LANCER_CMN_ARCHLOD_H
#define LANCER_CMN_ARCHLOD_H

#include <map>

#include <EngBase/IEngine.h>

/*
 * cmn/ArchLod.h
 *
 * The levels of detail of the client's archetypes. An archetype's section can
 * carry LODranges (the switch distances, at most MAX_LODS levels) and
 * MinSpecLOD, for every part or, in an [LOD] block, for the part named by
 * "obj". When the archetype is loaded the ranges are handed to the render
 * manager (DALib::Renderer) for every part of the model, scaled by the
 * options' LOD scale and turned into view-width units (tan 35 degrees). The
 * client archetypes (cmn/CliArch.h) read, copy, free and apply them;
 * instances can be forced to a level and put back (the HUD's target view).
 */

class INI_Reader;

const int MAX_LODS = 8;

// The ranges of one part, or of every part (a list).
struct LodRanges
{
	LodRanges() : crc(0), used(false), minSpecLod(1), next(nullptr)
	{
		for (float& range : ranges)
		{
			range = -1.0f;
		}
	}

	// Copies the switch distances of 'src' (if any) into every entry of the
	// list, then hands the list to the parts of 'arch'. 'flag' is the render
	// archetype flag set on every part (the client archetypes pass true for
	// ships and solars). Returns the largest switch distance (-1: none).
	float Apply(ARCHETYPE_INDEX arch, const LodRanges* src, bool flag);

	float ranges[MAX_LODS + 1];		// the switch distances, ended by a negative one
	unsigned long crc;				// the part's name ("obj"); 0: every part
	bool used;						// a part of the model took the entry
	int minSpecLod;					// MinSpecLOD (1; 0 with two ranges or fewer)
	LodRanges* next;
};

// The options' settings: start every archetype at its MinSpecLOD, the scale
// of the switch distances (1).
void ArchLod_SetOptions(bool minSpec, float scale);

// The LOD scale through 'scale' (if not null); whether MinSpecLOD is used.
bool ArchLod_GetOptions(float* scale);

// lods->Apply(arch, src, flag).
float ArchLod_Apply(ARCHETYPE_INDEX arch, LodRanges* lods, const LodRanges* src, bool flag);

// LODranges / MinSpecLOD of an archetype section (either creates *lod); false
// for any other value.
bool ArchLod_ReadValue(INI_Reader& ini, LodRanges** lod);

// The values of an [LOD] block; an entry with switch distances goes in front
// of the list.
bool ArchLod_ReadSection(INI_Reader& ini, LodRanges** list);

// Deletes the list (*list null after).
void ArchLod_Free(LodRanges** list);

// Frees *list and makes it a copy of 'src'.
void ArchLod_Copy(LodRanges** list, const LodRanges* src);

// Forces the instance and its children to a level (at most the last level
// each has; a child may get one more), keeping their current levels in
// 'saved' (if not null). Returns the highest last level found.
int ArchLod_SetInstanceLod(INSTANCE_INDEX inst, int lod, std::map<INSTANCE_INDEX, int>* saved);

// Gives the instances in 'saved' back their levels ('inst' is not used).
void ArchLod_RestoreInstanceLods(INSTANCE_INDEX inst, const std::map<INSTANCE_INDEX, int>& saved);

#endif // LANCER_CMN_ARCHLOD_H
