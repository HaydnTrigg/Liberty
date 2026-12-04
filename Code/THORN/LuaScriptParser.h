#pragma once

#ifndef LUASCRIPTPARSER_H
#define LUASCRIPTPARSER_H

#include "ThornInterface.h"

/*
 * LuaScriptParser.h
 *
 * The script reader and the script writer of thorn.dll. Private to the
 * library: the script engine creates one of each for the duration of a read
 * or a write if the application has not given it others
 * (IScriptEngine::set_script_reader / set_script_writer).
 *
 * A script is Lua (source or a compiled Lua 3.2 chunk) that leaves three
 * globals behind:
 *
 *	duration = 12.5			-- seconds
 *	entities = { { entity_name = "...", type = CAMERA, ... }, ... }
 *	events   = { { time, type, { "entity" [, "second entity"] } [, { properties }] }, ... }
 *
 * thorn.dll keeps a Lua state of its own for that; whoever else uses Lua in
 * the process is not disturbed.
 */

struct lua_State;

// The Lua state of the DLL: made when the DLL is loaded.
void init_scripting(void);
void shutdown_scripting(void);

class LuaScriptParser : public ScriptFileReader
{
public:

	// The Lua state of the DLL is current for as long as the parser lives.
	LuaScriptParser(void);
	~LuaScriptParser(void) override;

	GENRESULT read(IFileSystem* file) override;
	GENRESULT parse(IFileSystem* file, IScriptEngine* engine, IUserEventStrings* strings) override;

protected:

	lua_State*	old_state;		// the Lua state of whoever created the parser
};

class LuaScriptWriter : public ScriptFileWriter
{
public:

	void set_entity_count(U32 count) override;
	void set_event_count(U32 count) override;
	void set_duration(U32 ms) override;
	GENRESULT write(IFileSystem* file, IScriptEngine* engine, IUserEventStrings* strings) override;
};

#endif // LUASCRIPTPARSER_H
