#pragma once

#ifndef STATEMACHINEMESSAGE_H
#define STATEMACHINEMESSAGE_H

#include <stddef.h>
#include <stdlib.h>

#include "Common.h"

/*
 * StateMachineMessage.h
 *
 * A message for the state machines: its type, sender, receiver, the state
 * it is to be delivered in (-1: any) and when. Exported member by member
 * (no assignment). The class's operator new / delete are malloc / free.
 *
 * SMM_CHANGE_STATE and SMM_TIMEOUT (Common.h) are the message types every
 * state machine knows; GenerateUniqueMessageType hands out new ones.
 */

class StateMachineMessage
{
public:
	COMMON_DEC virtual ~StateMachineMessage();

	// A copy (made with new).
	COMMON_DEC virtual StateMachineMessage* clone() const;

	COMMON_DEC StateMachineMessage(unsigned int type);
	COMMON_DEC StateMachineMessage(float delivery_time, unsigned int type, unsigned int sender, unsigned int receiver,
		int delivery_state);
	COMMON_DEC StateMachineMessage();
	COMMON_DEC StateMachineMessage(const StateMachineMessage& other);

	COMMON_DEC static unsigned int GenerateUniqueMessageType();

	COMMON_DEC static void* operator new(size_t size)
	{
		return malloc(size);
	}

	COMMON_DEC static void operator delete(void* ptr)
	{
		free(ptr);
	}

	COMMON_DEC int get_delivery_state() const
	{
		return delivery_state;
	}

	COMMON_DEC float get_delivery_time() const;

	COMMON_DEC unsigned int get_message_type() const
	{
		return message_type;
	}

	COMMON_DEC unsigned int get_receiver() const
	{
		return receiver;
	}

	COMMON_DEC unsigned int get_sender() const
	{
		return sender;
	}

	COMMON_DEC bool is_delivered() const
	{
		return delivered;
	}

	COMMON_DEC void set_delivered(bool value)
	{
		delivered = value;
	}

	COMMON_DEC void set_delivery_options(float delivery_time, unsigned int sender, unsigned int receiver,
		int delivery_state);
	COMMON_DEC void set_delivery_state(int state);
	COMMON_DEC void set_delivery_time(float time);

	COMMON_DEC void set_message_type(unsigned int type)
	{
		message_type = type;
	}

	COMMON_DEC void set_receiver(unsigned int id);
	COMMON_DEC void set_sender(unsigned int id);

protected:
	unsigned int message_type;
	unsigned int sender;
	unsigned int receiver;
	int delivery_state;				// -1 by default
	float delivery_time;
	bool delivered;

private:
	COMMON_DEC static unsigned int s_unique_message_type_generator;
};

#endif // STATEMACHINEMESSAGE_H
