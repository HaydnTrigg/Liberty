#pragma once

#ifndef ANIMCOMPONENT_H
#define ANIMCOMPONENT_H

#include <map>
#include <set>

#include "EngBase.h"
#include "IAnim.h"
#include "Anim.h"

/*
 * AnimComponent.h
 *
 * The DACOM "Animation" component, implementing IAnimation2 (and thus
 * IAnimation), IChannel and IRootData. The engine aggregates it (the
 * IDAComponent / aggregation plumbing is supplied by the
 * DAComponentAggregate<> wrapper), but it is not an engine component: the
 * application drives it through update() / update_instance().
 *
 * The component keeps the script instances, every channel instance (those
 * of the scripts and those made through IChannel), and for every compound
 * object the targets that are being animated, each with the list of the
 * motions that affect it. An update advances the motions of a target,
 * evaluates the list and hands the result to the engine: the state of a
 * joint, or the position and the orientation of an object.
 *
 * Ported from the shipped engbase.dll (dalibs Src/Anim/AnimComponent.cpp).
 */

#define CLSID_Animation "Animation"

using namespace Animation;
using namespace Channel;

struct InstAndArch
{
	Script inst;
	ScriptSet* archset;
};

typedef std::map<SCRIPT_INST, InstAndArch> SINST_MAP;

typedef std::set<Object*> CINST_SET;

//EMAURER the targets of every compound object, by the root of the object.
typedef std::map<INSTANCE_INDEX, TARGET_MAP> ROOT_MAP;

