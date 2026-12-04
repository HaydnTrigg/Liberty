
#include <Common/INI_Reader.h>
#include <Common/TString.h>

#include "Space/ServerFuse.h"
#include "Space/ServerFuseAction.h"
#include "Space/ServerFuseDB.h"

/*
 * ServerFuse.cpp
 *
 * The server's fuses: reading a fuse with its actions, and the database of
 * all fuses.
 */

ServerFuseDB ServerFuseDB::db;

bool ServerFuse::Read(INI_Reader& ini)
{
	if (!ReadFuseValues(ini))
	{
		return false;
	}

	// The action sections up to the next [fuse].
	while (ini.read_header())
	{
		ServerFuseAction* action;
		if (ini.is_header("ignite_fuse"))
		{
			action = new IgniteFuseAction;
		}
		else if (ini.is_header("destroy_root"))
		{
			destroyRoot = true;
			action = new DestroyRootAction;
		}
		else if (ini.is_header("damage_root"))
		{
			action = new DamageRootAction;
		}
		else if (ini.is_header("destroy_group"))
		{
			action = new DestroyGroupAction;
		}
		else if (ini.is_header("damage_group"))
		{
			action = new DamageGroupAction;
		}
		else if (ini.is_header("destroy_hp_attachment"))
		{
			action = new DestroyHardpointAttachmentAction;
		}
		else if (ini.is_header("damage_hp_attachment"))
		{
			action = new DamageHardpointAttachmentAction;
		}
		else if (ini.is_header("impulse"))
		{
			action = new ImpulseAction;
		}
		else if (ini.is_header("tumble"))
		{
			action = new TumbleAction;
		}
		else if (ini.is_header("make_invincible"))
		{
			action = new MakeInvincibleAction;
		}
		else if (ini.is_header("dump_cargo"))
		{
			action = new DumpCargoAction;
		}
		else if (ini.is_header("fuse"))
		{
			break;
		}
		else
		{
			continue;
		}

		// (As shipped: an action that does not read is not freed; they all
		// read.)
		if (action->Read(ini))
		{
			actions.insert(std::make_pair(action->GetTriggerTime(), static_cast<FuseAction*>(action)));
			if (action->ShouldRandomize())
			{
				randomize = true;
			}
		}
	}
	return true;
}

void ServerFuse::SetOwner(EqObj* object)
{
	owner = object;
	for (auto& entry : actions)
	{
		static_cast<ServerFuseAction*>(entry.second)->owner = object;
	}
}

ServerFuseDB::FuseMap& ServerFuseDB::GetFuses()
{
	return db.fuses;
}

void ServerFuseDB::Load()
{
	for (const TString<260>& file : m_FuseINIFiles)
	{
		db.LoadFile(file.data);
	}
}

void ServerFuseDB::Shutdown()
{
	for (auto& entry : db.fuses)
	{
		delete entry.second;
	}
	db.fuses.clear();
}

void ServerFuseDB::LoadFile(const char* file)
{
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		return;
	}

	// ServerFuse::Read stops at the next [fuse] section: it is read without
	// reading another header.
	ini.read_header();
	while (!ini.is_end())
	{
		if (!ini.is_header("fuse"))
		{
			ini.read_header();
			continue;
		}

		// The first fuse of a name is kept. (A fuse that does not read, or a
		// second one of a name, is freed; the original kept them.)
		ServerFuse* fuse = new ServerFuse;
		if (fuse->Read(ini) && fuses.find(fuse->Name().id) == fuses.end())
		{
			fuses[fuse->Name().id] = fuse;
		}
		else
		{
			delete fuse;
		}
	}
}
