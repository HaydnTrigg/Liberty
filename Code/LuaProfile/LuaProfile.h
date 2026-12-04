#pragma once

#ifndef LUAPROFILE_H
#define LUAPROFILE_H

#include "ILua.h"

/*
 * LuaProfile.h
 *
 * The DACOM "ILua" component: an IProfileParser that uses Lua as the file
 * parser, so that complex configurations can be coded and used wherever
 * IProfileParser objects are. An aggregatable DACOM component (the
 * IDAComponent plumbing is supplied by the DAComponentAggregate<> wrapper);
 * the registration hooks are Register_/Shutdown_LuaProfile in LuaProfile.cpp.
 *
 * Every instance has an interpreter of its own, so that different input files
 * do not pollute each other.
 *
 * Sections map to the global tables: the name of a table is the section name
 * and its members are the keys. The special section "$" stands for the
 * global variable space, so that global variables can be read with
 * ReadKeyValue.
 *
 * IProfileParser only returns strings, so numbers come back in their string
 * form and members that are tables or functions are left out: ReadKeyValue
 * does not find them, and ReadProfileLine returns the Nth member that is a
 * string or a number, as "key=value". The lines of a section come in the
 * order of the Lua table, which is not that of the script and not the same
 * from one run to the next: Lua 3.2 hashes string keys by their address.
 */

struct lua_State;

/*
 * One open section; its address is the section handle. The methods work on
 * the current interpreter, which has to be the one of the profile the section
 * belongs to.
 */
struct LuaSection
{
	LuaSection*	next;	// the next section in the list of open sections
	int			ref;	// Lua reference to the table of the section; -1 stands for the global space

	LuaSection();
	~LuaSection();

	DA_HEAP_DEFINE_NEW_OPERATOR(LuaSection)

	// Takes over a table reference and releases the one held so far.
	void set_ref(int _ref);

	// Both return the length of what was copied to the buffer or, without a
	// buffer, of what there is to copy. Zero when there is no such key / line.
	U32 get_key(const C8* keyName, C8* buffer, U32 bufferSize);
	U32 get_line(U32 lineNumber, C8* buffer, U32 bufferSize);
};

struct LuaProfile : public ILua, public IProfileParser, public IAggregateComponent
{
	// IProfileParser and IAggregateComponent are keyed on their bare names
	// here, as shipped (see ILua.h).
	BEGIN_DACOM_MAP_INBOUND(LuaProfile)
	DACOM_INTERFACE_ENTRY2(IID_ILua, ILua)
	DACOM_INTERFACE_ENTRY(IProfileParser)
	DACOM_INTERFACE_ENTRY(IAggregateComponent)
	END_DACOM_MAP()

	LuaProfile();
	~LuaProfile();

	DA_HEAP_DEFINE_NEW_OPERATOR(LuaProfile)

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(AGGDESC* desc);

	// *** ILua methods ***

	DEFMETHOD(CallFunction)(const C8* funcName, DACOM_VARIANT* result, int paramCount, DACOM_VARIANT* params[]) override;

	// *** IProfileParser methods ***

	DEFMETHOD(Initialize)(const C8* fileName, ACCESS access = READ_ACCESS) override;
	DEFMETHOD_(BOOL32, EnumerateSections)(ENUM_PROC proc = 0, void* context = 0) override;
	DEFMETHOD_(HANDLE, CreateSection)(const C8* sectionName, CREATE_MODE mode = PP_OPENEXISTING) override;
	DEFMETHOD_(BOOL32, CloseSection)(HANDLE hSection) override;
	DEFMETHOD_(U32, ReadProfileLine)(HANDLE hSection, U32 lineNumber, C8* buffer, U32 bufferSize) override;
	DEFMETHOD_(U32, ReadKeyValue)(HANDLE hSection, const C8* keyName, C8* buffer, U32 bufferSize) override;

	// *** IAggregateComponent methods ***

	DEFMETHOD(Initialize)(void) override;

protected:

	lua_State*	myState;	// the interpreter of this instance
	LuaSection	root;		// dummy first section of the list of open sections
};

/*
 * Component registration hooks, invoked from luaprofile.dll's entry point
 * (DllMain.cpp). LUAPROFILE_DEC is the host module's export/import decoration.
 */
extern "C"
{
	LUAPROFILE_DEC void Register_LuaProfile();
	LUAPROFILE_DEC void Shutdown_LuaProfile();
}

#endif // LUAPROFILE_H
