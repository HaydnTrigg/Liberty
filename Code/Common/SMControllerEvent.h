#pragma once

#ifndef SMCONTROLLEREVENT_H
#define SMCONTROLLEREVENT_H

#include "Common.h"
#include "SMEventData.h"

/*
 * SMControllerEvent.h
 *
 * A user event for the state machines (type 4): an event number and its
 * data.
 */

struct SMControllerEvent : public SMEventData
{
	COMMON_DEC SMControllerEvent(int event, const void* data);

	int event;
	const void* data;
};

#endif // SMCONTROLLEREVENT_H
