#pragma once

#ifndef DEBUGLIB_H
#define DEBUGLIB_H

#include <DACOM.h>

#include <winsock.h>

/*
 * DebugLib.h
 *
 * What the components of debuglib.dll share among themselves; nothing in
 * here is seen from outside the library.
 *
 * The library talks to Winsock 1.1 (wsock32.dll), as shipped. DllMain starts
 * Winsock up before it registers the components and cleans it up when the
 * library goes.
 */

// Sends a Winsock error to the trace output: the given one, or the last
// error of the calling thread.
//
// The shipped DLL is a release build that puts these messages together and
// then drops them, as it does with its other debug output (the Winsock
// description at startup, the address of an accepted connection). Here they
// are traces.
void ReportSocketError(int error);
void ReportSocketError(void);

// Creates the factory of a component class and registers it with DACOM under
// the given name. The classes of this library take no descriptor of their
// own and are no aggregates: a plain DACOMDESC creates them.
//
// Returns the factory to hand to UnregisterComponentFactory(), or NULL on
// failure.
template <class Class>
IComponentFactory* RegisterDebugLibComponent(const C8* name)
{
	ICOManager* DACOM = DACOM_Acquire();
	if (DACOM == nullptr)
	{
		GENERAL_WARNING(TEMPSTR("%s: unable to acquire DACOM to register component '%s'!\n", DACOM_LIBRARY_NAME, name));
		return nullptr;
	}

	IComponentFactory* factory = new DAComponentFactory<DAComponent<Class>, DACOMDESC>(name);
	IComponentFactory* registered = nullptr;

	if (DACOM->RegisterComponent(factory, name, DACOM_LOW_PRIORITY) == GR_OK)
	{
		registered = factory;
	}
	else
	{
		GENERAL_WARNING(TEMPSTR("%s: unable to register component '%s'!\n", DACOM_LIBRARY_NAME, name));
	}

	// The manager keeps its own reference.
	factory->Release();

	return registered;
}

#endif // DEBUGLIB_H
