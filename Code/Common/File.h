#pragma once

#ifndef FILE_H
#define FILE_H

#include <stdio.h>
#include <string.h>

#include "Common.h"

/*
 * File.h
 *
 * A stdio file with its name, read position and length. The members are
 * public: the error logs open their file for writing themselves (fopen into
 * fp).
 *
 * The FILE belongs to the C runtime that opened it: Common.dll's own
 * functions open, read and close it; code built against another runtime
 * must not hand its FILE pointers in.
 */

class COMMON_DEC File
{
public:
	File();
	~File();

	bool open(const char* file_name);
	void close();

	// Fills in the length.
	void get_info();

	int seek(int position);
	int read(void* data, int data_size);

	// Reads 'data_size' bytes at 'position'.
	int read(void* data, int position, int data_size)
	{
		seek(position);
		return read(data, data_size);
	}

	int read_line(char* line, int size);

	int eof()
	{
		return offset >= length;
	}

	int get_length()
	{
		return length;
	}

	const char* get_name() const
	{
		return name;
	}

	bool is_open()
	{
		return fp != nullptr;
	}

	// False, the name left as it was, when it does not fit. (The shipped code
	// strcpy'd it, overrunning 'name'.)
	bool set_name(const char* file_name)
	{
		if (strlen(file_name) >= sizeof(name))
		{
			return false;
		}
		strcpy(name, file_name);
		return true;
	}

	// Moves the position, if it is inside the file; returns the position.
	int set_offset(int position)
	{
		if (position >= 0 && position <= length)
		{
			offset = position;
		}
		return offset;
	}

	int tell() const
	{
		return offset;
	}

	char name[128];
	FILE* fp;
	int offset;
	int length;
};

#endif // FILE_H
