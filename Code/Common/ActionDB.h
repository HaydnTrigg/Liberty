#pragma once

#ifndef ACTIONDB_H
#define ACTIONDB_H

#include "Common.h"

/*
 * ActionDB.h
 *
 * The actions an object runs (IAction): a list linked through the actions;
 * add appends, update runs them and releases those that end. operator= is
 * the implicit one.
 */

struct IAction;

struct COMMON_DEC ActionDB
{
	ActionDB() : head(nullptr), tail(nullptr)
	{
	}

	~ActionDB();

	void add(IAction* action);
	IAction* find(const char* id) const;
	void free();
	int get_action_count() const;
	bool remove(IAction* action);
	void update(float delta);

	IAction* head;
	IAction* tail;
};

#endif // ACTIONDB_H
