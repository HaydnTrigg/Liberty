#include "EngBase.h"

#include "AnimComponent.h"
#include "MotionStack.h"

/*
 * AnimComponent.cpp
 *
 * The Animation component. See AnimComponent.h.
 *
 * EMAURER Thread-safe creation of archetypes is achieved via the fact that there is no
 * database of archetypes which must be protected.
 */

using namespace Animation;
using namespace Channel;

IEngine* g_engine = NULL;

// What update_target() takes of a motion list in one go.
#define MAX_MOTIONS_PER_TARGET 64

//

AnimComponent::AnimComponent (void)
{
	next_inst = 0xED;
}

//

AnimComponent::~AnimComponent (void)
{
	ExcludedInstances.clear ();
}

//

GENRESULT AnimComponent::init (SYSCONSUMERDESC* desc)
{
	unused (desc);
	return GR_OK;
}

//

GENRESULT AnimComponent::Initialize (void)
{
	GENRESULT r = GR_GENERIC;

	if ((r = static_cast<IAnimation*> (this)->QueryInterface (IID_IEngine, (void**)&g_engine)) != GR_OK)
		return r;
	g_engine->Release();		// release the extra reference

	// the engine has to be one that answers to IEngine2 as well
	IEngine2* engine2 = NULL;

	if ((r = static_cast<IAnimation*> (this)->QueryInterface (IID_IEngine2, (void**)&engine2)) != GR_OK)
		return r;
	engine2->Release();

	return GR_OK;
}

//

bool AnimComponent::find_inst (SCRIPT_INST inst, Script*& out) const
{
	bool result = false;

	SINST_MAP::iterator it = (const_cast<AnimComponent*> (this))->instances.find (inst);

	if (it != instances.end ())
	{
		out = &((*it).second.inst);
		result = true;
	}

	return result;
}

//

ScriptSet* AnimComponent::script_set (SCRIPT_SET_ARCH arch)
{
	if ((arch == INVALID_SCRIPT_SET_ARCH) || (arch == 0))
		return NULL;

	return reinterpret_cast<ScriptSet*> (arch);
}

//

Object* AnimComponent::find_channel_instance (CHANNEL_INSTANCE_INDEX idx) const
{
	if (INVALID_CHANNEL_INSTANCE_INDEX != idx)
	{
		CINST_SET::const_iterator it = cinstances.find ((Object*)idx);

		if (it != cinstances.end ())
			return *it;
	}

	return NULL;
}

//-----------------------------------------------------------------------------------------------
// IAnimation: script set archetypes

SCRIPT_SET_ARCH AnimComponent::create_script_set_arch (IFileSystem* fs)
{
	SCRIPT_SET_ARCH result = INVALID_SCRIPT_SET_ARCH;

	ScriptSet* ret = new ScriptSet;

	if (ret->load (fs) == GR_OK)
		result = reinterpret_cast<SCRIPT_SET_ARCH> (ret);
	else
		ret->Release ();

	return result;
}

//

SCRIPT_SET_ARCH AnimComponent::create_empty_script_set_arch ()
{
	ScriptSet* ret = new ScriptSet;
	SCRIPT_SET_ARCH result = reinterpret_cast<SCRIPT_SET_ARCH> (ret);
	return result;
}

//

GENRESULT AnimComponent::load_scripts (SCRIPT_SET_ARCH arch, IFileSystem* fs, const char *nameList[], int nameCount)
{
	GENRESULT result = GR_GENERIC;

	if (ScriptSet * set = script_set (arch))
	{
		result = set->load_subset (fs, nameList, nameCount);
	}

	return result;
}

//

GENRESULT AnimComponent::remove_scripts (SCRIPT_SET_ARCH arch, const char *nameList[], int nameCount)
{
	GENRESULT result = GR_GENERIC;

	if (ScriptSet * set = script_set (arch))
	{
		result = set->unload_subset (nameList, nameCount);
	}

	return result;
}

//

GENRESULT AnimComponent::script_count (SCRIPT_SET_ARCH arch, unsigned int &count)
{
	GENRESULT result = GR_GENERIC;

	if (ScriptSet * set = script_set (arch))
	{
		count = (unsigned int) set->scripts.size();
		result = GR_OK;
	}

	return result;
}

//

void AnimComponent::release_script_set_arch (SCRIPT_SET_ARCH arch)
{
	if (ScriptSet * set = script_set (arch))
		set->Release ();
}

