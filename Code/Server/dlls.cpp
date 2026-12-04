#include <math.h>
#include <stdlib.h>
#include <string.h>

#include <list>

#include <windows.h>

#include <Common/CFLIDMaker.h>
#include <Common/INI_Reader.h>
#include <Common/TString.h>

#include "ServerInternal.h"

/*
 * dlls.cpp
 *
 * The controllers: the content DLLs (Content.dll, the "Initial SP DLLs" /
 * "Initial MP DLLs" of the startup ini) that pub::Controller::Create loads
 * and asks for an instance through their exports CreateInstance and
 * DestroyInstance. Messages go to one controller or to all of them in the
 * order of their priority; the heartbeat to those that asked for one.
 *
 * While messages are being sent the list must not change: controllers made
 * then wait in a list of their own until the sending is over, and destroyed
 * ones are only noted and taken out at the next update.
 */

namespace
{
	// What a content DLL's instance offers the server: the messages.
	struct IController
	{
		virtual void Message(int message, const void* data) = 0;
	};

	typedef IController* (__cdecl* CreateInstanceProc)(unsigned int id, const char* name,
		const pub::Controller::CreateParms* parms);
	typedef void (__cdecl* DestroyInstanceProc)(IController* instance);

	// One controller: the DLL, its instance and its heartbeat.
	struct ControllerEntry
	{
		// Loads the DLL (reported if it is not found).
		void Load(const char* dll, pub::Controller::PRIORITY order)
		{
			priority = order;
			module = pub::DLL_LoadLibrary(dll);
			if (module == nullptr)
			{
				SERVER_ERROR("failed create DLL instance '%s' (make sure file exists)\n", dll);
			}
		}

		// Asks the DLL for an instance. (False for a DLL that did not load or
		// lacks the export; the original called it regardless.)
		bool CreateInstance(unsigned int controller_id, const char* name, const pub::Controller::CreateParms* parms)
		{
			RefreshLoadingProgress();

			instance = nullptr;
			if (module != nullptr)
			{
				CreateInstanceProc create = reinterpret_cast<CreateInstanceProc>(GetProcAddress(module, "CreateInstance"));
				if (create != nullptr)
				{
					instance = create(controller_id, name, parms);
				}
			}
			return instance != nullptr;
		}

		// Destroys the instance and frees the DLL.
		void Unload()
		{
			if (module != nullptr)
			{
				DestroyInstanceProc destroy = reinterpret_cast<DestroyInstanceProc>(GetProcAddress(module, "DestroyInstance"));
				if (destroy != nullptr && instance != nullptr)
				{
					destroy(instance);
				}
				FreeLibrary(module);
			}
			instance = nullptr;
			module = nullptr;
		}

		// The order ShutdownControllers destroys them in (by id).
		bool operator<(const ControllerEntry& other) const
		{
			return id < other.id;
		}

		IController* instance;
		HMODULE module;
		float interval;							// heartbeat interval in seconds (< 0: none)
		float elapsed;							// time since the last heartbeat
		unsigned int id;
		pub::Controller::PRIORITY priority;		// the list is sorted by it
	};

	typedef std::list<ControllerEntry> ControllerList;

	// The priorities of the startup ini's DLL lines.
	struct PriorityName
	{
		const char* name;
		pub::Controller::PRIORITY priority;
	};

	const PriorityName priorityNames[] =
	{
		{ "HIGHEST", static_cast<pub::Controller::PRIORITY>(0) },
		{ "ABOVE_NORMAL", static_cast<pub::Controller::PRIORITY>(1) },
		{ "NORMAL", static_cast<pub::Controller::PRIORITY>(2) },
		{ "BELOW_NORMAL", static_cast<pub::Controller::PRIORITY>(3) },
		{ "LOWEST", static_cast<pub::Controller::PRIORITY>(4) },
	};

	// The directory of the controller DLLs (the startup ini's "path").
	TString<260> dllPath;

	// The controllers, by priority.
	ControllerList controllers;

	// The controllers made while messages were sent.
	ControllerList pending;

	// The controllers destroyed while messages were sent.
	std::list<ControllerList::iterator> destroyed;

	// > 0 while messages are sent.
	int sending = 0;

	// The controller of an id, also among the pending ones; null if none.
	ControllerEntry* FindController(const unsigned int& id)
	{
		for (ControllerEntry& controller : controllers)
		{
			if (controller.id == id)
			{
				return &controller;
			}
		}
		for (ControllerEntry& controller : pending)
		{
			if (controller.id == id)
			{
				return &controller;
			}
		}
		return nullptr;
	}

	// Puts a controller into the list behind those of the same priority.
	ControllerList::iterator AddController(const ControllerEntry& entry)
	{
		ControllerList::iterator position = controllers.begin();
		while (position != controllers.end() && position->priority < entry.priority)
		{
			++position;
		}
		return controllers.insert(position, entry);
	}

	// The end of a round of messages: the controllers made meanwhile join.
	void EndSending()
	{
		if (--sending == 0)
		{
			for (const ControllerEntry& entry : pending)
			{
				AddController(entry);
			}
			pending.clear();
		}
	}
}

int SendControllerMessage(int message, const void* data)
{
	const unsigned int all = 0;
	return pub::Controller::_SendMessage(all, message, data);
}

