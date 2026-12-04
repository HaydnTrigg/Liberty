#pragma once

#ifndef LANCER_INTERFACE_EVENT_H
#define LANCER_INTERFACE_EVENT_H

/*
 * Interface/Event.h
 *
 * Event::Handler (Interface/KeyMap.cpp): an object that is called for the
 * events of the ids it is registered for (the UserEvent ids of
 * Interface/KeyMap.h). The registrations are a multimap of the id to the
 * handler; the destructor removes the handler from it, from the key map's
 * handler stack and from the cancel stack.
 *
 * The cancel stack: when USER_CANCEL is left unhandled, the handler on top of
 * it is taken off and gets USER_STACKABLE_CANCEL.
 *
 * The destructor is not virtual, as shipped (nothing deletes a handler
 * through this base).
 */

namespace Event
{
	struct Handler
	{
		// An event of an id the handler is registered for; true: handled.
		virtual bool handle(int event) = 0;

		~Handler();

		void add(int event);			// registered for the id
		void remove(int event);
		void remove_all();				// every id's registration removed

		// Taken off the cancel stack, but for its first `keep` entries.
		void remove_cancel(int keep);

		// remove_cancel(keep), then on top of the cancel stack.
		void add_cancel(int keep);
	};
}

#endif // LANCER_INTERFACE_EVENT_H
