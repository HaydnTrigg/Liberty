#pragma once

#ifndef IDLL_H
#define IDLL_H

#ifndef CONTENT_DEC
#define CONTENT_DEC __declspec(dllimport)
#endif

namespace pub
{
	namespace Controller
	{
		struct CreateParms;
	}
}

/*
 * IDLL.h
 *
 * The interface of Content.dll's content objects. Server.dll loads the DLL as
 * a controller (pub::Controller::Create), asks CreateInstance for the object
 * of a name (GameSupport, SpaceSupport, BaseSupport, SpacePop, BasePop,
 * StoryLauncher, Story, DestroyMission, GenericMission, Mission_01a ..
 * Mission_13) and hands it the controller messages until DestroyInstance
 * deletes it. Server.dll declares the same one-slot interface for itself and
 * reaches the DLL through the two exports only; the class is exported (its
 * implicit members and its vtable) as the shipped DLL did.
 */

struct CONTENT_DEC IDLL
{
	// A controller message: its number and data (Server's dlls.cpp passes
	// them on unchanged; the content messages 0x1000 - 0x1011 come from the
	// content objects themselves, SendContentMessage).
	virtual void handle_message(int message, const void* data) = 0;

	virtual ~IDLL()
	{
	}
};

// The two exports (undecorated C names, cdecl: Server's dlls.cpp finds them
// with GetProcAddress).
//
// The content object of a name (0 for an unknown one). 'id' is its controller
// id, 'parms' what pub::Controller::Create was given (the story missions'
// MissionCreateParms, a mission board's RandomMissionInfo, or nothing).
extern "C" CONTENT_DEC IDLL* __cdecl CreateInstance(unsigned int id, const char* name,
	const pub::Controller::CreateParms* parms);

// Deletes an object CreateInstance made.
extern "C" CONTENT_DEC void __cdecl DestroyInstance(IDLL* instance);

#endif // IDLL_H