void UpdateControllers(float delta)
{
	for (ControllerList::iterator it : destroyed)
	{
		it->Unload();
		controllers.erase(it);
	}
	destroyed.clear();

	sending++;

	for (ControllerEntry& controller : controllers)
	{
		if (controller.interval >= 0.0f)
		{
			controller.elapsed += delta;
			if (controller.elapsed >= controller.interval)
			{
				// The time of the whole intervals that passed.
				const double beats = floor(controller.elapsed / controller.interval);
				float time = static_cast<float>(beats * controller.interval);
				controller.instance->Message(CONTROLLER_MSG_HEARTBEAT, &time);
				controller.elapsed -= time;
			}
		}
	}

	EndSending();
}

bool IsController(const unsigned int& id)
{
	return FindController(id) != nullptr;
}

void LoadControllers(const char* ini_file)
{
	INI_Reader ini;
	if (!ini.open(ini_file, false))
	{
		return;
	}

	while (ini.read_header())
	{
		RefreshLoadingProgress();

		if (!(ini.is_header("Initial SP DLLs") && SinglePlayer()) && !(ini.is_header("Initial MP DLLs") && !SinglePlayer()))
		{
			continue;
		}

		while (ini.read_value())
		{
			if (ini.is_value("path"))
			{
				dllPath = ini.get_value_string();
			}
			else if (ini.is_value("DLL"))
			{
				const TString<260> dll = ini.get_value_string(0);
				const TString<260> name = ini.get_value_string(1);
				const TString<32> order = ini.get_value_string(2);

				// (An unknown priority is NORMAL; the original used an
				// uninitialised value.)
				pub::Controller::PRIORITY priority = static_cast<pub::Controller::PRIORITY>(2);
				for (const PriorityName& entry : priorityNames)
				{
					if (_stricmp(entry.name, order.data) == 0)
					{
						priority = entry.priority;
						break;
					}
				}

				pub::Controller::Create(dll.data, name.data, nullptr, priority);
			}
		}
	}
}

void ShutdownControllers()
{
	// The newest first.
	controllers.sort();
	for (ControllerList::reverse_iterator it = controllers.rbegin(); it != controllers.rend(); ++it)
	{
		pub::Controller::Destroy(it->id);
	}

	UpdateControllers(0.0f);
}

HINSTANCE pub::DLL_LoadLibrary(const char* file)
{
	char path[MAX_PATH];

	if (file[0] == '\\' || (file[0] != 0 && file[1] == ':'))
	{
		CopyTruncated(path, sizeof(path), file);
	}
	else
	{
		// (A name too long for the path fails; the original overran the
		// buffer.)
		if (strlen(dllPath.data) + strlen(file) + 2 > MAX_PATH)
		{
			SERVER_WARNING("failed to load mission DLL '%s'\n", file);
			return nullptr;
		}

		char relative[MAX_PATH];
		_makepath(relative, nullptr, dllPath.data, file, nullptr);
		if (_fullpath(path, relative, MAX_PATH) == nullptr)
		{
			CopyTruncated(path, sizeof(path), relative);
		}
	}

	HINSTANCE module = LoadLibraryA(path);
	if (module == nullptr)
	{
		SERVER_WARNING("failed to load mission DLL '%s'\n", path);
	}
	return module;
}

unsigned int pub::Controller::Create(const char* dll, const char* name, const CreateParms* parms, PRIORITY priority)
{
	const unsigned int id = CFLIDMaker::GetInstance()->AllocateObjectID();
	if ((id & 0x3FFFFFFF) == 0)
	{
		return id;
	}

	ControllerEntry entry;
	entry.instance = nullptr;
	entry.module = nullptr;
	entry.id = id;
	entry.elapsed = 0.0f;
	entry.interval = -1.0f;
	entry.Load(dll, priority);

	if (sending != 0)
	{
		pending.push_back(entry);
		ControllerEntry& controller = pending.back();
		if (!controller.CreateInstance(id, name, parms))
		{
			controller.Unload();
			pending.pop_back();
			return 0;
		}
	}
	else
	{
		ControllerList::iterator it = AddController(entry);
		if (!it->CreateInstance(id, name, parms))
		{
			it->Unload();
			controllers.erase(it);
			return 0;
		}
	}

	return id;
}

void pub::Controller::Destroy(unsigned int controller)
{
	for (ControllerList::iterator it : destroyed)
	{
		if (it->id == controller)
		{
			return;
		}
	}

	// As shipped: a controller still waiting in the pending list is not found.
	for (ControllerList::iterator it = controllers.begin(); it != controllers.end(); ++it)
	{
		if (it->id == controller)
		{
			destroyed.push_back(it);

			const unsigned int id = it->id;
			SendControllerMessage(CONTROLLER_MSG_DESTROYED, &id);
		}
	}
}

int pub::Controller::SetHeartbeatInterval(const unsigned int& controller, float interval)
{
	ControllerEntry* entry = FindController(controller);
	if (entry == nullptr)
	{
		return -2;
	}

	// A random phase, so that the heartbeats of the controllers spread.
	entry->interval = interval;
	entry->elapsed = interval * (static_cast<float>(rand()) / 32768.0f);
	return 0;
}

int pub::Controller::_SendMessage(const unsigned int& controller, int message, const void* data)
{
	RefreshLoadingProgress();

	if ((controller & 0x3FFFFFFF) == 0)
	{
		sending++;
		for (ControllerEntry& entry : controllers)
		{
			entry.instance->Message(message, data);
		}
		EndSending();
		return 0;
	}

	ControllerEntry* entry = FindController(controller);
	if (entry == nullptr)
	{
		return -2;
	}
	entry->instance->Message(message, data);
	return 0;
}
