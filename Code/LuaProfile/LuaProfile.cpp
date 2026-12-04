#include <DACOM.h>

#include "LuaProfile.h"

#include <stdio.h>
#include <stdlib.h>
#include <string.h>

extern "C"
{
#include <Lua/lua.h>
}

/*
 * LuaProfile.cpp
 *
 * luaprofile.dll - the DACOM "ILua" component.
 *
 * Ported from Conquest's LuaProfile.cpp (Libs/Src/LuaProfile) and reconciled
 * against the shipped Freelancer luaprofile.dll. What the shipped DLL does
 * differently from the Conquest source:
 *   - The Lua standard libraries (strings, math, io) are not opened, and not
 *     linked either: a script has the built-in functions only.
 *   - No DA heap: the objects come from calloc().
 *
 * And what this file does differently from the shipped DLL:
 *   - Every call into an interpreter is a Lua block (see LuaStateScope). The
 *     shipped code has none, so that every value it looks up stays on the
 *     Lua stack for good: some 3000 calls of ReadKeyValue on one profile
 *     fill the stack, and Lua exit()s the process ("Lua2C - C2Lua
 *     overflow"). What a call leaves behind there also gets into the next
 *     one: a CallFunction that fails returns the result of the call before
 *     it, and a ReadProfileLine on the global space makes the next call of a
 *     Lua function fail. Here the first returns the number 0, and the second
 *     has no effect on what follows.
 *   - The interpreter that was current is put back on every way out. The
 *     shipped EnumerateSections and CallFunction leave their own one current
 *     when they return early.
 */

//--------------------------------------------------------------------------//
// Local helpers
//--------------------------------------------------------------------------//

// The Lua 3.2 API takes its strings as char*, although it only reads them.
static char* LuaString(const C8* str)
{
	return const_cast<char*>(str);
}

/*
 * Makes an interpreter the current one for as long as the scope lasts, and
 * puts the one that was current back at its end: the Lua 3.2 API works on a
 * single current state, and every LuaProfile has its own.
 *
 * The scope is a Lua block as well, which releases the lua_Objects made in it
 * at its end. Without a block, every value the API hands out to a caller
 * that was not itself called from Lua takes a slot of the Lua stack that is
 * never given back.
 */
class LuaStateScope
{
public:

	explicit LuaStateScope(lua_State* state) : old(lua_setstate(state))
	{
		lua_beginblock();
	}

	~LuaStateScope()
	{
		lua_endblock();
		lua_setstate(old);
	}

	LuaStateScope(const LuaStateScope&) = delete;
	LuaStateScope& operator=(const LuaStateScope&) = delete;

private:

	lua_State* old;
};

// The error method of every interpreter: sends the message Lua reports an
// error with to FDUMP.
static void ErrorHandler(void)
{
	lua_Object err = lua_getparam(1);
	if (lua_isstring(err))
	{
		GENERAL_ERROR(lua_getstring(err));
	}
}

// The hardwired Lua functions every interpreter starts out with. Each
// returns the key and the value of line i: of the members of a table, or of
// the global variables, that are strings or numbers. Nil past the last line.
static const char get_table_line[] =
R"(function __get_table_line (table, i)
	local n, v = next(table, nil)
	while n do
		local t = type(v);
		if (t == "string" or t == "number") then
			if i == 0 then
				return n, v;
			else
				i = i - 1;
			end
		end
		n, v = next(table, n);
	end
	return nil;
end)";

// Not called by the shipped DLL (see LuaSection::get_line), but a script
// sees it among its globals.
static const char get_profile_line[] =
R"(function __get_profile_line (i)
	local n, v = nextvar(nil)
	while n do
		local t = type(v);
		if (t == "string" or t == "number") then
			if i == 0 then
				return n, v;
			else
				i = i - 1;
			end
		end
		n, v = nextvar(n);
	end
	return nil;
end)";

//--------------------------------------------------------------------------//
// LuaSection
//--------------------------------------------------------------------------//

LuaSection::LuaSection()
{
	next = NULL;
	ref = -1;
}

LuaSection::~LuaSection()
{
	set_ref(-1);
}

void LuaSection::set_ref(int _ref)
{
	if (ref != -1)
	{
		lua_unref(ref);
	}

	ref = _ref;
}