struct AnimComponent :  public IAnimation2,
						public IAggregateComponent,
						public IChannel,
						public IRootData
{
	DA_HEAP_DEFINE_NEW_OPERATOR(AnimComponent)

	int next_inst;
	SINST_MAP instances;

	BEGIN_DACOM_MAP_INBOUND(AnimComponent)
	DACOM_INTERFACE_ENTRY2(IID_IAnimation2,IAnimation2)
	DACOM_INTERFACE_ENTRY2(IID_IAnimation,IAnimation)
	DACOM_INTERFACE_ENTRY2(IID_IChannel,IChannel)
	DACOM_INTERFACE_ENTRY2(IID_IRootData,IRootData)
	DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent,IAggregateComponent)
	END_DACOM_MAP()

	AnimComponent (void);
	~AnimComponent (void);

	GENRESULT init (SYSCONSUMERDESC* desc);

	// IAggregateComponent
	DEFMETHOD(Initialize) (void) override;

	// IAnimation
	DEFMETHOD_(SCRIPT_SET_ARCH, create_script_set_arch) (IFileSystem* fs) override;
	DEFMETHOD_(void, release_script_set_arch) (SCRIPT_SET_ARCH arch) override;

	DEFMETHOD_(float, get_duration) (SCRIPT_SET_ARCH, const char* name) const override;

	DEFMETHOD_(void, enumerate_scripts) (SCRIPT_ENUM_CALLBACK cbfn, SCRIPT_SET_ARCH arch, void* misc) const override;
	DEFMETHOD(enumerate_channels) (CHANNEL_ENUM_CALLBACK, SCRIPT_SET_ARCH, const char* name, void* user) const override;

	DEFMETHOD_(SCRIPT_INST, create_script_inst) (SCRIPT_SET_ARCH arch,
												INSTANCE_INDEX root,
												const char* name,
												Animation::IEventHandler * ev = NULL,
												void* user_data = NULL) override;

	DEFMETHOD_(void, release_script_inst) (SCRIPT_INST inst) override;

	DEFMETHOD_(int, script_start) (SCRIPT_INST inst,
									unsigned int flags=FORWARD,
									float time=CUR,
									float time_scale=1.0f,
									float transition_duration=0.0f,
									float weight=1.0f,
									float translation_scale=1.0f,
									const Transform * start_xform = NULL) override;

	DEFMETHOD_(int, script_resume) (SCRIPT_INST inst) override;
	DEFMETHOD_(void, script_suspend) (SCRIPT_INST inst) override;
	DEFMETHOD_(void, script_stop) (SCRIPT_INST inst) override;

	DEFMETHOD_(void, set_current_time)(SCRIPT_INST, float) override;
	DEFMETHOD_(float, get_current_time) (SCRIPT_INST) const override;
	DEFMETHOD_(BOOL32, script_is_done)(SCRIPT_INST) const override;

	DEFMETHOD_(void, change_script_position)(SCRIPT_INST inst, const Vector & p) override;
	DEFMETHOD_(void, change_script_orientation)(SCRIPT_INST inst, const Matrix & orient) override;

	DEFMETHOD_(BOOL32, script_contains_channel)(SCRIPT_INST script_inst, CHANNEL_INSTANCE_INDEX channel_inst) const override;

	DEFMETHOD_(BOOL32, get_root_data)(SCRIPT_INST script_inst, Vector & absolute, Vector & offset) const override;

	DEFMETHOD_(void, adjust_start_position)(SCRIPT_INST script_inst, const Vector & dpos) override;

	DEFMETHOD_(float, get_duration)(SCRIPT_INST inst) const override;

	DEFMETHOD_(BOOL32, get_instance_name)(SCRIPT_INST inst, const char *& name) const override;

	DEFMETHOD_(BOOL32, get_script_start_height)(SCRIPT_SET_ARCH arch, const char * name, float & start_height) const override;
	DEFMETHOD_(BOOL32, get_script_start_height)(SCRIPT_INST inst, float & start_height) const override;

	DEFMETHOD_(CHANNEL_INSTANCE_INDEX, find_channel)(SCRIPT_INST inst, Animation::Target & target) override;

	DEFMETHOD_(void, update_instance) (INSTANCE_INDEX root, SINGLE dt) override;
	DEFMETHOD_(void, update) (SINGLE dt) override;

	// IChannel
	DEFMETHOD_(CHANNEL_INSTANCE_INDEX, create_channel_instance) (Animation::IVirtualChannel * ctrl, unsigned int data_type, const Animation::Target&, INSTANCE_INDEX root) override;
	DEFMETHOD_(CHANNEL_INSTANCE_INDEX, create_channel_instance) (IChannel2*, const Animation::Target&, INSTANCE_INDEX root) override;
	DEFMETHOD(destroy_channel_instance) (CHANNEL_INSTANCE_INDEX idx) override;
	DEFMETHOD(get_channel_archetype) (CHANNEL_INSTANCE_INDEX idx, IChannel2*&) override;
	DEFMETHOD_(bool, start) (CHANNEL_INSTANCE_INDEX idx, Animation::StartParms* parms) override;
	DEFMETHOD_(bool, stop) (CHANNEL_INSTANCE_INDEX idx) override;
	DEFMETHOD_(float, get_current_time) (CHANNEL_INSTANCE_INDEX idx) const override;
	DEFMETHOD_(bool, set_current_time) (CHANNEL_INSTANCE_INDEX idx, float time) override;
	DEFMETHOD_(void, set_weight)(CHANNEL_INSTANCE_INDEX idx, float weight) override;
	DEFMETHOD_(float, get_weight)(CHANNEL_INSTANCE_INDEX idx) const override;
	DEFMETHOD_(void, change_position)(CHANNEL_INSTANCE_INDEX idx, const Vector & p) override;
	DEFMETHOD_(void, change_orientation)(CHANNEL_INSTANCE_INDEX idx, const Matrix & R) override;
	DEFMETHOD_(bool, channel_in_use)(CHANNEL_INSTANCE_INDEX idx) const override;
	DEFMETHOD_(Animation::Target, get_channel_target)(CHANNEL_INSTANCE_INDEX idx) const override;
	DEFMETHOD_(void, adjust_start_position)(CHANNEL_INSTANCE_INDEX idx, const Vector & dp) override;
	DEFMETHOD(is_forward) (CHANNEL_INSTANCE_INDEX idx, bool&) const override;

	// IAnimation2
	DEFMETHOD_(SCRIPT_SET_ARCH, create_empty_script_set_arch)() override;
	DEFMETHOD(load_scripts) (SCRIPT_SET_ARCH arch, IFileSystem *fs, const char *nameList[], int nameCount) override;
	DEFMETHOD(remove_scripts) (SCRIPT_SET_ARCH arch, const char *nameList[], int nameCount) override;
	DEFMETHOD(enumerate_scripts_in_file) (SCRIPT_ENUM_CALLBACK, IFileSystem* fs, void* misc=0) const override;
	DEFMETHOD(verify_loaded) (SCRIPT_SET_ARCH arch, const char *name) override;
	DEFMETHOD(script_count) (SCRIPT_SET_ARCH arch, unsigned int &count) override;
	DEFMETHOD(enumerate_channels2) (CHANNEL_INSTANCE_ENUM_CALLBACK cb, SCRIPT_INST inst, void* misc) const override;
	DEFMETHOD(exclude_instance) (INSTANCE_INDEX inst) override;
	DEFMETHOD(is_instance_excluded) (INSTANCE_INDEX inst, bool& excluded) const override;
	DEFMETHOD(include_instance) (INSTANCE_INDEX inst) override;

	// IRootData
	DEFMETHOD_(bool, get_root_offset) (SCRIPT_INST inst,
									Vector & offset,
									unsigned int flags=FORWARD,
									float time=CUR,
									float time_scale=1.0f,
									float transition_duration=0.0f,
									float weight=1.0f,
									float translation_scale=1.0f) override;

	protected:

		// Advances the motions of the target and hands the engine what they come to.
		void update_target(const Target& target, TargetAffectors& , float dt);

		// Puts the channel on the motion list of its target, behind a
		// transition from what is there if transition_duration is not zero,
		// in place of it otherwise.
		void register_target_affector (Object* obj, float transition_duration, unsigned int flags);

		// Takes the channel off the motion list of its target.
		void unregister_target_affector (Object* obj);

		//EMAURER a database of all channel instances in the system. This is critical
		//for updating technique
		CINST_SET cinstances;

		//EMAURER maps animation target to a list of channels that affect it.
		ROOT_MAP targets;

		TARGET_MAP* get_targets (INSTANCE_INDEX root);
		TARGET_MAP* find_targets (INSTANCE_INDEX root);

		//-------

		bool find_inst (SCRIPT_INST, Script*&) const;

		// The script set behind a SCRIPT_SET_ARCH; NULL for the two values that stand for none.
		static ScriptSet* script_set (SCRIPT_SET_ARCH arch);

		// The channel instance behind an index; NULL if there is no such instance.
		Object* find_channel_instance (CHANNEL_INSTANCE_INDEX idx) const;
};

#endif // ANIMCOMPONENT_H
