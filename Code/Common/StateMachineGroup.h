#pragma once

#ifndef STATEMACHINEGROUP_H
#define STATEMACHINEGROUP_H

#include <list>

#include "Common.h"
#include "StateMachineMessageHandler.h"

/*
 * StateMachineGroup.h
 *
 * A state machine that owns other state machines. process() runs the
 * group's own machine, removes the machines that are dying, passes every
 * event but messages (SMMessage) on to each machine and removes the dying
 * ones again. remove_state_machine only marks a machine as dying; the
 * destructor deletes the machines. Exported member by member.
 */

class StateMachineGroup : public StateMachineMessageHandler
{
public:
	COMMON_DEC virtual void add_state_machine(StateMachineMessageHandler* machine);
	COMMON_DEC virtual void remove_state_machine(const StateMachineMessageHandler* machine);
	COMMON_DEC virtual void remove_state_machine(unsigned int id);

	COMMON_DEC StateMachineGroup(IMessageRouter* router);
	COMMON_DEC virtual ~StateMachineGroup();

protected:
	COMMON_DEC virtual void process(const SMEventData* event);
	COMMON_DEC void remove_dying_machines();

private:
	std::list<StateMachineMessageHandler*> machines;
	std::list<std::list<StateMachineMessageHandler*>::iterator> dying;		// into machines
};

#endif // STATEMACHINEGROUP_H
