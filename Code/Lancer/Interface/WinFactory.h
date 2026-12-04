#pragma once

#ifndef LANCER_INTERFACE_WINFACTORY_H
#define LANCER_INTERFACE_WINFACTORY_H

#include <Common/TString.h>

#include "Interface/Win3D.h"

/*
 * Interface/WinFactory.h
 *
 * The window factories. Each window class's unit keeps one static
 * WINFACTORY<T> named after the class (the window type); it adds itself to
 * Interface/Win3D.cpp's list when it is constructed. Win3D_CreateWindow
 * finds the factory by the type and has it make the window: the window is
 * constructed, given the type's name and set up (setup()); a window whose
 * set-up fails is deleted.
 */

struct WinFactory;

// A factory put at the head of the list / taken out of it.
void Win3D_AddFactory(WinFactory* factory);
void Win3D_RemoveFactory(WinFactory* factory);

struct WinFactory
{
	WinFactory(const char* type) : next(nullptr), name(type)
	{
		Win3D_AddFactory(this);
	}

	~WinFactory()
	{
		Win3D_RemoveFactory(this);
	}

	// A window of the type under the parent (nullptr: its set-up failed).
	virtual Win3D* create(Win3D* parent, MsgArg param) = 0;

	WinFactory* next;
	TString<32> name;			// the windows' type
};

template <class T>
struct WINFACTORY : public WinFactory
{
	WINFACTORY(const char* name) : WinFactory(name)
	{
	}

	Win3D* create(Win3D* parent, MsgArg param) override
	{
		T* window = new T;
		window->type = name;
		if (!window->setup(parent, param))
		{
			delete window;
			return nullptr;
		}
		return window;
	}
};

#endif // LANCER_INTERFACE_WINFACTORY_H
