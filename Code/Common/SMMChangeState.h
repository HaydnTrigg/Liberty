#pragma once

#ifndef SMMCHANGESTATE_H
#define SMMCHANGESTATE_H

#include "Common.h"
#include "StateMachineMessage.h"

/*
 * SMMChangeState.h
 *
 * A message (type SMM_CHANGE_STATE) asking a state machine to change to a
 * state.
 */

struct SMMChangeState : public StateMachineMessage
{
	COMMON_DEC SMMChangeState(int state);
	COMMON_DEC virtual StateMachineMessage* clone() const;

	int new_state;
};

#endif // SMMCHANGESTATE_H
