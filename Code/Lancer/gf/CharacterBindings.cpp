#include <string.h>

#include "gf/CharacterBindings.h"

/*
 * gf/CharacterBindings.cpp
 *
 * The characters a script sequence's scripts bind their actors to, by name.
 */

void CharacterBindings::add(CharacterObject* character, const char* name)
{
	bindings.push_back({ character, name != nullptr ? name : "" });
}

CharacterObject* CharacterBindings::first()
{
	if (bindings.empty())
	{
		return nullptr;
	}
	return bindings.front().character;
}

CharacterObject* CharacterBindings::find(const char* name)
{
	for (const CharacterBinding& binding : bindings)
	{
		if (_stricmp(binding.name.c_str(), name) == 0)
		{
			return binding.character;
		}
	}
	return nullptr;
}
