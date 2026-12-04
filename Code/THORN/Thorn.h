#pragma once

#ifndef THORN_H
#define THORN_H

#include <string>

/*
 * Thorn.h
 *
 * What the source files of thorn.dll share and nobody else needs: the
 * registration hooks of its components and a helper or two. The interfaces
 * of the library are in ThornInterface.h, ParamCurve.h and SplinePath.h.
 *
 * thorn.dll is the cut-scene scripting system of the DA libraries as
 * Freelancer shipped them: the script engine ("IScriptEngine") that reads
 * ".thn" scripts through an embedded Lua 3.2, the entities and events of a
 * script, and the helper components the events are driven by - parameter
 * curves (IParamCurve) and Catmull-Rom motion paths (IMotionPath /
 * ICRSpline / IPersistString).
 */

/*
 * Registration hooks called by the DLL entry point (THORN/DllMain.cpp), in
 * this order on attach and in the opposite order on detach. Each is
 * implemented at the end of the source file of its components. THORN_DEC is
 * the host module's export/import decoration.
 */
extern "C"
{
	THORN_DEC void Register_ScriptEngine();
	THORN_DEC void Shutdown_ScriptEngine();

	THORN_DEC void Register_ParamCurve();
	THORN_DEC void Shutdown_ParamCurve();

	THORN_DEC void Register_SplinePath();
	THORN_DEC void Shutdown_SplinePath();
}

// Gives a string a new value and returns where it is kept. The value may
// point into the string itself - the names in the public data of an entity
// or an event do. Without a value the string stays as it is and the result
// is NULL.
inline const char* assign_string(std::string& string, const char* value)
{
	if (value == NULL)
	{
		return NULL;
	}

	string = std::string(value);

	return string.c_str();
}

#endif // THORN_H
