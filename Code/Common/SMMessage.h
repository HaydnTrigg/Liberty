#pragma once

#ifndef SMMESSAGE_H
#define SMMESSAGE_H

#include "Common.h"
#include "SMEventData.h"

/*
 * SMMessage.h
 *
 * The event (type 3) that carries a StateMachineMessage to a state machine
 * (StateMachineMessageHandler::receive_message makes one).
 */

class StateMachineMessage;

struct SMMessage : public SMEventData
{
	COMMON_DEC SMMessage(StateMachineMessage* message);

	StateMachineMessage* message;
};

#endif // SMMESSAGE_H