//

float AnimComponent::get_duration (SCRIPT_SET_ARCH arch, const char* name) const
{
	float result = -1.0;

	if (const ScriptSet * aptr = script_set (arch))
	{
		SCRIPT_ARCH_MAP::const_iterator ait = aptr->scripts.find (DACOM_CRC::GetCRC32 (name));

		if (ait != aptr->scripts.end ())
			result = (*ait).second.get_duration ();
	}

	return result;
}

//

void AnimComponent::enumerate_scripts (SCRIPT_ENUM_CALLBACK cbfn, SCRIPT_SET_ARCH arch, void* misc) const
{
	const ScriptSet * aptr = script_set (arch);

	if (cbfn && aptr)
	{
		for (SCRIPT_ARCH_MAP::const_iterator sarch_it = aptr->scripts.begin ();
			sarch_it != aptr->scripts.end ();
			sarch_it++)
		{
			cbfn ((*sarch_it).second.name.c_str (), misc);
		}
	}
}

//

GENRESULT AnimComponent::enumerate_channels (CHANNEL_ENUM_CALLBACK cb, SCRIPT_SET_ARCH arch, const char* name, void* user) const
{
	GENRESULT result = GR_INVALID_PARMS;

	const ScriptSet * aptr = script_set (arch);

	if (cb && aptr)
	{
		SCRIPT_ARCH_MAP::const_iterator sarch_it = aptr->scripts.find (DACOM_CRC::GetCRC32 (name));

		if (sarch_it != aptr->scripts.end ())
		{
			result = GR_OK;

			for (CHANNEL_MAPPING_VECTOR::const_iterator chit = (*sarch_it).second.channels.begin ();
				chit != (*sarch_it).second.channels.end ();
				chit++)
			{
				if ((*chit).archetype)
				{
					(*chit).archetype->AddRef ();
					cb ((*chit).archetype, user);
				}
			}
		}
	}
	return result;
}

//

GENRESULT AnimComponent::enumerate_scripts_in_file (SCRIPT_ENUM_CALLBACK callback, IFileSystem* fs, void* misc) const
{
	return EnumScripts (callback, fs, misc);
}

//

GENRESULT AnimComponent::verify_loaded (SCRIPT_SET_ARCH arch, const char *name)
{
	GENRESULT result = GR_GENERIC;

	ScriptSet * set = script_set (arch);

	if (set && name != NULL)
	{
		if (set->scripts.find (DACOM_CRC::GetCRC32 (name)) != set->scripts.end())
		{
			result = GR_OK;
		}
	}

	return result;
}

//

BOOL32 AnimComponent::get_script_start_height(SCRIPT_SET_ARCH arch, const char * name, float & start_height) const
{
	BOOL32 result = FALSE;

	if (const ScriptSet * aptr = script_set (arch))
	{
		SCRIPT_ARCH_MAP::const_iterator ait = aptr->scripts.find (DACOM_CRC::GetCRC32 (name));

		result = (ait != aptr->scripts.end ()) && (*ait).second.start_height_valid ();

		if (result)
			start_height = (*ait).second.get_start_height ();
	}

	return result;
}

//-----------------------------------------------------------------------------------------------
// IAnimation: script instances

SCRIPT_INST AnimComponent::create_script_inst (SCRIPT_SET_ARCH arch,
												INSTANCE_INDEX root,
												const char* name,
												Animation::IEventHandler * cb,
												void* user_data)
{
	SCRIPT_INST i = INVALID_SCRIPT_INST;

	if (ScriptSet* aptr = script_set (arch))
	{
		SCRIPT_ARCH_MAP::const_iterator ait = aptr->scripts.find (DACOM_CRC::GetCRC32 (name));

		if (ait != aptr->scripts.end ())
		{
			InstAndArch s;
			s.archset = aptr;

			if (GR_OK == (*ait).second.create_instance (s.inst))
			{
				s.inst.connect(root, cb, user_data);

				for (CHANNEL_VECTOR::const_iterator chnlit = s.inst.channels.begin ();
					chnlit != s.inst.channels.end ();
					chnlit++)
				{
					cinstances.insert (*chnlit);
				}

				aptr->AddRef ();

				i = next_inst++;
				instances.insert (SINST_MAP::value_type (i, s));
			}
		}
	}

	return i;
}

//

