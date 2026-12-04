#pragma once

#ifndef FXFILEUTIL_H
#define FXFILEUTIL_H

#include <ReadFile/FileSys.h>

#include "AlchemyInternal.h"

/*
 * FxFileUtil.h
 *
 * One file of an IFileSystem, as the node library and the effect library
 * read and write their sections of an .ale file (a UTF archive: each library
 * is a directory holding one file of the same name). Every transfer returns
 * 0 when the file system moved all the bytes asked for and -1 otherwise.
 * (FxFileUtil.cpp)
 *
 * A string is stored as a 16-bit length that counts the terminator, the
 * bytes with the terminator, and a pad byte when the length is odd; a null
 * string has the length 0 and no bytes.
 */

class FxFileUtil
{
public:
	// Opens the file in the current directory of the file system, created
	// anew for writing.
	FxFileUtil(IFileSystem* fileSystem, const char* name, bool write);
	~FxFileUtil();

	FxFileUtil(const FxFileUtil&) = delete;
	FxFileUtil& operator=(const FxFileUtil&) = delete;

	int write(const void* data, U32 size);
	int read(void* data, U32 size);

	int write_string(const char* text);
	// -1 for a string longer than the capacity (with its terminator).
	int read_string(char* text, U32 capacity);

private:
	IFileSystem* fileSystem;
	HANDLE file;
};

#endif // FXFILEUTIL_H
