#pragma once

#ifndef STATEMACHINE_H
#define STATEMACHINE_H

#include "Common.h"

/*
 * StateMachine.h
 *
 * A state machine: the current state, the next one and whether a change is
 * pending. process() hands an event to handle_event for the current state,
 * and for the "any state" constant -1 when the current state does not
 * handle it; a state change set while it runs is carried out after it
 * (handle_state_change). Exported member by member.
 */

struct SMEventData;

// The state that stands for every state (handle_event's 'state').
const int SM_ANY_STATE = -1;

class StateMachine
{
public:
	COMMON_DEC virtual ~StateMachine();
	COMMON_DEC virtual void process(const SMEventData* event);

	// Whether 'state' handles the event.
	virtual bool handle_event(const SMEventData* event, const int& state) = 0;

protected:
	COMMON_DEC virtual void handle_state_change();

public:
	COMMON_DEC StateMachine();

	COMMON_DEC int get_state() const
	{
		return current_state;
	}

	// The state a pending change goes to (while the old state handles its
	// exit event).
	int get_next_state() const
	{
		return next_state;
	}

	COMMON_DEC void reset();
	COMMON_DEC void start();

protected:
	COMMON_DEC void set_state(int state);

	// For a derived handle_state_change: whether a change is pending, and the
	// change itself (the next state becomes the current one).
	bool is_state_change_pending() const
	{
		return state_change_pending;
	}

	void complete_state_change()
	{
		current_state = next_state;
		state_change_pending = false;
	}

private:
	int current_state;
	int next_state;
	bool state_change_pending;
	bool processing;			// process() runs
};

#endif // STATEMACHINE_H