void AnimComponent::release_script_inst (SCRIPT_INST inst)
{
	SINST_MAP::iterator it = instances.find (inst);

	if (it != instances.end ())
	{
		ScriptSet* aval = (*it).second.archset;

		for (CHANNEL_VECTOR::const_iterator chnlit = (*it).second.inst.channels.begin ();
			chnlit != (*it).second.inst.channels.end ();
			chnlit++)
		{
			unregister_target_affector (*chnlit);
			cinstances.erase (*chnlit);
		}

		(*it).second.inst.free ();
		instances.erase (it);

		aval->Release ();
	}
}

//

int AnimComponent::script_start (SCRIPT_INST inst, unsigned int flags, float time, float scale, float transition_duration, float weight, float translation_scale, const Transform * start_xform)
{
	int result = -1;

	Script* iptr;

	if (find_inst (inst, iptr))
	{
		result = iptr->start (flags, time, scale, transition_duration, weight, translation_scale, start_xform);

		if (result != -1)
		{
			for (CHANNEL_VECTOR::iterator it = iptr->channels.begin ();
				it != iptr->channels.end ();
				it++)
			{
				register_target_affector (*it, transition_duration, flags);
			}
		}
	}

	return result;
}

//

int AnimComponent::script_resume (SCRIPT_INST inst)
{
	int result = -1;

	Script* iptr;

	if (find_inst (inst, iptr))
		result = iptr->resume ();

	return result;
}

//

void AnimComponent::script_stop (SCRIPT_INST inst)
{
	Script* iptr;

	if (find_inst (inst, iptr))
	{
		iptr->stop ();

		for (CHANNEL_VECTOR::iterator it = iptr->channels.begin ();
			it != iptr->channels.end ();
			it++)
			unregister_target_affector (*it);
	}
}

//

void AnimComponent::script_suspend (SCRIPT_INST inst)
{
	Script* iptr;

	if (find_inst (inst, iptr))
		iptr->suspend ();
}

//

void AnimComponent::set_current_time(SCRIPT_INST inst, float time)
{
	Script* iptr;

	if (find_inst (inst, iptr))
		iptr->set_current_time(time);
}

//

float AnimComponent::get_current_time (SCRIPT_INST inst) const
{
	float result = -1;

	Script* iptr;

	if (find_inst (inst, iptr))
		result = iptr->get_current_time ();

	return result;
}

//

BOOL32 AnimComponent::script_is_done(SCRIPT_INST inst) const
{
	BOOL32 result = 0;

	Script* iptr;

	if (find_inst (inst, iptr))
		result = iptr->all_channels_finished(this);

	return result;
}

//

void AnimComponent::change_script_position(SCRIPT_INST inst, const Vector & p)
{
	Script* iptr;

	if (find_inst (inst, iptr))
	{
		TARGET_MAP* tmap = find_targets (iptr->root);

		if (tmap)
			iptr->change_position (p, *tmap);
	}
}

//

void AnimComponent::change_script_orientation(SCRIPT_INST inst, const Matrix & orient)
{
	Script* iptr;

	if (find_inst (inst, iptr))
	{
		TARGET_MAP* tmap = find_targets (iptr->root);

		if (tmap)
			iptr->change_orientation (orient, *tmap);
	}
}

//

BOOL32 AnimComponent::script_contains_channel(SCRIPT_INST script_inst, CHANNEL_INSTANCE_INDEX channel_inst) const
{
	BOOL32 result = 0;

	Script* iptr;

	if (find_inst (script_inst, iptr))
		result = iptr->contains_channel(channel_inst);

	return result;
}

//

BOOL32 AnimComponent::get_root_data(SCRIPT_INST script_inst, Vector & absolute, Vector & offset) const
{
	BOOL32 result = FALSE;

	Script* iptr;

	if (find_inst (script_inst, iptr))
		result = iptr->get_root_data(absolute, offset);

	return result;
}

//

void AnimComponent::adjust_start_position(SCRIPT_INST script_inst, const Vector & dpos)
{
	Script* iptr;

	if (find_inst (script_inst, iptr))
	{
		TARGET_MAP* tmap = find_targets (iptr->root);

		if (tmap)
			iptr->adjust_start_position(dpos, *tmap);
	}
}

//

float AnimComponent::get_duration(SCRIPT_INST inst) const
{
	float result = 0;

	Script* iptr;

	if (find_inst (inst, iptr))
		result = iptr->archetype->get_duration();

	return result;
}

