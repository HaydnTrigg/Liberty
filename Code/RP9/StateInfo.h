#pragma once
#ifndef __STATEINFO_H__
#define __STATEINFO_H__

#include "typedefs.h"

#include <map>

/*
 * StateInfo.h
 *
 * One entry of the render pipeline's state tables: the render states, the
 * texture stage states of each stage, the pipeline states and the device
 * abilities. An entry names the state (its key in the [RenderPipeline]
 * section of the profile) and holds its compile time default and the run time
 * default the profile gave it.
 */

struct RPSTATEINFO
{
	RPSTATEINFO(U32 _e = 0, const char* _k = NULL, U32 _ct = 0, U32 _rt = 0, bool _valid = false)
	{
		set(_e, _k, _ct, _rt, _valid);
	}

	const char* key_name;
	U32 enum_value;
	U32 ct_default_value;	// compile time default
	U32 rt_default_value;	// run time default (the profile's value, else the compile time default)
	bool valid;

	bool is_valid(void) const
	{
		return valid;
	}

	void set(U32 _e, const char* _k, U32 _ct, U32 _rt, bool _valid)
	{
		enum_value = _e;
		key_name = _k;
		ct_default_value = _ct;
		rt_default_value = _rt;
		valid = _valid;
	}
};

typedef std::map<U32, RPSTATEINFO> RenderStateArray;
typedef std::map<U32, RPSTATEINFO> PipelineStateArray;
typedef std::map<U32, RPSTATEINFO> TextureStageStateArray;
typedef std::map<U32, RPSTATEINFO> AbilitiesArray;

#endif // __STATEINFO_H__
