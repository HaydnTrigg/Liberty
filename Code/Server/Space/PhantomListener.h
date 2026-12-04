#pragma once

#ifndef PHANTOMLISTENER_H
#define PHANTOMLISTENER_H

#include <list>

#include <Common/PhySys.h>

/*
 * PhantomListener.h
 *
 * The listener of a phantom pub::Phantom::Create makes (its handle): it
 * notes the objects of its types that enter and leave the phantom; the
 * controllers hear of them once a frame (UpdateSpace).
 */

namespace Phantom
{
	struct Listener final : public PhySys::CObjectCB
	{
		virtual void enter(const CObject* object);
		virtual void leave(const CObject* object);

		std::list<unsigned int> entered;	// since the last frame
		std::list<unsigned int> left;
		unsigned int types;					// the object types it reports
		void* phantom;						// PhySys::CreatePhantom's
		unsigned int system;
	};
}

// Every listener pub::Phantom made, and whether their messages are being
// sent (pub::Phantom refuses meanwhile, with -5).
extern std::list<Phantom::Listener*> phantoms;
extern bool phantomsUpdating;

#endif // PHANTOMLISTENER_H
