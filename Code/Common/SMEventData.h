#pragma once

#ifndef SMEVENTDATA_H
#define SMEVENTDATA_H

#include "Common.h"

/*
 * SMEventData.h
 *
 * An event for the state machines. The types below 4 are the state
 * machine's own - 1 is sent by StateMachine::start and on entering a state,
 * 2 on leaving one, 3 carries a message (SMMessage) - and 4 and up are user
 * events (SMControllerEvent is 4). Exported member by member.
 */

enum STATE_MACHINE_EVENT_TYPE : int
{
	SM_EVENT_ENTER = 1,
	SM_EVENT_EXIT = 2,
	SM_EVENT_MESSAGE = 3,
	SM_EVENT_USER = 4,						// the first user event (SMControllerEvent)
};

struct SMEventData
{
	COMMON_DEC virtual STATE_MACHINE_EVENT_TYPE get_event_type() const
	{
		return event_type;
	}

	COMMON_DEC SMEventData(STATE_MACHINE_EVENT_TYPE type);

	// Below 4 / 4 and up.
	COMMON_DEC bool is_sm_event() const;
	COMMON_DEC bool is_user_event() const;

	STATE_MACHINE_EVENT_TYPE event_type;
};

#endif // SMEVENTDATA_H
