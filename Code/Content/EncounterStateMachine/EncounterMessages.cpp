#include "ContentInternal.h"
#include "EncounterStateMachine/EncounterStateMachine.h"

/*
 * EncounterMessages.cpp
 *
 * The messages of the encounters: between a DestroyMission and its
 * encounters (start, started, done, failed), from the machines to their
 * encounter and the encounter's own.
 */

const unsigned int MSG_ENCOUNTER_START = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_ENCOUNTER_STARTED = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_ENCOUNTER_DONE = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_ENCOUNTER_TIMER = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_UNKNOWN_1128 = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_SHIP_DESTROYED = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_SHIP_GROUP_DESTROYED = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_SHIP_LAST_DESTROYED = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_SOLAR_DESTROYED = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_LOOT_CREATED = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_LOOT_DESTROYED = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_LOOT_TRACTORED = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_LOOT_ALL_GONE = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_LOOT_DOCKED = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_LOOT_DROPPED = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_LOOT_VANISHED = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_RETURN_TIME = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_SPAWN_GROUP = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_ENCOUNTER_RULE = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_ENCOUNTER_EVENT = StateMachineMessage::GenerateUniqueMessageType();
const unsigned int MSG_DROP_LOOT = StateMachineMessage::GenerateUniqueMessageType();

float g_battle_return_time = 30.0f;

EncounterTimerMessage::EncounterTimerMessage(unsigned int value) : StateMachineMessage(MSG_ENCOUNTER_TIMER), value(value)
{
}

StateMachineMessage* EncounterTimerMessage::clone() const
{
	return new EncounterTimerMessage(*this);
}

EncounterEventMessage::EncounterEventMessage(unsigned int value) : StateMachineMessage(MSG_ENCOUNTER_EVENT), value(value)
{
}

StateMachineMessage* EncounterEventMessage::clone() const
{
	return new EncounterEventMessage(*this);
}

EncounterValueMessage::EncounterValueMessage(unsigned int value) : StateMachineMessage(MSG_SPAWN_GROUP), value(value)
{
}

StateMachineMessage* EncounterValueMessage::clone() const
{
	return new EncounterValueMessage(*this);
}

StateMachineMessage* SolarStateMessage::clone() const
{
	return new SolarStateMessage(*this);
}

StateMachineMessage* LootStateMessage::clone() const
{
	return new LootStateMessage(*this);
}

StateMachineMessage* LootPlayerMessage::clone() const
{
	return new LootPlayerMessage(*this);
}

StateMachineMessage* ShipStateMessage::clone() const
{
	return new ShipStateMessage(*this);
}

StateMachineMessage* EncounterRuleMessage::clone() const
{
	return new EncounterRuleMessage(*this);
}
