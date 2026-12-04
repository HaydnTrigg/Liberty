#pragma once

#ifndef IMESSAGEROUTER_H
#define IMESSAGEROUTER_H

/*
 * IMessageRouter.h
 *
 * What a MessageHandler sends its messages through: it delivers a message
 * (now or after a delay), registers a handler and hands out its id,
 * unregisters it, and finds the handler of an id. Common.dll neither
 * exports nor implements it; the users of the state machines provide the
 * router.
 */

class MessageHandler;
class StateMachineMessage;

class IMessageRouter
{
public:
	virtual void send_message(StateMachineMessage* message, float delay, unsigned int receiver, unsigned int sender,
		int state) = 0;
	virtual unsigned int register_handler(MessageHandler* handler) = 0;
	virtual void unregister_handler(MessageHandler* handler) = 0;
	virtual MessageHandler* find_handler(unsigned int id) = 0;
};

#endif // IMESSAGEROUTER_H
