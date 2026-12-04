#include <string.h>

#include "BaseClasses.h"
#include "ContentClasses.h"

/*
 * CreateInstance.cpp
 *
 * The two exports Server.dll's controller loader calls: CreateInstance
 * makes the content object a name asks for, DestroyInstance deletes it
 * (IDLL's virtual destructor). The names are compared without case; the
 * support and population objects by their literal names, the others by
 * their classes' NAME.
 */

extern "C" IDLL* __cdecl CreateInstance(unsigned int id, const char* name, const pub::Controller::CreateParms* parms)
{
	if (_stricmp(name, "GameSupport") == 0)
	{
		return new GameSupport(id);
	}
	if (_stricmp(name, "SpaceSupport") == 0)
	{
		return new SpaceSupport(id);
	}
	if (_stricmp(name, BaseSupport::NAME) == 0)
	{
		return new BaseSupport(id);
	}
	if (_stricmp(name, "DestroyMission") == 0)
	{
		return new DestroyMission(id, parms);
	}
	if (_stricmp(name, "SpacePop") == 0)
	{
		return new SpacePop(id);
	}
	if (_stricmp(name, BasePop::NAME) == 0)
	{
		return new BasePop(id);
	}
	if (_stricmp(name, StoryLauncher::NAME) == 0)
	{
		return new StoryLauncher(id, parms);
	}
	if (_stricmp(name, Story::NAME) == 0)
	{
		return new Story(id, parms);
	}
	if (_stricmp(name, Mission01a::NAME) == 0)
	{
		return new Mission01a(id, parms);
	}
	if (_stricmp(name, Mission01b::NAME) == 0)
	{
		return new Mission01b(id, parms);
	}
	if (_stricmp(name, Mission02::NAME) == 0)
	{
		return new Mission02(id, parms);
	}
	if (_stricmp(name, Mission03::NAME) == 0)
	{
		return new Mission03(id, parms);
	}
	if (_stricmp(name, Mission04::NAME) == 0)
	{
		return new Mission04(id, parms);
	}
	if (_stricmp(name, Mission05::NAME) == 0)
	{
		return new Mission05(id, parms);
	}
	if (_stricmp(name, Mission06::NAME) == 0)
	{
		return new Mission06(id, parms);
	}
	if (_stricmp(name, Mission07::NAME) == 0)
	{
		return new Mission07(id, parms);
	}
	if (_stricmp(name, Mission08::NAME) == 0)
	{
		return new Mission08(id, parms);
	}
	if (_stricmp(name, Mission09::NAME) == 0)
	{
		return new Mission09(id, parms);
	}
	if (_stricmp(name, Mission10::NAME) == 0)
	{
		return new Mission10(id, parms);
	}
	if (_stricmp(name, Mission11::NAME) == 0)
	{
		return new Mission11(id, parms);
	}
	if (_stricmp(name, Mission12::NAME) == 0)
	{
		return new Mission12(id, parms);
	}
	if (_stricmp(name, Mission13::NAME) == 0)
	{
		return new Mission13(id, parms);
	}
	if (_stricmp(name, GenericMission::NAME) == 0)
	{
		return new GenericMission(id, parms);
	}
	return nullptr;
}

extern "C" void __cdecl DestroyInstance(IDLL* instance)
{
	delete instance;
}
