#pragma once

#ifndef __ANIM_H
#define __ANIM_H

#include <map>
#include <set>
#include <string>
#include <vector>

#include "EngBase.h"
#include "IAnim.h"
#include "ChannelObject.h"
#include "MotionList.h"

/*
 * Anim.h
 *
 * The scripts of the animation system: a script archetype is a set of
 * channel archetypes, each with the names of the parts it is to drive; a
 * script is that set playing on one compound object.
 *
 * Ported from the shipped engbase.dll (dalibs Src/Anim/Anim.h). Against the
 * Conquest files scripts and parts are found by the CRCs of their names, and
 * only the layout with one directory per script is read.
 */

using namespace Animation;

class Script;

//the instances that no channel may be mapped to (IAnimation2::exclude_instance)
typedef std::set<INSTANCE_INDEX> INSTANCE_SET;

extern INSTANCE_SET ExcludedInstances;

GENRESULT EnumScripts (SCRIPT_ENUM_CALLBACK, IFileSystem* fs, void* misc=0);

//EMAURER describes a mapping from a joint to the channel archetype that is to drive it.
struct ChannelMapping
{
	COMPTR<IChannel2> archetype;

	//EMAURER likely that only one of these will be used.
	//The CRCs of the names; zero for a name that is not there.
	U32 parent;
	U32 child;

	std::string parent_name;
	std::string child_name;

	ChannelMapping (void) : parent (0), child (0)
	{
	}

	U32 read_name (IFileSystem* fs, const char* filename, std::string& name);
	void read_channel (IFileSystem* fs);
};

typedef std::vector<ChannelMapping>	CHANNEL_MAPPING_VECTOR;

//EMAURER a collection of channel mappings designed to affect a compound object.
class ScriptArchetype
{
	friend Script;

		COMPTR<IChannel2> longest_channel;

		BOOL32 sh_valid;
		float start_height;

	public:

		std::string name;

		GENRESULT create_instance (Script&) const;

		float get_duration (void) const;

		BOOL32 start_height_valid(void) const
		{
			return sh_valid;
		}

		float get_start_height(void) const
		{
			return start_height;
		}

		ScriptArchetype (void) : sh_valid (FALSE), start_height (0.0f)
		{
		}

		bool init (const char* _name, IFileSystem* fs);

		CHANNEL_MAPPING_VECTOR channels;
};

// A database of script archetypes, by the CRC of their names.
typedef std::map<U32, ScriptArchetype> SCRIPT_ARCH_MAP;

//Contains all archetype information, channels and scripts,
//loaded from a compound file. Its address is the SCRIPT_SET_ARCH the clients
//of IAnimation get; every script instance holds a reference.
struct ScriptSet final : public IDAComponent
{
	SCRIPT_ARCH_MAP scripts;

	GENRESULT load (IFileSystem* parent);
	GENRESULT load_subset (IFileSystem* parent, const char *nameList[], int nameCount);
	GENRESULT unload_subset (const char *nameList[], int nameCount);

	DEFMETHOD_ (U32, AddRef) (void) override;
	DEFMETHOD_ (U32, Release) (void) override;

	ScriptSet (void)
	{
		ref_count = 1;
	}

	private:

		DEFMETHOD(QueryInterface) (const C8 *interface_name, void **instance) override;

		LONG ref_count;

		~ScriptSet (void)
		{
		}
};

//-------------------------------------------------------------------------------
//Instance releated objects.

struct TargetAffectors
{
	MotionList motion_list;
	float transition_duration;

	TargetAffectors (void) : transition_duration (0.0f)
	{
	}
};

//EMAURER maps animation target to a list of channels that affect it.
typedef std::map<Target, TargetAffectors> TARGET_MAP;

typedef std::vector<Channel::Object*> CHANNEL_VECTOR;

//A 'Script' is a collection of channels.
class Script
{
	public:

		const ScriptArchetype* archetype;

		INSTANCE_INDEX root;

		Script (void);
		void load (const ScriptArchetype* _archetype);

		void connect (INSTANCE_INDEX root, IEventHandler *, void* user_data);

		int start (unsigned int flags = FORWARD, float time=CUR, float scale=1.0f, float transition_duration=0.0f, float weight=1.0f, float translation_scale=1.0, const Transform * start_xform = NULL);
		int resume (void);
		void stop (void);
		void suspend (void);

		void set_current_time(float t);
		float get_current_time (void) const;

		void change_position(const Vector & p, TARGET_MAP& targets);
		void change_orientation(const Matrix & orient, TARGET_MAP& targets);

		void adjust_start_position(const Vector & dp, TARGET_MAP& targets);

		void free (void);

		CHANNEL_INSTANCE_INDEX find_channel(Target & target) const;

		BOOL32 all_channels_finished(const IChannel*) const;

		BOOL32 contains_channel(CHANNEL_INSTANCE_INDEX chan) const;
		BOOL32 get_root_data(Vector & absolute, Vector & offset) const;

		//what is left of the channels of the archetype once the script is
		//connected: the ones that found their target.
		CHANNEL_VECTOR channels;

	private:

		Channel::Object* longest;
};

inline GENRESULT ScriptArchetype::create_instance (Script& s) const
{
	s.load(this);
	return GR_OK;
}

#endif // __ANIM_H
