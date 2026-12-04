#include "Common.h"
#include "IMessageRouter.h"
#include "MessageHandler.h"
#include "SMControllerEvent.h"
#include "SMEventData.h"
#include "SMMChangeState.h"
#include "SMMessage.h"
#include "StateMachine.h"
#include "StateMachineGroup.h"
#include "StateMachineMessage.h"
#include "StateMachineMessageHandler.h"

/*
 * StateMachine.cpp
 *
 * The state machines of the game and their messages. A state machine hands
 * each event to its current state (handle_event) and, when that state does
 * not handle it, to "any state" (-1); a state change requested meanwhile
 * (set_state) happens after the event: the old state gets an exit event (2),
 * the new one an enter event (1). Messages travel through a message router,
 * which delivers them to the handler with the receiver's id.
 *
 * The event types: 1 enter, 2 exit, 3 a message, 4 and up the users' events.
 */

//-----------------------------------------------------------------------------
// StateMachineMessage
//-----------------------------------------------------------------------------

unsigned int StateMachineMessage::s_unique_message_type_generator;

// The message types every state machine knows, made at start-up.
const unsigned int SMM_CHANGE_STATE = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int SMM_TIMEOUT = StateMachineMessage::GenerateUniqueMessageType();

StateMachineMessage::StateMachineMessage() : message_type(0), sender(0), receiver(0), delivery_state(-1),
	delivery_time(0.0f), delivered(false)
{
}

StateMachineMessage::StateMachineMessage(unsigned int type) : message_type(type), sender(0), receiver(0),
	delivery_state(-1), delivery_time(0.0f), delivered(false)
{
}

StateMachineMessage::StateMachineMessage(float delivery_time, unsigned int type, unsigned int sender,
	unsigned int receiver, int delivery_state) : message_type(type), sender(sender), receiver(receiver),
	delivery_state(delivery_state), delivery_time(delivery_time), delivered(false)
{
}

StateMachineMessage::StateMachineMessage(const StateMachineMessage& other) : message_type(other.message_type),
	sender(other.sender), receiver(other.receiver), delivery_state(other.delivery_state),
	delivery_time(other.delivery_time), delivered(other.delivered)
{
}

StateMachineMessage::~StateMachineMessage()
{
}

StateMachineMessage* StateMachineMessage::clone() const
{
	return new StateMachineMessage(*this);
}

unsigned int StateMachineMessage::GenerateUniqueMessageType()
{
	return ++s_unique_message_type_generator;
}

float StateMachineMessage::get_delivery_time() const
{
	return delivery_time;
}

void StateMachineMessage::set_delivery_options(float delivery_time, unsigned int sender, unsigned int receiver,
	int delivery_state)
{
	this->delivery_time = delivery_time;
	this->sender = sender;
	this->receiver = receiver;
	this->delivery_state = delivery_state;
	delivered = false;
}

void StateMachineMessage::set_delivery_state(int state)
{
	delivery_state = state;
}

void StateMachineMessage::set_delivery_time(float time)
{
	delivery_time = time;
}

void StateMachineMessage::set_receiver(unsigned int id)
{
	receiver = id;
}

void StateMachineMessage::set_sender(unsigned int id)
{
	sender = id;
}

SMMChangeState::SMMChangeState(int state) : StateMachineMessage(SMM_CHANGE_STATE), new_state(state)
{
}

StateMachineMessage* SMMChangeState::clone() const
{
	return new SMMChangeState(*this);
}

//-----------------------------------------------------------------------------
// The events
//-----------------------------------------------------------------------------

SMEventData::SMEventData(STATE_MACHINE_EVENT_TYPE type) : event_type(type)
{
}

bool SMEventData::is_sm_event() const
{
	return get_event_type() < SM_EVENT_USER;
}

bool SMEventData::is_user_event() const
{
	return get_event_type() >= SM_EVENT_USER;
}

SMMessage::SMMessage(StateMachineMessage* message) : SMEventData(SM_EVENT_MESSAGE), message(message)
{
}

SMControllerEvent::SMControllerEvent(int event, const void* data) : SMEventData(SM_EVENT_USER), event(event), data(data)
{
}

//-----------------------------------------------------------------------------
// StateMachine
//-----------------------------------------------------------------------------

StateMachine::StateMachine() : current_state(0), next_state(0), state_change_pending(false), processing(false)
{
}

StateMachine::~StateMachine()
{
}

// The current state is entered.
void StateMachine::start()
{
	SMEventData event(SM_EVENT_ENTER);
	process(&event);
}

