#pragma once

#ifndef IACTION_H
#define IACTION_H

#include <stddef.h>

#include "Common.h"

/*
 * IAction.h
 *
 * An action of an object's ActionDB (a docking lane's, for example): update
 * runs it every frame, false ends it and the ActionDB releases it. Actions
 * live on Common.dll's heap (their own operator new / delete) and are linked
 * by their Node base. The copy constructor and operator= are the implicit
 * ones.
 */

// The link of an intrusive singly linked list.
template <class T>
class Node
{
public:
	Node() : next(nullptr)
	{
	}

	T* next;
};

struct COMMON_DEC IAction : public Node<IAction>
{
	virtual const char* get_id() const;
	// Runs the action for 'delta' seconds; false ends it.
	virtual bool update(float delta) = 0;
	virtual ~IAction();

	IAction()
	{
	}

	static void operator delete(void* p);
	static void* operator new(size_t size);
};

#endif // IACTION_H