//

BOOL32 AnimComponent::get_instance_name(SCRIPT_INST inst, const char *& name) const
{
	BOOL32 result = FALSE;

	SINST_MAP::const_iterator cit = instances.find (inst);

	if (cit != instances.end ())
	{
		const ScriptSet * aptr = (*cit).second.archset;

		for (SCRIPT_ARCH_MAP::const_iterator sarchit = aptr->scripts.begin ();
			sarchit != aptr->scripts.end ();
			sarchit++)
		{
			if (&((*sarchit).second) == (*cit).second.inst.archetype)
			{
				name = (*sarchit).second.name.c_str ();
				result = TRUE;
				break;
			}
		}
	}

	return result;
}

//

BOOL32 AnimComponent::get_script_start_height(SCRIPT_INST inst, float & start_height) const
{
	BOOL32 result = FALSE;

	Script* iptr;

	if (find_inst (inst, iptr) && iptr->archetype && iptr->archetype->start_height_valid ())
	{
		start_height = iptr->archetype->get_start_height();
		result = TRUE;
	}

	return result;
}

//

CHANNEL_INSTANCE_INDEX AnimComponent::find_channel(SCRIPT_INST inst, Animation::Target & target)
{
	CHANNEL_INSTANCE_INDEX result = INVALID_CHANNEL_INSTANCE_INDEX;

	Script* iptr;

	if (find_inst (inst, iptr))
		result = iptr->find_channel(target);

	return result;
}

//

GENRESULT AnimComponent::enumerate_channels2 (CHANNEL_INSTANCE_ENUM_CALLBACK cb, SCRIPT_INST inst, void* misc) const
{
	GENRESULT result = GR_GENERIC;

	Script* iptr;

	if (find_inst (inst, iptr))
	{
		result = GR_OK;

		for (CHANNEL_VECTOR::const_iterator it = iptr->channels.begin ();
			it != iptr->channels.end ();
			it++)
		{
			if (!cb (reinterpret_cast<CHANNEL_INSTANCE_INDEX> (*it), misc))
				break;
		}
	}

	return result;
}

//

GENRESULT AnimComponent::exclude_instance (INSTANCE_INDEX inst)
{
	if (inst == INVALID_INSTANCE_INDEX)
		return GR_GENERIC;

	if (ExcludedInstances.insert (inst).second)
		return GR_OK;

	return GR_GENERIC;
}

//

GENRESULT AnimComponent::is_instance_excluded (INSTANCE_INDEX inst, bool& excluded) const
{
	excluded = (ExcludedInstances.find (inst) != ExcludedInstances.end ());

	return GR_OK;
}

//

GENRESULT AnimComponent::include_instance (INSTANCE_INDEX inst)
{
	return ExcludedInstances.erase (inst) ? GR_OK : GR_GENERIC;
}

//-----------------------------------------------------------------------------------------------
// IRootData

bool AnimComponent::get_root_offset (SCRIPT_INST inst, Vector & offset, unsigned int flags, float time, float scale, float transition_duration, float weight, float translation_scale)
{
	bool result = false;

	Script* iptr;

	if (find_inst (inst, iptr))
	{
		if (iptr->start (flags, time, scale, transition_duration, weight, translation_scale, NULL) != -1)
		{
			Vector absolute;

			if (iptr->get_root_data (absolute, offset))
				result = true;

			iptr->stop ();
		}
	}

	return result;
}

//-----------------------------------------------------------------------------------------------
// Targets

TARGET_MAP* AnimComponent::get_targets (INSTANCE_INDEX root)
{
	return &targets[root];
}

//

TARGET_MAP* AnimComponent::find_targets (INSTANCE_INDEX root)
{
	TARGET_MAP* result = NULL;

	ROOT_MAP::iterator it = targets.find (root);

	if (it != targets.end ())
		result = &(*it).second;

	return result;
}

//