U32 LuaSection::get_key(const C8* keyName, C8* buffer, U32 bufferSize)
{
	lua_Object value;

	if (ref == -1)
	{
		// The named global variable.
		value = lua_getglobal(LuaString(keyName));
	}
	else
	{
		// The named member of the referenced table.
		lua_Object table = lua_getref(ref);
		if (table == LUA_NOOBJECT)
		{
			return 0;
		}

		lua_pushobject(table);
		lua_pushstring(LuaString(keyName));
		value = lua_gettable();
	}

	// NULL for everything but strings and numbers.
	const char* str = lua_getstring(value);
	if (str == NULL)
	{
		return 0;
	}

	if (buffer != NULL && bufferSize != 0)
	{
		strncpy(buffer, str, bufferSize);
		buffer[bufferSize - 1] = '\0';
		return (U32)strlen(buffer);
	}

	return (U32)strlen(str);
}

U32 LuaSection::get_line(U32 lineNumber, C8* buffer, U32 bufferSize)
{
	if (ref == -1)
	{
		// As shipped, the global space has no lines. The original looks up
		// __get_profile_line and pushes the line number, but then tests the
		// address of lua_callfunction instead of calling it, and gives up.
		return 0;
	}

	lua_Object table = lua_getref(ref);
	if (table == LUA_NOOBJECT)
	{
		return 0;
	}

	lua_Object func = lua_getglobal(LuaString("__get_table_line"));

	lua_pushobject(table);
	lua_pushnumber(lineNumber);
	if (lua_callfunction(func) != 0)
	{
		// The function failed for some reason.
		return 0;
	}

	lua_Object key = lua_getresult(1);
	lua_Object value = lua_getresult(2);
	if (key == LUA_NOOBJECT || value == LUA_NOOBJECT || lua_isnil(key))
	{
		return 0;
	}

	const char* key_str = lua_getstring(key);
	if (key_str == NULL)
	{
		return 0;
	}

	const char* value_str = lua_getstring(value);
	if (value_str == NULL)
	{
		value_str = "";
	}

	if (buffer == NULL || bufferSize == 0)
	{
		return (U32)(strlen(key_str) + 1 + strlen(value_str));		// 1 for the '='
	}

	// As much of the line as there is room for.
	snprintf(buffer, bufferSize, "%s=%s", key_str, value_str);
	return (U32)strlen(buffer);
}

//--------------------------------------------------------------------------//
// LuaProfile
//--------------------------------------------------------------------------//

LuaProfile::LuaProfile()
{
	// Create a new interpreter for this instance: lua_open makes one when
	// none is current.
	lua_State* old = lua_setstate(NULL);
	lua_open();

	// Register the hardwired functions.
	lua_dostring(LuaString(get_profile_line));
	lua_dostring(LuaString(get_table_line));

	// Send errors to FDUMP.
	lua_pushcfunction(ErrorHandler);
	lua_seterrormethod();

	// Restore the old interpreter and keep ours.
	myState = lua_setstate(old);
}

LuaProfile::~LuaProfile()
{
	lua_State* old = lua_setstate(myState);

	// Destroy the sections that were left open.
	LuaSection* here = root.next;
	while (here != NULL)
	{
		LuaSection* next = here->next;
		delete here;
		here = next;
	}

	// Clean up Lua. That leaves no interpreter current.
	lua_close();
	if (old != myState)
	{
		lua_setstate(old);
	}
}

GENRESULT LuaProfile::init(AGGDESC* desc)
{
	unused(desc);

	return GR_OK;
}

/*
 * A call that fails is not told apart from one that returns nothing, as
 * shipped: Lua has sent the error to the error method by then.
 */
GENRESULT LuaProfile::CallFunction(const C8* funcName, DACOM_VARIANT* result, int paramCount, DACOM_VARIANT* params[])
{
	LuaStateScope scope(myState);

	lua_Object func = lua_getglobal(LuaString(funcName));
	if (!lua_isfunction(func))
	{
		return GR_INVALID_PARMS;
	}

	// Push the parameters. Only strings and numbers are allowed.
	for (int i = 0; i < paramCount; ++i)
	{
		if (params[i]->variantType == DAVT_STRING)
		{
			lua_pushstring(LuaString(static_cast<const C8*>(*params[i])));
		}
		else
		{
			lua_pushnumber(static_cast<DOUBLE>(*params[i]));
		}
	}

	lua_callfunction(func);

	if (result != NULL)
	{
		lua_Object ret = lua_getresult(1);
		if (!lua_isnil(ret))
		{
			// Lua takes a number for a string too. What is left for the
			// number is everything that is neither, and that reads as 0.
			if (lua_isstring(ret))
			{
				*result = DACOM_VARIANT(_strdup(lua_getstring(ret)));
			}
			else
			{
				*result = DACOM_VARIANT(lua_getnumber(ret));
			}
		}
	}

	return GR_OK;
}

