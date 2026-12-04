#pragma once

#ifndef ISAVE_H
#define ISAVE_H

/*
 * ISave.h
 *
 * What Common.dll writes a save game through (Reputation::Save): sections
 * and "key = value" lines. The server implements it (its save game
 * writer); Common.dll has no implementation.
 */

struct ISave
{
	virtual void* get_handle() = 0;										// the file
	virtual void write_header(const char* name) = 0;					// "\n[name]\n"
	virtual void write_float(const char* key, float value) = 0;			// "key = %g"
	virtual void write_uint(const char* key, unsigned int value) = 0;	// "key = %u"
	virtual void write_int(const char* key, int value) = 0;				// "key = %d"
	virtual void write_string(const char* key, const char* value) = 0;	// "key = value"
	virtual void write_line(const char* text) = 0;						// the text (if any) and a line break
};

#endif // ISAVE_H
