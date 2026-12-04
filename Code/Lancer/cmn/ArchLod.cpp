#include <Common/INI_Reader.h>
#include <Core/TempStr.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <RendComp/IRenderer.h>

#include "cmn/ArchLod.h"

/*
 * cmn/ArchLod.cpp
 *
 * The levels of detail of the client's archetypes: the switch distances of
 * the archetype's sections handed to the render manager for every part of
 * its model, and the levels of instances forced and put back.
 */

static bool useMinSpecLod = false;		// start every archetype at its MinSpecLOD
static float lodScale = 1.0f;			// scales the switch distances

// The switch distances are handed to the render manager in view-width units:
// times tan 35 degrees (half the default 70 degree field of view).
static const double TAN_35_DEGREES = 0.700208;

// Ranges this far that the LOD scale would push further are not scaled.
static const float FAR_RANGE_LIMIT = 15000.0f;

// What the part callback needs.
struct LodCallbackData
{
	LodRanges* lods;		// the archetype's list
	float maxRange;			// the largest switch distance handed out (-1: none)
	U32 flags;				// the archetype flags of every part
	int topLod;				// the levels below are switched off (MinSpecLOD)
	float scale;			// lodScale
};

// One part of the archetype (parent -1 for a simple archetype). Always goes
// on.
static bool __cdecl LodCallback(ARCHETYPE_INDEX parent, ARCHETYPE_INDEX part, const JointInfo*, void* user)
{
	S32 count = 0;
	DALib::Renderer->get_archetype_num_lods(part, &count);
	if (count == 0)
	{
		return true;
	}

	const char* name = DALib::Engine2->get_archetype_part_name2(parent, part);
	if (name == nullptr)
	{
		name = "Root";
	}

	if (count > MAX_LODS)
	{
		static bool reported = false;
		if (!reported)
		{
			reported = true;
			const TempStr text("number of lods(%d) in mesh exceeded max lods(%d) for %s", count, MAX_LODS, name);
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, static_cast<const char*>(text));
		}
		count = MAX_LODS;
	}

	// The part's own entry, else the entry for every part.
	const unsigned long crc = DACOM_CRC::GetCRC32(name);
	LodCallbackData* data = static_cast<LodCallbackData*>(user);
	LodRanges* lod;
	for (lod = data->lods; lod != nullptr; lod = lod->next)
	{
		if (lod->crc == 0 || crc == lod->crc)
		{
			break;
		}
	}
	if (lod == nullptr)
	{
		return true;
	}

	data->lods->used = true;
	lod->used = true;

	float nearRange = static_cast<float>(lod->ranges[0] * data->scale * TAN_35_DEGREES);
	int top = data->topLod;
	if (top > count)
	{
		top = count;
	}
	const float farthest = lod->ranges[count];
	const bool limit = farthest < FAR_RANGE_LIMIT && lodScale * farthest > FAR_RANGE_LIMIT;

	// The levels below MinSpecLOD are switched off.
	int i;
	for (i = 0; i < top; i++)
	{
		if (lod->ranges[i + 1] < 0.0f)
		{
			GENERAL_WARNING("top lod specified more than the number of lods in the file???");
			break;
		}
		DALib::Renderer->set_archetype_lod_range(part, i, 0.0f, 0.0f);
	}

	if (i < count)
	{
		if (lod->ranges[i] > data->maxRange)
		{
			data->maxRange = lod->ranges[i];
		}

		for (; i < count && lod->ranges[i + 1] >= 0.0f; i++)
		{
			float range = lod->ranges[i + 1];
			if (limit && range * data->scale > FAR_RANGE_LIMIT)
			{
				range = i + FAR_RANGE_LIMIT;
			}
			const float farRange = static_cast<float>(TAN_35_DEGREES * range);
			if (range > data->maxRange)
			{
				data->maxRange = range;
			}
			DALib::Renderer->set_archetype_lod_range(part, i, nearRange, farRange);
			DALib::Renderer->set_archetype_flags(part, static_cast<U32>(-1), data->flags);
			nearRange = farRange;
		}
	}

	return true;
}

float LodRanges::Apply(ARCHETYPE_INDEX arch, const LodRanges* src, bool flag)
{
	if (src != nullptr && src != this)
	{
		for (LodRanges* lod = this; lod != nullptr; lod = lod->next)
		{
			int i;
			for (i = 0; i < MAX_LODS && src->ranges[i] >= 0.0f; i++)
			{
				lod->ranges[i] = src->ranges[i];
			}
			lod->ranges[i] = -1.0f;
		}
	}

	if (arch == INVALID_ARCHETYPE_INDEX)
	{
		return -1.0f;
	}

	LodCallbackData data;
	data.lods = this;
	data.maxRange = -1.0f;
	data.flags = flag ? RENDER_ARCH_FLAG_UNKNOWN0 : 0;
	data.topLod = useMinSpecLod ? minSpecLod : 0;
	data.scale = lodScale;

	if (DALib::Engine->is_archetype_compound(arch))
	{
		DALib::Engine->enumerate_archetype_parts(arch, LodCallback, &data);
	}
	else
	{
		LodCallback(INVALID_ARCHETYPE_INDEX, arch, nullptr, &data);
	}
	return data.maxRange;
}

