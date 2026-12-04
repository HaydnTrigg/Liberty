#include <stdlib.h>
#include <string.h>

#include <Common/Archetype.h>
#include <Common/CObject.h>
#include <Common/CacheString.h>
#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <DALib/DALib.h>
#include <EngBase/IHardpoint.h>
#include <x86math/3dMath.h>

#include "cmn/EffectArch.h"
#include "space/ClientHandlers.h"
#include "space/CliFuse.h"
#include "space/CliFuseAction.h"
#include "space/CreateEffect.h"
#include "space/Explosion.h"
#include "space/GameObject.h"
#include "space/ObjDB.h"

/*
 * space/CliFuseAction.cpp
 *
 * The client's fuse actions: each one's ini values (Read), the archetype it
 * holds while loaded (Load / UnLoad), what it does when the fuse burns past
 * its time (Trigger) or is put out (UnTrigger), and the copy of its values
 * (CopyArchProperties). Server.dll's Server\Space\ServerFuseAction.cpp is
 * the same for the server's actions.
 */

namespace
{
	// The explosions the client sets off itself: those of the process
	// "none" (the server deals with the objects that shatter or disappear).
	const int EXPLOSION_PROCESS_NONE = 2;

	// The hardpoint name of the object's own root.
	const char* const ROOT_HARDPOINT = "ROOT";

	// A pos_offset value.
	Vector ReadVector(INI_Reader& ini)
	{
		Vector v;
		v.x = ini.get_value_float(0);
		v.y = ini.get_value_float(1);
		v.z = ini.get_value_float(2);
		return v;
	}
}

//----------------------------------------------------------------------------
// StartExplosionAction
//----------------------------------------------------------------------------

bool StartExplosionAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ReadFuseActionValue(ini))
		{
			continue;
		}
		if (ini.is_value("explosion"))
		{
			explosion = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("hardpoint"))
		{
			hardpoint = CacheString(ini.get_value_string());
		}
		else if (ini.is_value("pos_offset"))
		{
			posOffset = ReadVector(ini);
		}
	}
	return true;
}

void StartExplosionAction::CopyArchProperties(const StartExplosionAction& src)
{
	FuseAction::CopyArchProperties(src);
	explosion = src.explosion;
	hardpoint = src.hardpoint;
	posOffset = src.posOffset;
}

// The explosion set off at the hardpoint, moved by the offset.
void StartExplosionAction::Trigger(unsigned int id, unsigned short subObj)
{
	if (!IsTriggered())
	{
		Archetype::Explosion* arch = Archetype::GetExplosion(explosion);
		if (arch != nullptr && arch->process == EXPLOSION_PROCESS_NONE)
		{
			INSTANCE_INDEX parent;
			HardpointInfo hp;
			if (FindHardpoint_OS(owner->get_index(), hardpoint, parent, hp))
			{
				HardpointToWorld(parent, hp);
				IAction* action = Explosion_CreateAction(arch, owner, mul(hp.orientation, posOffset) + hp.point);
				if (action != nullptr)
				{
					owner->actions.add(action);
				}
			}
		}
	}
	FuseAction::Trigger(id, subObj);
}

void StartExplosionAction::UnTrigger(unsigned short subObj)
{
	FuseAction::UnTrigger(subObj);
	if (triggeredSubObjs.empty())
	{
		triggered = false;
	}
}

int StartExplosionAction::Load()
{
	arch = Archetype::GetExplosion(explosion);
	if (arch != nullptr)
	{
		Explosion_AddRef(arch);
	}
	return FuseAction::Load();
}

int StartExplosionAction::UnLoad()
{
	if (arch != nullptr)
	{
		Explosion_Release(arch);
	}
	return FuseAction::UnLoad();
}

//----------------------------------------------------------------------------
// StartCameraParticlesAction
//----------------------------------------------------------------------------

bool StartCameraParticlesAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (!ReadFuseActionValue(ini) && ini.is_value("effect"))
		{
			effect = ID_String(ini.get_value_string());
		}
	}
	return true;
}

void StartCameraParticlesAction::CopyArchProperties(const StartCameraParticlesAction& src)
{
	FuseAction::CopyArchProperties(src);
	effect = src.effect;
}

