#include <stdlib.h>
#include <string.h>

#include "ActionDB.h"
#include "IAction.h"

/*
 * ActionDB.cpp
 *
 * A list of actions that run until they are done: update runs each and
 * deletes those that are done. The list owns its actions.
 */

// No name.
const char* IAction::get_id() const
{
	return "";
}

IAction::~IAction()
{
}

void* IAction::operator new(size_t size)
{
	return malloc(size);
}

void IAction::operator delete(void* p)
{
	free(p);
}

ActionDB::~ActionDB()
{
	free();
}

// Appends the action.
void ActionDB::add(IAction* action)
{
	if (tail != nullptr)
	{
		tail->next = action;
	}
	else
	{
		head = action;
	}
	tail = action;
}

// Runs the actions; one that is done is removed.
void ActionDB::update(float delta)
{
	IAction* action = head;
	while (action != nullptr)
	{
		IAction* const following = action->next;
		if (!action->update(delta))
		{
			remove(action);
		}
		action = following;
	}
}

// Unlinks the action and deletes it, whether it was in the list or not;
// answers whether it was.
bool ActionDB::remove(IAction* action)
{
	IAction* previous = nullptr;
	IAction* current;
	for (current = head; current != nullptr; current = current->next)
	{
		if (current == action)
		{
			if (previous != nullptr)
			{
				previous->next = current->next;
			}
			else
			{
				head = current->next;
			}
			if (current == tail)
			{
				tail = previous;
			}
			action->next = nullptr;
			break;
		}
		previous = current;
	}

	const bool found = current == action;
	delete action;
	return found;
}

// The action with that id (null for none).
IAction* ActionDB::find(const char* id) const
{
	for (IAction* action = head; action != nullptr; action = action->next)
	{
		if (strcmp(id, action->get_id()) == 0)
		{
			return action;
		}
	}
	return nullptr;
}

int ActionDB::get_action_count() const
{
	int count = 0;
	for (const IAction* action = head; action != nullptr; action = action->next)
	{
		count++;
	}
	return count;
}

// Deletes every action.
void ActionDB::free()
{
	IAction* action = head;
	while (action != nullptr)
	{
		IAction* const following = action->next;
		delete action;
		action = following;
	}
	head = nullptr;
	tail = nullptr;
}
