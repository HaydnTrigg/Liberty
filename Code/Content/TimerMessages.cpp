#include <Common/MessageHandler.h>
#include <Common/StateMachineMessage.h>

#include "ContentInternal.h"

/*
 * TimerMessages.cpp
 *
 * TimerMessageRouter, the router the state machines of the content objects
 * send their messages through. A message without a delay goes to its
 * receiver's handler at once; a delayed one is cloned and kept, sorted by its
 * delivery time, and goes out when SpaceSupport's timer for it expires.
 */

// The router while it lives (the state machines are created with it).
IMessageRouter* g_message_router = nullptr;

TimerMessageRouter::TimerMessageRouter() : timer_id(NextTimerId()), last_handler(0)
{
	g_message_router = this;
}

// The waiting copies are deleted.
TimerMessageRouter::~TimerMessageRouter()
{
	for (StateMachineMessage* message : messages)
	{
		delete message;
	}
	g_message_router = nullptr;
}

void TimerMessageRouter::send_message(StateMachineMessage* message, float delay, unsigned int receiver,
	unsigned int sender, int state)
{
	if (delay <= 0.0f)
	{
		message->set_delivery_options(0.0f, sender, receiver, state);

		MessageHandler* handler = find_handler(message->get_receiver());
		if (handler != nullptr)
		{
			message->set_delivered(true);
			handler->receive_message(message);
		}
		return;
	}

	// The copy goes in front of the first message that is due later.
	const float time = static_cast<float>(GetGameTime() + delay);
	std::list<StateMachineMessage*>::iterator where = messages.begin();
	while (where != messages.end() && (*where)->get_delivery_time() <= time)
	{
		++where;
	}

	StateMachineMessage* copy = message->clone();
	copy->set_delivery_options(time, sender, receiver, state);
	messages.insert(where, copy);

	pub::SetTimer(g_space_support_id, pub::Controller::TimerExpired(timer_id), delay);
}

// Every timer of the router delivers the message that is due first.
void TimerMessageRouter::timer_expired(const pub::Controller::TimerExpired& timer)
{
	if (timer.id != timer_id)
	{
		return;
	}

	// (The handler may queue new messages: the delivered one is erased by its
	// position, not as the front.)
	std::list<StateMachineMessage*>::iterator it = messages.begin();
	StateMachineMessage* message = *it;
	MessageHandler* handler = find_handler(message->get_receiver());
	if (handler != nullptr)
	{
		message->set_delivered(true);
		handler->receive_message(message);
	}

	delete message;
	messages.erase(it);
}

// The handler's id.
unsigned int TimerMessageRouter::register_handler(MessageHandler* handler)
{
	handlers.push_back(handler);
	return ++last_handler;
}

void TimerMessageRouter::unregister_handler(MessageHandler* handler)
{
	std::list<MessageHandler*>::iterator it = std::find(handlers.begin(), handlers.end(), handler);
	if (it != handlers.end())
	{
		handlers.erase(it);
	}
}

MessageHandler* TimerMessageRouter::find_handler(unsigned int id)
{
	for (MessageHandler* handler : handlers)
	{
		if (handler->get_id() == id)
		{
			return handler;
		}
	}
	return nullptr;
}