void StateMachine::reset()
{
	current_state = 0;
	next_state = 0;
}

void StateMachine::set_state(int state)
{
	if (state != current_state)
	{
		next_state = state;
		state_change_pending = true;
	}
}

void StateMachine::process(const SMEventData* event)
{
	processing = true;
	if (!handle_event(event, current_state))
	{
		handle_event(event, SM_ANY_STATE);
	}
	handle_state_change();
	processing = false;
}

void StateMachine::handle_state_change()
{
	while (state_change_pending)
	{
		const SMEventData exit_event(SM_EVENT_EXIT);
		handle_event(&exit_event, current_state);
		current_state = next_state;
		state_change_pending = false;
		const SMEventData enter_event(SM_EVENT_ENTER);
		handle_event(&enter_event, current_state);
	}
}

//-----------------------------------------------------------------------------
// MessageHandler, StateMachineMessageHandler
//-----------------------------------------------------------------------------

// The router knows the handler from here on.
MessageHandler::MessageHandler(IMessageRouter* router) : router(router), id(router->register_handler(this))
{
}

MessageHandler::~MessageHandler()
{
	router->unregister_handler(this);
}

void MessageHandler::send_immediate_message(StateMachineMessage* message, unsigned int receiver)
{
	router->send_message(message, 0.0f, receiver, get_id(), -1);
}

void MessageHandler::send_delayed_message(StateMachineMessage* message, float delay, unsigned int receiver)
{
	router->send_message(message, delay, receiver, get_id(), -1);
}

void MessageHandler::send_delayed_message_to_me(StateMachineMessage* message, float delay, int state)
{
	router->send_message(message, delay, get_id(), get_id(), state);
}

StateMachineMessageHandler::StateMachineMessageHandler(IMessageRouter* router) : MessageHandler(router)
{
}

// A message is an event of the state machine.
void StateMachineMessageHandler::receive_message(StateMachineMessage* message)
{
	SMMessage event(message);
	process(&event);
}

void StateMachineMessageHandler::send_delayed_message_to_me(StateMachineMessage* message, float delay,
	SM_MESSAGE_SCOPE scope, int state)
{
	if (scope == SM_SCOPE_CURRENT_STATE)
	{
		MessageHandler::send_delayed_message_to_me(message, delay, get_state());
	}
	else if (scope == SM_SCOPE_ANY_STATE)
	{
		MessageHandler::send_delayed_message_to_me(message, delay, SM_ANY_STATE);
	}
	else if (scope == SM_SCOPE_GIVEN_STATE)
	{
		MessageHandler::send_delayed_message_to_me(message, delay, state);
	}
}

//-----------------------------------------------------------------------------
// StateMachineGroup
//-----------------------------------------------------------------------------

// A state machine whose events go to the machines it owns as well (all but
// the messages, which are its own). Machines removed while an event is
// processed are deleted after it.
StateMachineGroup::StateMachineGroup(IMessageRouter* router) : StateMachineMessageHandler(router)
{
}

StateMachineGroup::~StateMachineGroup()
{
	std::list<StateMachineMessageHandler*>::iterator it = machines.begin();
	while (it != machines.end())
	{
		delete *it;
		it = machines.erase(it);
	}
}

// The machine is started.
void StateMachineGroup::add_state_machine(StateMachineMessageHandler* machine)
{
	machines.push_back(machine);
	machine->start();
}

void StateMachineGroup::remove_state_machine(const StateMachineMessageHandler* machine)
{
	for (std::list<StateMachineMessageHandler*>::iterator it = machines.begin(); it != machines.end(); ++it)
	{
		if (*it == machine)
		{
			dying.push_back(it);
			return;
		}
	}
}

void StateMachineGroup::remove_state_machine(unsigned int id)
{
	remove_state_machine(static_cast<StateMachineMessageHandler*>(router->find_handler(id)));
}

void StateMachineGroup::process(const SMEventData* event)
{
	StateMachine::process(event);
	remove_dying_machines();
	if (event->get_event_type() != SM_EVENT_MESSAGE)
	{
		for (StateMachineMessageHandler* machine : machines)
		{
			machine->process(event);
		}
		remove_dying_machines();
	}
}

void StateMachineGroup::remove_dying_machines()
{
	std::list<std::list<StateMachineMessageHandler*>::iterator>::iterator it = dying.begin();
	while (it != dying.end())
	{
		delete **it;
		machines.erase(*it);
		it = dying.erase(it);
	}
}