// The camera's particles at the owner.
void StartCameraParticlesAction::Trigger(unsigned int id, unsigned short subObj)
{
	if (!IsTriggered())
	{
		cameraEffectFactory.create(effect, owner->get_transform(), Vector(0.0f, 0.0f, 0.0f), nullptr);
	}
	FuseAction::Trigger(id, subObj);
}

void StartCameraParticlesAction::UnTrigger(unsigned short subObj)
{
	FuseAction::UnTrigger(subObj);
	if (triggeredSubObjs.empty())
	{
		triggered = false;
	}
}

int StartCameraParticlesAction::Load()
{
	arch = EffectArch_Find(effect.id);
	if (arch != nullptr)
	{
		arch->AddRef(false);
	}
	return FuseAction::Load();
}

int StartCameraParticlesAction::UnLoad()
{
	if (arch != nullptr)
	{
		arch->Release();
	}
	return FuseAction::UnLoad();
}

//----------------------------------------------------------------------------
// StartEffectAction
//----------------------------------------------------------------------------

StartEffectAction::~StartEffectAction()
{
	instance.release();
}

// effect, attached, hardpoint (one more each time), pos_offset / ori_offset
// (of the last hardpoint).
bool StartEffectAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ReadFuseActionValue(ini))
		{
			continue;
		}
		if (ini.is_value("effect"))
		{
			effect = ID_String(ini.get_value_string());
		}
		else if (ini.is_value("attached"))
		{
			attached = ini.get_value_bool(0);
		}
		else if (ini.is_value("hardpoint"))
		{
			Attachment attachment;
			attachment.hardpoint = CacheString(ini.get_value_string());
			attachments.push_back(attachment);
		}
		else if (ini.is_value("pos_offset"))
		{
			if (!attachments.empty())
			{
				attachments.back().offset.translation = ReadVector(ini);
			}
			else
			{
				ini.log_link("StartEffectAction::Read() pos_offset precedes any hardpoint.  Ignored.");
			}
		}
		else if (ini.is_value("ori_offset"))
		{
			if (!attachments.empty())
			{
				const float pitch = ini.get_value_float(0);
				const float roll = ini.get_value_float(1);
				const float yaw = ini.get_value_float(2);
				attachments.back().offset.set_orientation(pitch, roll, yaw);
			}
			else
			{
				ini.log_link("StartEffectAction::Read() ori_offset precedes any hardpoint.  Ignored.");
			}
		}
	}
	return true;
}

void StartEffectAction::CopyArchProperties(const StartEffectAction& src)
{
	FuseAction::CopyArchProperties(src);
	effect = src.effect;
	attached = src.attached;
	attachments = src.attachments;
}

// The effect at one of the hardpoints - the first one found, from a random
// one on (none given: the owner's root) - attached to it and kept, or else
// at its place in the world, moving with the owner.
void StartEffectAction::Trigger(unsigned int id, unsigned short subObj)
{
	if (!IsTriggered())
	{
		INSTANCE_INDEX index = -1;
		Transform transform;
		bool found = false;

		if (attachments.empty())
		{
			index = owner->get_index();
			found = true;
		}
		else
		{
			const int count = static_cast<int>(attachments.size());
			int i = rand() * count / (RAND_MAX + 1);
			const int start = i;
			do
			{
				const Attachment& attachment = attachments[i];
				if (_stricmp(attachment.hardpoint, ROOT_HARDPOINT) == 0)
				{
					index = owner->get_index();
					transform = attachment.offset;
					found = true;
				}
				else
				{
					HardpointInfo hp;
					if (FindHardpoint_OS(owner->get_index(), attachment.hardpoint, index, hp))
					{
						transform.translation = mul(hp.orientation, attachment.offset.translation) + hp.point;
						transform.set_orientation(mul(hp.orientation, attachment.offset));
						found = true;
					}
				}

				if (++i == count)
				{
					i = 0;
				}
			}
			while (i != start && !found);
		}

		if (found && attached && index != -1)
		{
			basicEffectFactory.create(effect, owner, index, transform, &instance);
		}
		else if (found)
		{
			const Transform world = DALib::Engine->get_transform(index) * transform;
			basicEffectFactory.create(effect, world, owner->get_velocity(), nullptr);
		}
	}
	FuseAction::Trigger(id, subObj);
}