void ArchLod_SetOptions(bool minSpec, float scale)
{
	useMinSpecLod = minSpec;
	lodScale = scale;
}

bool ArchLod_GetOptions(float* scale)
{
	if (scale != nullptr)
	{
		*scale = lodScale;
	}
	return useMinSpecLod;
}

float ArchLod_Apply(ARCHETYPE_INDEX arch, LodRanges* lods, const LodRanges* src, bool flag)
{
	return lods->Apply(arch, src, flag);
}

bool ArchLod_ReadValue(INI_Reader& ini, LodRanges** lod)
{
	if (ini.is_value("LODranges"))
	{
		if (*lod == nullptr)
		{
			*lod = new LodRanges;
		}

		int i;
		for (i = 0; !ini.is_value_empty(i) && i < MAX_LODS; i++)
		{
			(*lod)->ranges[i] = ini.get_value_float(i);
		}
		(*lod)->ranges[i] = -1.0f;
		if (i <= 2)
		{
			(*lod)->minSpecLod = 0;
		}
		return true;
	}

	if (ini.is_value("MinSpecLOD"))
	{
		if (*lod == nullptr)
		{
			*lod = new LodRanges;
		}

		(*lod)->minSpecLod = ini.get_value_int(0);
		return true;
	}

	return false;
}

bool ArchLod_ReadSection(INI_Reader& ini, LodRanges** list)
{
	bool result = false;
	LodRanges* lod = nullptr;

	while (ini.read_value())
	{
		if (ini.is_value("obj"))
		{
			// A second "obj" replaces the entry before it.
			delete lod;
			lod = new LodRanges;
			lod->crc = DACOM_CRC::GetCRC32(ini.get_value_string());
		}
		else
		{
			result = ArchLod_ReadValue(ini, &lod);
		}
	}

	if (lod != nullptr)
	{
		if (lod->ranges[0] < 0.0f)
		{
			delete lod;
		}
		else
		{
			lod->next = *list;
			*list = lod;
		}
	}

	return result;
}

void ArchLod_Free(LodRanges** list)
{
	LodRanges* lod = *list;
	while (lod != nullptr)
	{
		LodRanges* next = lod->next;
		delete lod;
		lod = next;
	}
	*list = nullptr;
}

void ArchLod_Copy(LodRanges** list, const LodRanges* src)
{
	ArchLod_Free(list);

	for (; src != nullptr; src = src->next)
	{
		*list = new LodRanges(*src);
		list = &(*list)->next;
	}
}

// Forces one instance to a level (at most 'extra' past its last one); its
// current level is kept in 'saved'. Its last level.
static int SetLod(INSTANCE_INDEX inst, int lod, int extra, std::map<INSTANCE_INDEX, int>* saved)
{
	S32 current;
	if (saved != nullptr && DALib::Renderer->get_instance_lod(inst, &current) >= GR_OK)
	{
		(*saved)[inst] = current;
	}

	S32 count = 0;
	DALib::Renderer->get_instance_num_lods(inst, &count);
	const int last = count > 0 ? count - 1 : 0;
	DALib::Renderer->set_instance_lod(inst, lod > last + extra ? last + extra : lod);
	return last;
}

int ArchLod_SetInstanceLod(INSTANCE_INDEX inst, int lod, std::map<INSTANCE_INDEX, int>* saved)
{
	int maxLod = 0;

	if (inst != INVALID_INSTANCE_INDEX)
	{
		maxLod = SetLod(inst, lod, 0, saved);

		// As shipped: a child may go one level past its last ("none").
		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(inst, 0, INVALID_INSTANCE_INDEX);
			child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(inst, 0, child))
		{
			const int last = SetLod(child, lod, 1, saved);
			if (last > maxLod)
			{
				maxLod = last;
			}
		}
	}

	return maxLod;
}

void ArchLod_RestoreInstanceLods(INSTANCE_INDEX, const std::map<INSTANCE_INDEX, int>& saved)
{
	for (const auto& [part, level] : saved)
	{
		S32 count = 0;
		DALib::Renderer->get_instance_num_lods(part, &count);
		const int last = count > 0 ? count - 1 : 0;
		DALib::Renderer->set_instance_lod(part, level > last ? last : level);
	}
}
