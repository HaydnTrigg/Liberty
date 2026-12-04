#pragma once

#ifndef LANCER_GF_CHARACTERBINDINGS_H
#define LANCER_GF_CHARACTERBINDINGS_H

#include <list>
#include <string>

/*
 * gf/CharacterBindings.h
 *
 * The characters a script sequence's scripts bind their actors to
 * (gf/CharacterBindings.cpp). A sequence has one and hands it to its scripts; a
 * script's actor is the first character or the one of the actor's name, by
 * the script's character binding method.
 */

class CharacterObject;

struct CharacterBinding
{
	CharacterObject*	character;
	std::string			name;
};

class CharacterBindings
{
public:
	// The character under that name (nullptr: "").
	void add(CharacterObject* character, const char* name);

	// The first character bound (nullptr: none).
	CharacterObject* first();

	// The character of that name, without case (nullptr: none).
	CharacterObject* find(const char* name);

	std::list<CharacterBinding>		bindings;
};

#endif // LANCER_GF_CHARACTERBINDINGS_H
