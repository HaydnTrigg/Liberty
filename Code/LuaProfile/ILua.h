#pragma once

#ifndef ILUA_H
#define ILUA_H

#include <DACOM.h>
#include <DACOM/DAVariant.h>	// DACOM_VARIANT

/*
 * ILua.h
 *
 * Public DACOM interface of luaprofile.dll's LuaProfile component (dalibs
 * include/ILua.h): access to the Lua interpreter behind a profile.
 *
 * The component is an IProfileParser whose files are Lua scripts; see
 * LuaProfile.h for how a script maps to sections and keys. ILua is there for
 * what is specific to Lua. For now that is very basic: calling a function of
 * the script.
 *
 * As shipped, the component goes by the bare interface names, not by the
 * versioned ones DACOM_MAKE_IID gives the interfaces of the other libraries.
 * It is created with an AGGDESC naming "ILua", and its interfaces are
 * queried as "ILua", "IProfileParser" and "IAggregateComponent";
 * IID_IProfileParser and IID_IAggregateComponent do not find them.
 */

#define CLSID_LuaProfile "ILua"

#define IID_ILua "ILua"
DACOM_INTERFACE(ILua, IID_ILua);

struct DACOM_NO_VTABLE ILua : public IDAComponent
{
	// Calls the global Lua function funcName with the given parameters and
	// stores its first result in result (which may be NULL).
	//
	// A parameter of type DAVT_STRING is passed as a string, any other as a
	// number.
	//
	// A result that is a string or a number comes back as a string, a number
	// in the form Lua prints it. The string is a copy made with strdup(),
	// which the caller has to free(). A nil result leaves result as it is.
	// Anything else comes back as the number 0: a table, a function, no
	// result at all, and a call that failed.
	//
	// Returns GR_INVALID_PARMS when there is no such function, GR_OK
	// otherwise, also when the call fails. The error goes to FDUMP then.
	DEFMETHOD(CallFunction)(const C8* funcName, DACOM_VARIANT* result, int paramCount, DACOM_VARIANT* params[]) = 0;
};

#endif // ILUA_H