/*
 * "Does" the file, Lua style. As shipped the outcome is not looked at: a file
 * that is not there or has errors in it initializes the profile all the same,
 * with the globals it got to set.
 */
GENRESULT LuaProfile::Initialize(const C8* fileName, ACCESS access)
{
	if (access != READ_ACCESS)
	{
		return GR_GENERIC;
	}

	LuaStateScope scope(myState);

	lua_dofile(LuaString(fileName));

	return GR_OK;
}

/*
 * The sections are the global tables. Stops, and returns FALSE, when the proc
 * does.
 */
BOOL32 LuaProfile::EnumerateSections(ENUM_PROC proc, void* context)
{
	// We must have a valid proc to continue.
	if (proc == NULL)
	{
		return FALSE;
	}

	LuaStateScope scope(myState);

	for (char* name = lua_nextvar(NULL); name != NULL; name = lua_nextvar(name))
	{
		if (lua_istable(lua_getglobal(name)))
		{
			if (!(*proc)(this, name, context))
			{
				return FALSE;
			}
		}
	}

	return TRUE;
}

/*
 * Sections can only be opened: a script is not written to.
 */
HANDLE LuaProfile::CreateSection(const C8* sectionName, CREATE_MODE mode)
{
	if (mode != PP_OPENEXISTING)
	{
		return NULL;
	}

	LuaStateScope scope(myState);

	LuaSection* section = NULL;

	if (sectionName[0] == '$' && sectionName[1] == '\0')
	{
		// The special "$" section: the global space, which has no table.
		section = new LuaSection();
	}
	else
	{
		// The global table with the name of the section.
		lua_Object table = lua_getglobal(LuaString(sectionName));
		if (lua_istable(table))
		{
			// A locked reference: the section holds on to its table, also
			// when the script lets go of it. (The shipped code takes an
			// unlocked one, but never gives back the stack slot of the table
			// it looked up here, which comes to the same.)
			lua_pushobject(table);
			int ref = lua_ref(true);

			section = new LuaSection();
			section->set_ref(ref);
		}
	}

	if (section != NULL)
	{
		// Add the section to the list of open sections.
		section->next = root.next;
		root.next = section;
	}

	return (HANDLE)section;
}

BOOL32 LuaProfile::CloseSection(HANDLE hSection)
{
	// Make sure that this is one of our sections before deleting it.
	for (LuaSection* prev = &root; prev->next != NULL; prev = prev->next)
	{
		LuaSection* here = prev->next;

		if (here == (LuaSection*)hSection)
		{
			prev->next = here->next;

			// Deleting a section releases its table reference, which takes
			// the interpreter the reference is from.
			LuaStateScope scope(myState);
			delete here;

			return TRUE;
		}
	}

	return FALSE;
}

U32 LuaProfile::ReadProfileLine(HANDLE hSection, U32 lineNumber, C8* buffer, U32 bufferSize)
{
	if (hSection == NULL)
	{
		return 0;
	}

	LuaStateScope scope(myState);

	return ((LuaSection*)hSection)->get_line(lineNumber, buffer, bufferSize);
}

U32 LuaProfile::ReadKeyValue(HANDLE hSection, const C8* keyName, C8* buffer, U32 bufferSize)
{
	if (hSection == NULL)
	{
		return 0;
	}

	LuaStateScope scope(myState);

	return ((LuaSection*)hSection)->get_key(keyName, buffer, bufferSize);
}

GENRESULT LuaProfile::Initialize(void)
{
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (LuaProfile/DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_luaProfileFactory = nullptr;

extern "C"
{
	/*
	 * Registers the LuaProfile component factory with the component manager.
	 */
	void Register_LuaProfile()
	{
		g_luaProfileFactory = RegisterComponentFactory<DAComponentAggregate<LuaProfile>>(DACOM_LIBRARY_NAME, CLSID_LuaProfile, DACOM_LOW_PRIORITY);
	}

	/*
	 * Unregisters the LuaProfile component factory.
	 */
	void Shutdown_LuaProfile()
	{
		if (g_luaProfileFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_luaProfileFactory, CLSID_LuaProfile);
			g_luaProfileFactory = nullptr;
		}
	}
}