void AnimComponent::update_target(const Target& target, TargetAffectors& affectors, float dt)
{
	MotionStackNode * list[MAX_MOTIONS_PER_TARGET];
	int list_cnt = 0;

// DO update loop, THEN stack loop. Combining them is too confusing.
//
// (the shipped code takes it that a list never has more nodes than this)
	MotionStackNode * node = affectors.motion_list.first();
	while (node && list_cnt < MAX_MOTIONS_PER_TARGET)
	{
		list[list_cnt++] = node;
		node = affectors.motion_list.next(node);
	}

	for (int l = 0; l < list_cnt; l++)
	{
		node = list[l];

		if (node->update(dt) == ANIMATION_COMPLETE)
		{
			if (node->type == MSN_TRANSITION)
			{
				TransitionNode * trans = (TransitionNode *) node;
				if (trans->special_blend)
				{
				// need to adjust destination start_pos.
					ChannelNode * chan = (ChannelNode *) node->prev;
					chan->object->change_position(g_engine->get_position(target.object));
				}
	// ALWAYS REMOVE SOURCE?
				if (trans->remove_source)
				{
				// Recursively remove transition's source node...

					affectors.motion_list.remove_transition(node, false);
				}
				else
				{
				// Remove the transition, leave everything else.
					affectors.motion_list.free(node);
				}
			}
			else if (node->type == MSN_CHANNEL)
			{
				ChannelNode * chan = (ChannelNode *) node;

			// Need to deal with motion that's part of a transition ending...
				MotionStackNode * next = node->next;
				if (next)
				{
					MotionStackNode * next_next = next->next;
					if ((next->type == MSN_TRANSITION) || (next_next && next_next->type == MSN_TRANSITION))
					{
					// This channel is part of a transition. Suspend instead of deleting.
						chan->object->suspend();
					}
					else
					{
					//
					// Not part of transition, but other motions after this one.
					//
						affectors.motion_list.free(node);
					}
				}
				else
				{
				// Nothing comes after. See if there are previous active motions:
					MotionStackNode * prev = node->prev;
					if (prev)
					{
					// Transition back into previous motion.
						TransitionNode * trans = new TransitionNode(affectors.transition_duration, true);

						chan->object->suspend();

					// Swap source/dest motions.
						affectors.motion_list.unlink(node);
						affectors.motion_list.link(node, prev);

						affectors.motion_list.link(trans);
					}
					else
					{
					// Delete this motion from list.
						chan->object->suspend();

//
// THIS IS THE PROBLEM CASE. If we just suspend, it causes some kind of problem in the character animation/transition
// case. If we delete after suspending, it causes a problem where when starting a motion at or past the end, the target
// never gets notified.
//
// So the motion stays on the list for this evaluation and goes afterwards.
//
						node->delete_me = true;
					}
				}
			}
		}
	}

	MotionStack stack;
	node = affectors.motion_list.first();
	while (node)
	{
		stack.push(node);
		node = affectors.motion_list.next(node);
	}

	if (!stack.is_empty())
	{
		float u[7];
		stack.evaluate(u);

	// Notify target.
		switch (target.type)
		{
			case JOINT:
			{
				g_engine->set_joint_state( target.joint, IE_JST_BASIC, u );
				break;
			}
			case OBJECT:
			{
				g_engine->set_position(target.object, *((Vector *) u));
				g_engine->set_orientation(target.object, *((Quaternion *) (u+3)));
				break;
			}
			case EVENT:
				break;
			default:
				GENERAL_FATAL("Unknown data type!\n");
		}
	}

	node = affectors.motion_list.first();
	while (node)
	{
		MotionStackNode * next = affectors.motion_list.next(node);
		if (node->delete_me)
		{
			affectors.motion_list.free(node);
		}
		node = next;
	}
}

//

void AnimComponent::update_instance (INSTANCE_INDEX root, SINGLE dt)
{
	if (root != INVALID_INSTANCE_INDEX)
	{
		TARGET_MAP* tmap = find_targets (root);

		if (tmap)
		{
			TARGET_MAP::iterator tit = tmap->begin ();

			while (tit != tmap->end ())
			{
				update_target((*tit).first, (*tit).second, dt);

				if (!(*tit).second.motion_list.count ())
					tit = tmap->erase (tit);
				else
					tit++;
			}

			if (!tmap->size ())
			{
				ROOT_MAP::iterator rit = targets.find (root);

				if (rit != targets.end ())
					targets.erase (rit);
			}
		}
	}
}

//

