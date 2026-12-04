#pragma once

#ifndef THORNEVENTS_H
#define THORNEVENTS_H

#include "ThornInterface.h"
#include "ThornEntity.h"

/*
 * ThornEvents.h
 *
 * The event classes of thorn.dll. Private to the library.
 *
 * The script engine keeps one object per event of a script
 * (IScriptEngine::add_event makes it from the data it is given); the script
 * reader makes one too, to have the data of the event type with its defaults
 * to fill in. An event object is the struct of ThornInterface.h for its event
 * type - what get_event_data returns - together with its own copies of the
 * strings that struct points to and what the event has to remember while it
 * runs (mostly the values an animation started from).
 *
 * The engine calls start when the time of an event has come, update for
 * every running event at every time step and stop when the event has ended
 * or the script is stopped. All three get the entities of the script.
 */

class ScriptEvent
{
public:

	ScriptEvent(void);
	virtual ~ScriptEvent(void) = default;

	// Copies the data of an event into the object. The argument is the
	// ThornEvent of any type; what the struct has behind ThornEvent is only
	// taken if the type is the own one, and is the default otherwise.
	virtual void		set_data(const ThornEvent& event) = 0;

	// The public data: the struct of ThornInterface.h for the type of the event.
	virtual ThornEvent*	get_data(void) = 0;

	// true = the event goes on the list of running events
	virtual bool		start(ScriptEntityMap& entities, U32 time) = 0;

	virtual bool		stop(ScriptEntityMap& entities) = 0;

	// false = the event has ended
	virtual bool		update(U32 time, ScriptEntityMap& entities) = 0;

	// the next three are set by the engine when it adds the event
	const Transform*	scene;			// where the scene is in the space of the application
	Axis*				scene_up;		// the "up" and
	Axis*				scene_front;	// the "front" of the scene

	U32					time;			// event_time of the data
	S32					id;				// a number of its own; event_id of the data
	ThornEventType		type;
	S32					entity1;		// entity_index1 of the data
	S32					entity2;		// entity_index2 of the data
	S32					end_time;		// event_time + duration (-1: runs as long as the script)

protected:

	// Called by start: works out when the event ends.
	void				set_end_time(void);

	// What update returns: whether the event goes on after 'now'.
	bool				is_running(U32 now) const;

	// How far the event has got at a time (0 ... 1), through the parameter
	// curve of the event if it has one. 1 for an event without duration.
	SINGLE				get_percent(U32 now, bool use_period = true);

	// Where a part of a compound is: if 'target_part' names one and the
	// entity is a bound compound, 'transform' becomes the transform of that
	// part in the space of the scene. Says whether it did.
	bool				get_part_transform(ScriptEntity* entity, U32 target_type, const char* target_part, Transform& transform) const;
};

// Makes the object for an event type from the data of an event (see
// ScriptEvent::set_data). NULL if there is no such type.
ScriptEvent* create_script_event(ThornEventType type, const ThornEvent& event);

#endif // THORNEVENTS_H
