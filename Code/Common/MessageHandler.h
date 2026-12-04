#pragma once

#ifndef MESSAGEHANDLER_H
#define MESSAGEHANDLER_H

#include "Common.h"
#include "IMessageRouter.h"

/*
 * MessageHandler.h
 *
 * Sends and receives StateMachineMessages through an IMessageRouter, which
 * gives the handler its id when it is made. Exported member by member.
 */

class StateMachineMessage;

class MessageHandler
{
public:
	COMMON_DEC virtual ~MessageHandler();
	virtual void receive_message(StateMachineMessage* message) = 0;

protected:
	COMMON_DEC virtual void send_immediate_message(StateMachineMessage* message, unsigned int receiver);
	COMMON_DEC virtual void send_delayed_message(StateMachineMessage* message, float delay, unsigned int receiver);
	COMMON_DEC virtual void send_delayed_message_to_me(StateMachineMessage* message, float delay, int state);

public:
	COMMON_DEC MessageHandler(IMessageRouter* router);

	COMMON_DEC unsigned int get_id() const
	{
		return id;
	}

protected:
	IMessageRouter* router;
	unsigned int id;
};

#endif // MESSAGEHANDLER_H