void AnimComponent::update (SINGLE dt)
{
// NEED TO UPDATE ANY CHANNELS THAT AREN'T IN A TARGET'S MOTION LIST
	CINST_SET::iterator it;

	for (it = cinstances.begin ();
		it != cinstances.end ();
		it++)
	{
		(*it)->clear_update_flag ();
	}

	ROOT_MAP::iterator rit = targets.begin ();

	while (rit != targets.end ())
	{
		TARGET_MAP& tmap = (*rit).second;

		TARGET_MAP::iterator tit = tmap.begin ();

		while (tit != tmap.end ())
		{
			update_target((*tit).first, (*tit).second, dt);

			if (!(*tit).second.motion_list.count ())
				tit = tmap.erase (tit);
			else
				tit++;
		}

		if (!tmap.size ())
			rit = targets.erase (rit);
		else
			rit++;
	}

	for (it = cinstances.begin ();
		it != cinstances.end ();
		it++)
	{
		if ((*it)->active && !(*it)->was_updated())
		{
			if ((*it)->update(dt) == Channel::ANIMATION_COMPLETE)
			{
				(*it)->active = false;
				unregister_target_affector (*it);
			}
		}
	}
}

//

void AnimComponent::unregister_target_affector (Object* obj)
{
// TO DO: If channel has never been started, target is invalid, so targets.search()
// will return undefined results.
// Skip this step if channel has no valid target.

	TARGET_MAP* tmap = find_targets (obj->get_root ());

	if (!tmap)
		return;

//
// Remove from targets list.
//
	TARGET_MAP::iterator tit = tmap->find (obj->get_target ());

	if (tit != tmap->end ())
	{
		MotionList& mlist = (*tit).second.motion_list;

	// IF GIVEN CHANNEL IS SRC OF A TRANSITION, REPLACE IT WITH POSE NODE.
	// If destination of a transition, remove entire transition.

		MotionStackNode * node = mlist.first();
		while (node)
		{
			if (node->type == MSN_CHANNEL)
			{
				ChannelNode * chan = (ChannelNode *) node;
				if (chan->object == obj)
				{
					break;
				}

			}
			node = mlist.next(node);
		}

		if (node)
		{
			if (node->is_transition_source())
			{
			// replace with pose node.
			// also force the given transition node to destroy its source, regardless of its
			// current flag settings, since otherwise the pose node will linger.
				PoseNode * pose = new PoseNode((*tit).first);
				mlist.link(pose, node->next);

				if (pose->next)
				{
					TransitionNode * trans = (TransitionNode *) pose->next->next;
					trans->remove_source = true;
				}
			}
			else if (node->is_transition_destination())
			{
			// remove transition.
				TransitionNode * trans = (TransitionNode *) node->next;
				if (trans->is_transition_source())
				{
					PoseNode * pose = new PoseNode((*tit).first);
					mlist.link(pose, trans->next);
				}

				mlist.remove_transition(trans, false);
			}

			mlist.free(node);
		}

		if (mlist.count() == 0)
		{
		// No more motions affect this target, so get rid of pool node.
			tmap->erase (tit);
		}
	}
}

//

void AnimComponent::register_target_affector (Object* obj, float transition_duration, unsigned int flags)
{
//
// Add target to target hashpool if not already present, add object to target's list.
//
	TARGET_MAP* tmap = get_targets (obj->get_root ());

	TARGET_MAP::iterator tit = tmap->try_emplace (obj->get_target ()).first;

	MotionList& mlist = (*tit).second.motion_list;

// See if it already exists...
	MotionStackNode * node = mlist.first();
	while (node)
	{
		if (node->type == MSN_CHANNEL)
		{
			ChannelNode * chan = (ChannelNode *) node;
			if (chan->object == obj)
				return;
		}
		node = mlist.next(node);
	}

	MotionStackNode * transition_source = NULL;

	bool trans = (transition_duration > 0);
	if (trans)
	{
		if (mlist.count() == 0)
		{
		//
		// MOTION LIST IS EMPTY. Need to save current pose as
		// source channel for transition.
		// (kill the pose node after the transition even when overlaying, to prevent
		// it from laying around after the transition is completed.)
		//
			flags &= ~OVERLAY;

			PoseNode * pose = new PoseNode((*tit).first);
			mlist.link(pose);

			transition_source = pose;
		}
		else
		{
			MotionStackNode * last = mlist.last();
			transition_source = last;
		}
	}
	else
	{
	// No transitions, no point in keeping around previous cinstances.
	// They'll just gum up the works.
		if (mlist.count() != 0)
		{
			MotionStackNode * n = mlist.first();
			while (n)
			{
				if (n->type == MSN_CHANNEL)
				{
					ChannelNode * c = (ChannelNode *) n;
					c->object->finish();
				}

				n = mlist.next(n);
			}

			mlist.free();
		}
	}

//
// Add new motion.
//
	ChannelNode * chan = new ChannelNode(obj);
	mlist.link(chan);

	if (trans)
	{
	//
	// Add transition.
	//
		TransitionNode * transition = new TransitionNode(transition_duration);

		if (flags & OVERLAY)
		{
			// If we are overlaying, set this flag to false to prevent the source node
			// from being removed when the transition completes.
			transition->remove_source = false;
		}

		mlist.link(transition);
		(*tit).second.transition_duration = transition_duration;

		if (obj->get_target ().type == OBJECT)
		{
			if ((flags & XLAT_BLEND_X) ||
				(flags & XLAT_BLEND_Y) ||
				(flags & XLAT_BLEND_Z))
			{
			// set up transition parameters.

				Vector dx_dst = chan->get_translation(transition_duration);
				transition->special_blend = true;
				transition->pstart = g_engine->get_position(obj->get_target ().object);
				transition->v0 = transition_source->get_translation(transition_duration);

				transition->v0 *= transition->inv_duration;

				Vector v1 = dx_dst * transition->inv_duration;

				transition->dv = v1 - transition->v0;
			}
		}
	}
}