// Put out on its last sub-object: the effect taken off the owner (or let go).
void StartEffectAction::UnTrigger(unsigned short subObj)
{
	FuseAction::UnTrigger(subObj);
	if (triggeredSubObjs.empty())
	{
		if (!owner->effects.remove(instance))
		{
			instance.release();
		}
		triggered = false;
	}
}

int StartEffectAction::Load()
{
	arch = EffectArch_Find(effect.id);
	if (arch != nullptr)
	{
		arch->AddRef(false);
	}
	return FuseAction::Load();
}

int StartEffectAction::UnLoad()
{
	if (arch != nullptr)
	{
		arch->Release();
	}
	return FuseAction::UnLoad();
}

//----------------------------------------------------------------------------
// ClientImpulseAction
//----------------------------------------------------------------------------

bool ClientImpulseAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (ReadFuseActionValue(ini))
		{
			continue;
		}
		if (ini.is_value("hardpoint"))
		{
			hardpoint = CacheString(ini.get_value_string());
		}
		else if (ini.is_value("force"))
		{
			force = ini.get_value_float(0);
		}
		else if (ini.is_value("radius"))
		{
			radius = ini.get_value_float(0);
		}
		else if (ini.is_value("pos_offset"))
		{
			posOffset = ReadVector(ini);
		}
	}
	return true;
}

void ClientImpulseAction::CopyArchProperties(const ClientImpulseAction& src)
{
	FuseAction::CopyArchProperties(src);
	hardpoint = src.hardpoint;
	force = src.force;
	radius = src.radius;
	posOffset = src.posOffset;
}

// A push from the hardpoint (moved by the offset) on every plain object of
// the database (debris ...): away from the point, the force falling off
// linearly to the radius, straight up at the point itself. (The objects are
// expected to have their Common.dll object: the cast is not tested.)
void ClientImpulseAction::Trigger(unsigned int id, unsigned short subObj)
{
	if (!IsTriggered())
	{
		INSTANCE_INDEX parent = -1;
		HardpointInfo hp;
		if (FindHardpoint_PS(owner->get_index(), hardpoint, parent, hp))
		{
			HardpointToWorld(owner->get_index(), hp);
			const Vector point = transpose_mul(hp.orientation, posOffset) + hp.point;

			if (radius > 0.0001 && force > 0.0001)
			{
				for (GameObject* object = ObjDB_First(OBJDB_OBJECT); object != nullptr; object = object->next)
				{
					CObject* cobj = CObject::cast(object);
					Vector impulse = cobj->get_position() - point;
					const float distance = impulse.magnitude();
					if (force > 0.0f && distance < radius)
					{
						if (distance < 0.0001)
						{
							impulse.set(0.0f, force, 0.0f);
						}
						else
						{
							impulse *= static_cast<float>((1.0 - distance / radius) * force / distance);
						}
						cobj->add_impulse(impulse);
					}
				}
			}
		}
	}
	FuseAction::Trigger(id, subObj);
}

//----------------------------------------------------------------------------
// ClientIgniteFuseAction
//----------------------------------------------------------------------------

bool ClientIgniteFuseAction::Read(INI_Reader& ini)
{
	while (ini.read_value())
	{
		if (!ReadFuseActionValue(ini) && ini.is_value("fuse"))
		{
			fuse = ID_String(ini.get_value_string());
		}
	}
	return true;
}

void ClientIgniteFuseAction::CopyArchProperties(const ClientIgniteFuseAction& src)
{
	FuseAction::CopyArchProperties(src);
	fuse = src.fuse;
}

// The fuse it lights loaded (once).
//
// The fuse is looked up without a test for "not found" in the shipped code
// (it read the end node's value); here an unknown fuse is skipped (BUGS.md).
int ClientIgniteFuseAction::Load()
{
	if (!loaded)
	{
		loaded = true;
		const ClientFuseDB::FuseMap& fuses = ClientFuseDB::GetFuses();
		auto found = fuses.find(fuse.id);
		if (found != fuses.end() && found->second != nullptr)
		{
			found->second->Load();
		}
	}
	return FuseAction::Load();
}

int ClientIgniteFuseAction::UnLoad()
{
	if (loaded)
	{
		loaded = false;
		const ClientFuseDB::FuseMap& fuses = ClientFuseDB::GetFuses();
		auto found = fuses.find(fuse.id);
		if (found != fuses.end() && found->second != nullptr)
		{
			found->second->UnLoad();
		}
	}
	return FuseAction::UnLoad();
}
