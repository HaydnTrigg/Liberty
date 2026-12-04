#pragma once

#ifndef STATEMACHINEMESSAGEHANDLER_H
#define STATEMACHINEMESSAGEHANDLER_H

#include "Common.h"
#include "MessageHandler.h"
#include "StateMachine.h"

/*
 * StateMachineMessageHandler.h
 *
 * A state machine that receives messages: each one is processed as an
 * SMMessage event. Exported member by member.
 */

// Which state a message to oneself is delivered in: 0 any state, 1 the
// current one, 2 the state given.
enum SM_MESSAGE_SCOPE : int
{
	SM_SCOPE_ANY_STATE = 0,
	SM_SCOPE_CURRENT_STATE = 1,
	SM_SCOPE_GIVEN_STATE = 2,
};

class StateMachineMessageHandler : public StateMachine, public MessageHandler
{
public:
	COMMON_DEC StateMachineMessageHandler(IMessageRouter* router);
	COMMON_DEC virtual void receive_message(StateMachineMessage* message);

protected:
	COMMON_DEC void send_delayed_message_to_me(StateMachineMessage* message, float delay, SM_MESSAGE_SCOPE scope,
		int state);
};

#endif // STATEMACHINEMESSAGEHANDLER_H