//-----------------------------------------------------------------------------------------------
// IChannel

CHANNEL_INSTANCE_INDEX AnimComponent::create_channel_instance (Animation::IVirtualChannel * ctrl, unsigned int data_type, const Animation::Target& tgt, INSTANCE_INDEX root)
{
	CHANNEL_INSTANCE_INDEX result = INVALID_CHANNEL_INSTANCE_INDEX;

	if (ctrl)
	{
		Object * obj;
		switch (data_type)
		{
			case DT_FLOAT:
				obj = new FloatStream(ctrl);
				break;
			case DT_VECTOR:
				obj = new VectorStream(ctrl);
				break;
			case DT_QUATERNION:
				obj = new QuatStream(ctrl);
				break;
			case DT_VECTOR | DT_QUATERNION:
				obj = new FullStream(ctrl);
				break;
			case DT_EVENT:
				obj = new Object(ctrl);
				break;
			default:
				// (the shipped code goes on with no channel at all)
				GENERAL_FATAL("Unknown data type!\n");
				return result;
		}

		if (obj->set_target (tgt, root))
		{
			cinstances.insert (obj);
			result = (CHANNEL_INSTANCE_INDEX)obj;
		}
		else
			delete obj;
	}

	return result;
}

//

CHANNEL_INSTANCE_INDEX AnimComponent::create_channel_instance (IChannel2* in, const Animation::Target& tgt, INSTANCE_INDEX root)
{
	CHANNEL_INSTANCE_INDEX result = INVALID_CHANNEL_INSTANCE_INDEX;

	if (in)
	{
		U32 dtype;
		in->get_data_type (dtype);

		Object * obj;
		switch (dtype)
		{
			case DT_FLOAT:
				obj = new FloatStream(in);
				break;
			case DT_VECTOR:
				obj = new VectorStream(in);
				break;
			case DT_QUATERNION:
				obj = new QuatStream(in);
				break;
			case DT_VECTOR | DT_QUATERNION:
				obj = new FullStream(in);
				break;
			case DT_EVENT:
				obj = new Object(in);
				break;
			default:
				// (the shipped code goes on with no channel at all)
				GENERAL_FATAL("Unknown data type!\n");
				return result;
		}

		if (obj->set_target (tgt, root))
		{
			cinstances.insert (obj);
			result = (CHANNEL_INSTANCE_INDEX)obj;
		}
		else
			delete obj;		// (the shipped code leaves it behind)
	}

	return result;
}

//

GENRESULT AnimComponent::get_channel_archetype (CHANNEL_INSTANCE_INDEX idx, IChannel2*& out)
{
	GENRESULT result = GR_GENERIC;

	if (Object * obj = find_channel_instance (idx))
	{
		result = GR_OK;

		if ((out = obj->archetype) != NULL)
			out->AddRef ();
	}

	return result;
}

//

GENRESULT AnimComponent::destroy_channel_instance (CHANNEL_INSTANCE_INDEX idx)
{
	GENRESULT result = GR_GENERIC;

	if (Object * obj = find_channel_instance (idx))
	{
		unregister_target_affector (obj);
		result = GR_OK;

		cinstances.erase (obj);
		delete obj;
	}

	return result;
}

