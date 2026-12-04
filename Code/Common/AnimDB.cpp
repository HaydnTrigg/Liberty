#include <list>
#include <map>
#include <set>
#include <vector>

#include <DALib/DALib.h>
#include <EngBase/IAnim.h>
#include <EngBase/IChannel.h>
#include <EngBase/IEngine.h>

#include "AnimDB.h"
#include "CObject.h"
#include "Common.h"
#include "PhySys.h"
#include "PhySysIVP.h"

/*
 * AnimDB.cpp
 *
 * What the animation system moves for the game, so that the engine
 * instances and the physics of the moved objects follow each animation step:
 *   - the playing scripts (Add(int) / Rem(int): DALib::Anim's SCRIPT_INST),
 *     each with the root object it plays on and the objects whose own engine
 *     instance one of its channels moves as a joint;
 *   - the channels the game moves itself for one frame (Add(VChannel*): the
 *     turret joints), each with its object.
 * Update(dt) steps the animation of every script's root and the channels,
 * updates the roots' engine instances, hands the new place of each moved
 * physical object (and of the objects jointed below it) to the physics - a
 * golem controller's prime position and orientation, or a reposition of an
 * attached object - and drops the channels and the finished scripts.
 */

namespace
{
	// What a script or a channel moves: the root of the object it plays on,
	// and the objects whose own engine instance it moves.
	struct AnimTarget
	{
		CObject* root = nullptr;
		std::list<CObject*> objects;
	};

	struct AnimChannel
	{
		AnimDB::VChannel* channel;
		AnimTarget target;
	};

	std::map<int, AnimTarget> scripts;
	std::list<AnimChannel> channels;

	// The object of an engine instance (its user data).
	CObject* object_of(INSTANCE_INDEX instance)
	{
		return reinterpret_cast<CObject*>(DALib::Engine->get_user_data(instance));
	}

	// The objects below an engine instance: the joints that are objects of
	// their own, recursively.
	void collect_objects(CObject* object, INSTANCE_INDEX instance, std::set<CObject*>& objects)
	{
		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
			child != INVALID_INSTANCE_INDEX;
			child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
		{
			CObject* const child_object = object_of(child);
			if (child_object == nullptr || child_object == object)
			{
				collect_objects(object, child, objects);
			}
			else
			{
				objects.insert(child_object);
				collect_objects(child_object, child, objects);
			}
		}
	}

	// The physics follows the object's new place.
	void move_physics(CObject* object)
	{
		IVP_U_Point position;
		to_ivp(position, object->get_position());
		const IVP_U_Quat orientation = to_ivp(Quaternion(object->get_orientation()));

		switch (object->animTechnique)
		{
		case CObject::ANIM_GOLEM:
			if (object->controller != nullptr)
			{
				IVP_Controller_Golem* const golem = static_cast<IVP_Controller_Golem*>(object->controller);
				IVP_U_Float_Point velocity;
				velocity.set(0.0f, 0.0f, 0.0f);
				const IVP_Time now = (PhySys::GetCurrentTime)(object->system);
				golem->set_prime_position(&position, &velocity, now);
				golem->set_prime_orientation(&orientation, now);
			}
			break;

		case CObject::ANIM_ATTACHED:
			IVP_Object_Attach::reposition_object_Ros(nullptr, object->physical, &orientation, &position, IVP_FALSE);
			break;
		}
	}
}

// The channel list keeps no memory of its own to give back.
void AnimDB::Shutdown()
{
}

// A channel without an engine instance, or one already listed, is not added.
void AnimDB::Add(VChannel* channel)
{
	for (const AnimChannel& listed : channels)
	{
		if (listed.channel == channel)
		{
			return;
		}
	}
	if (channel->GetInstance() == INVALID_INSTANCE_INDEX)
	{
		return;
	}

	AnimChannel& added = channels.emplace_back();
	added.channel = channel;
	CObject* const object = object_of(channel->GetInstance());
	added.target.root = GetRoot(object);
	if (object->get_index() == channel->GetInstance())
	{
		added.target.objects.push_back(object);
	}
}

void AnimDB::Rem(const VChannel* channel)
{
	for (std::list<AnimChannel>::iterator it = channels.begin(); it != channels.end(); ++it)
	{
		if (it->channel == channel)
		{
			channels.erase(it);
			return;
		}
	}
}

// A script none of whose channels moves a joint that is an object of its
// own is dropped again.
void AnimDB::Add(int script)
{
	const auto [entry, added] = scripts.try_emplace(script);
	if (!added)
	{
		return;
	}

	std::vector<CHANNEL_INSTANCE_INDEX> channel_list;
	DALib::Anim->enumerate_channels2([](CHANNEL_INSTANCE_INDEX channel, void* user)
	{
		static_cast<std::vector<CHANNEL_INSTANCE_INDEX>*>(user)->push_back(channel);
		return true;
	}, script, &channel_list);

	CObject* object = nullptr;
	for (CHANNEL_INSTANCE_INDEX channel : channel_list)
	{
		const Animation::Target target = DALib::Channel->get_channel_target(channel);
		if (target.type == Animation::JOINT)
		{
			object = object_of(target.joint);
			if (object->get_index() == target.joint)
			{
				entry->second.objects.push_back(object);
			}
		}
	}
	if (object != nullptr)
	{
		entry->second.root = GetRoot(object);
	}
	else
	{
		scripts.erase(entry);
	}
}

void AnimDB::Rem(int script)
{
	scripts.erase(script);
}

void AnimDB::Update(float delta)
{
	std::set<INSTANCE_INDEX> roots;
	std::vector<AnimTarget*> moved;

	for (auto& [script, target] : scripts)
	{
		if (roots.insert(target.root->get_index()).second)
		{
			DALib::Anim->update_instance(target.root->get_index(), delta);
		}
		if (target.root->physical != nullptr)
		{
			moved.push_back(&target);
		}
	}

	for (AnimChannel& channel : channels)
	{
		channel.channel->Update(delta);
		roots.insert(channel.target.root->get_index());
		if (channel.target.root->physical != nullptr)
		{
			moved.push_back(&channel.target);
		}
	}

	for (INSTANCE_INDEX root : roots)
	{
		DALib::Engine->update_instance(root, 0, 0.0f);
	}

	std::set<CObject*> objects;
	for (AnimTarget* target : moved)
	{
		for (CObject* object : target->objects)
		{
			objects.insert(object);
			collect_objects(object, object->get_index(), objects);
		}
	}
	for (CObject* object : objects)
	{
		move_physics(object);
	}

	channels.clear();

	for (std::map<int, AnimTarget>::iterator it = scripts.begin(); it != scripts.end(); )
	{
		if (DALib::Anim->script_is_done(it->first))
		{
			it = scripts.erase(it);
		}
		else
		{
			++it;
		}
	}
}

unsigned int AnimDB::Count()
{
	return static_cast<unsigned int>(scripts.size() + channels.size());
}
