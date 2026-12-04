#include <Common/INI_Reader.h>
#include <Common/TString.h>

#include "space/CliFuse.h"
#include "space/CliFuseAction.h"

/*
 * space/CliFuse.cpp
 *
 * The client's fuses: a fuse read with its actions, the object it burns on
 * handed to them, and the database of every fuse of Common.dll's fuse ini
 * files. Server.dll has the same code for the server's fuses
 * (Server\Space\ServerFuse.cpp).
 */

ClientFuseDB ClientFuseDB::db;

bool ClientFuse::Read(INI_Reader& ini)
{
	if (!ReadFuseValues(ini))
	{
		return false;
	}

	// The action sections up to the next [fuse].
	while (ini.read_header())
	{
		ClientFuseAction* action;
		if (ini.is_header("start_explosion"))
		{
			action = new StartExplosionAction;
		}
		else if (ini.is_header("start_cam_particles"))
		{
			action = new StartCameraParticlesAction;
		}
		else if (ini.is_header("start_effect"))
		{
			action = new StartEffectAction;
		}
		else if (ini.is_header("impulse"))
		{
			action = new ClientImpulseAction;
		}
		else if (ini.is_header("ignite_fuse"))
		{
			action = new ClientIgniteFuseAction;
		}
		else if (ini.is_header("fuse"))
		{
			break;
		}
		else
		{
			continue;
		}

		// (The actions always read.)
		if (!action->Read(ini))
		{
			delete action;
			return false;
		}

		actions.insert(std::make_pair(action->GetTriggerTime(), static_cast<FuseAction*>(action)));
		if (action->ShouldRandomize())
		{
			randomize = true;
		}
	}
	return true;
}

void ClientFuse::SetOwner(EquippedObj* object)
{
	owner = object;
	for (auto& entry : actions)
	{
		static_cast<ClientFuseAction*>(entry.second)->owner = object;
	}
}

ClientFuseDB::FuseMap& ClientFuseDB::GetFuses()
{
	return db.fuses;
}

void ClientFuseDB::Shutdown()
{
	for (auto& entry : db.fuses)
	{
		delete entry.second;
	}
	db.fuses.clear();
}

void ClientFuseDB::Load()
{
	for (const TString<260>& file : m_FuseINIFiles)
	{
		db.LoadFile(file.data);
	}
}

// The [fuse] sections of the file; of two fuses of one name the first is
// kept.
void ClientFuseDB::LoadFile(const char* file)
{
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		return;
	}

	// ClientFuse::Read stops at the next [fuse] section: it is read without
	// reading another header.
	ini.read_header();
	while (!ini.is_end())
	{
		if (ini.is_header("fuse"))
		{
			ClientFuse* fuse = new ClientFuse;
			if (fuse->Read(ini) && fuses.find(fuse->Name().id) == fuses.end())
			{
				fuses.insert(std::make_pair(fuse->Name().id, fuse));
			}
			else
			{
				delete fuse;
			}
		}
		else
		{
			ini.read_header();
		}
	}
}