//

bool AnimComponent::start (CHANNEL_INSTANCE_INDEX idx, Animation::StartParms* parms)
{
	bool result = false;

	Object * obj = find_channel_instance (idx);

	if (obj && parms)
	{
		result = obj->active = obj->start(*parms);

		if (result)
			register_target_affector (obj, parms->transition_duration, parms->flags);
	}

	return result;
}

//

bool AnimComponent::stop (CHANNEL_INSTANCE_INDEX idx)
{
	bool result = false;

	if (Object * obj = find_channel_instance (idx))
	{
		if (obj->active)
		{
			obj->suspend();

			result = true;
			obj->active = false;
		}
	}

	return result;
}

//

float AnimComponent::get_current_time (CHANNEL_INSTANCE_INDEX idx) const
{
	float result = -1.0;

	if (Object * obj = find_channel_instance (idx))
		result = obj->get_current_time ();

	return result;
}

//

bool AnimComponent::set_current_time (CHANNEL_INSTANCE_INDEX idx, float time)
{
	bool result = false;

	if (Object * obj = find_channel_instance (idx))
		result = obj->set_current_time (time);

	return result;
}

//

void AnimComponent::set_weight(CHANNEL_INSTANCE_INDEX idx, float weight)
{
	if (Object * obj = find_channel_instance (idx))
		obj->set_weight(weight);
}

//

float AnimComponent::get_weight(CHANNEL_INSTANCE_INDEX idx) const
{
	float result = 0;

	if (Object * obj = find_channel_instance (idx))
		result = obj->get_weight();

	return result;
}

//

void AnimComponent::change_position(CHANNEL_INSTANCE_INDEX idx, const Vector & p)
{
	if (Object * obj = find_channel_instance (idx))
		obj->change_position(p);
}

//

void AnimComponent::change_orientation(CHANNEL_INSTANCE_INDEX idx, const Matrix & R)
{
	if (Object * obj = find_channel_instance (idx))
		obj->change_orientation(R);
}

//

// A channel is in use while it is on the motion list of its target.
//
bool AnimComponent::channel_in_use(CHANNEL_INSTANCE_INDEX idx) const
{
	bool result = false;

	if (Object * obj = find_channel_instance (idx))
	{
		const TARGET_MAP* tmap = (const_cast<AnimComponent*> (this))->find_targets (obj->get_root ());

		if (tmap)
		{
			TARGET_MAP::const_iterator tit = tmap->find (obj->get_target ());

			if (tit != tmap->end ())
			{
				MotionStackNode * node = (*tit).second.motion_list.first();
				while (node)
				{
					if (node->type == MSN_CHANNEL)
					{
						ChannelNode * chan = (ChannelNode *) node;
						if (chan->object == obj)
						{
							result = true;
							break;
						}
					}

					node = (*tit).second.motion_list.next(node);
				}
			}
		}
	}

	return result;
}

//

Animation::Target AnimComponent::get_channel_target(CHANNEL_INSTANCE_INDEX idx) const
{
	Animation::Target result;

	if (Object * obj = find_channel_instance (idx))
		result = obj->get_target();

	return result;
}

//

void AnimComponent::adjust_start_position(CHANNEL_INSTANCE_INDEX idx, const Vector & dp)
{
	if (Object * obj = find_channel_instance (idx))
		obj->adjust_start_position(dp);
}

//

GENRESULT AnimComponent::is_forward (CHANNEL_INSTANCE_INDEX idx, bool& out) const
{
	GENRESULT result = GR_INVALID_PARMS;

	if (Object * obj = find_channel_instance (idx))
	{
		result = GR_OK;
		out = !obj->is_backwards ();
	}

	return result;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_animationFactory = nullptr;

extern "C"
{
	/*
	 * Registers the Animation component factory with the component manager.
	 */
	void Register_Animation()
	{
		g_animationFactory = RegisterComponentFactory<DAComponentAggregate<AnimComponent>, SYSCONSUMERDESC>(DACOM_LIBRARY_NAME, CLSID_Animation, DACOM_LOW_PRIORITY);
	}

	/*
	 * Unregisters the Animation component factory.
	 */
	void Shutdown_Animation()
	{
		if (g_animationFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_animationFactory, CLSID_Animation);
			g_animationFactory = nullptr;
		}
	}
}
