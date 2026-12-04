#include <stdlib.h>
#include <string.h>

#include <DALib/DALib.h>
#include <ReadFile/FileSys.h>
#include <THORN/ThornInterface.h>

#include "Common.h"
#include "CommonInternal.h"
#include "Csys.h"

/*
 * ThornScript.cpp
 *
 * Helpers around thorn's script engine: load a .thn script into an
 * IScriptEngine component, release it, read an entity's user strings, find
 * the coordinate system of an actor.
 */

// A script engine that has read the script file (through a "DOS" file
// system); null, reported, for an empty name or a file that cannot be read.
IScriptEngine* ThornScriptLoad(const char* file_name)
{
	if (file_name == nullptr || file_name[0] == '\0')
	{
		COMMON_WARNING("%s", "Skipping null script filename...\n");
		return nullptr;
	}

	IScriptEngine* engine = nullptr;
	IDAComponent* component = nullptr;
	AGGDESC desc(CLSID_ScriptEngine);
	DALib::Dacom->CreateInstance(&desc, reinterpret_cast<void**>(&component));
	component->QueryInterface(IID_IScriptEngine, reinterpret_cast<void**>(&engine));
	component->Release();

	IFileSystem* file_system;
	DAEngine_create_filesystem(file_name, &file_system, "DOS");
	if (file_system == nullptr)
	{
		COMMON_ERROR("Cannot load script file %s\n", file_name);
		engine->Release();
		return nullptr;
	}
	engine->read_script_file(file_system);
	DAEngine_release_filesystem(&file_system);
	return engine;
}

void ThornScriptDestroy(IScriptEngine** script)
{
	if (*script != nullptr)
	{
		(*script)->Release();
		*script = nullptr;
	}
}

void DAEngine_release_filesystem(IFileSystem** file_system)
{
	if (*file_system != nullptr)
	{
		(*file_system)->Release();
		*file_system = nullptr;
	}
}

// The coordinate system of the actor's deformable: the deformable entity
// whose user string "actor" is the name (without a name the first deformable
// that is not the player's), at its floor height. Identity when there is
// none. As shipped, the entities are looked up by their index as an entity
// id.
Csys ThornScriptGetCsys(IScriptEngine* script, const char* entity)
{
	Csys csys;
	csys.set_identity();
	if (script == nullptr)
	{
		return csys;
	}

	const int count = static_cast<int>(script->get_entity_count());
	for (int i = 0; i < count; i++)
	{
		const ThornCompoundEntity* data = static_cast<const ThornCompoundEntity*>(script->get_entity_data(i));
		if (data == nullptr || data->m_entityType != K_ENTITY_DEFORMABLE)
		{
			continue;
		}
		const char* const actor = ThornGetUserString(script, i, "actor");
		const bool found = entity == nullptr ? actor == nullptr || _stricmp(actor, "player") != 0
			: actor != nullptr && _stricmp(actor, entity) == 0;
		if (found)
		{
			csys.init(data->m_position, data->m_orientation);
			csys.pos.y = data->floor_height;
			return csys;
		}
	}
	return csys;
}

// The user string of the entity at the index; null if it has none.
const char* ThornGetUserString(IScriptEngine* script, int entity, const char* name)
{
	const char* text = nullptr;
	const S32 id = script->get_entity_id(entity);
	if (script->get_entity_user_string(id, name, text) != GR_OK)
	{
		text = nullptr;
	}
	return text;
}

// The user string as a float; false if there is none.
bool ThornGetUserFloat(IScriptEngine* script, int entity, const char* name, float* value)
{
	const char* const text = ThornGetUserString(script, entity, name);
	if (text == nullptr)
	{
		return false;
	}
	*value = static_cast<float>(atof(text));
	return true;
}

// The user string as an int; false if there is none.
bool ThornGetUserInt(IScriptEngine* script, int entity, const char* name, int* value)
{
	const char* const text = ThornGetUserString(script, entity, name);
	if (text == nullptr)
	{
		return false;
	}
	*value = atol(text);
	return true;
}

// How an entity is rendered, from its "usr_flg" bits: 2 for bit 1, else 1 for
// bit 0, else 0. The name is not read.
unsigned long ThornGetRenderType(const ThornEntity* entity, const char*)
{
	if ((entity->m_userFlag & 2) != 0)
	{
		return 2;
	}
	if ((entity->m_userFlag & 1) != 0)
	{
		return 1;
	}
	return 0;
}
