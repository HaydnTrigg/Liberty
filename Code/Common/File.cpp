#include <stdio.h>

#include "File.h"

/*
 * File.cpp
 *
 * A stdio file with its name, read position and length (the error logs and
 * the readers of Common.dll open their files with it).
 */

File::File()
{
	name[0] = '\0';
	fp = nullptr;
	length = 0;
	offset = 0;
}

File::~File()
{
	close();
}

// A name of 128 characters or more fails (as shipped, it overran 'name').
bool File::open(const char* file_name)
{
	if (file_name != nullptr && *file_name != '\0' && set_name(file_name))
	{
		fp = fopen(name, "rb");
		if (fp != nullptr)
		{
			get_info();
		}
	}
	return is_open();
}

void File::close()
{
	if (fp != nullptr)
	{
		fclose(fp);
		fp = nullptr;
	}
}

// The length; the position back at the start.
void File::get_info()
{
	fseek(fp, 0, SEEK_END);
	length = ftell(fp);
	offset = 0;
	fseek(fp, 0, SEEK_SET);
}

// -1 asks for the position; else moves there (when inside the file) and
// returns it, or 0 when the file cannot seek.
int File::seek(int position)
{
	if (position == -1)
	{
		return offset;
	}
	if (position != offset)
	{
		set_offset(position);
	}
	if (fp != nullptr && fseek(fp, offset, SEEK_SET) == 0)
	{
		return offset;
	}
	return 0;
}

int File::read(void* data, int data_size)
{
	if (fp == nullptr)
	{
		return 0;
	}
	return static_cast<int>(fread(data, 1, data_size, fp));
}

// Reads up to the end of the line (CR, LF or CR LF); returns the characters
// stored with the terminator, or 0 at the end of the file.
int File::read_line(char* line, int size)
{
	int count = 0;
	if (fp != nullptr && line != nullptr && size > 0)
	{
		// (Initialised in the port: with a size of 1 the shipped code tests
		// a character it never read.)
		int c = 0;
		const int max = size - 1;
		while (count < max)
		{
			c = fgetc(fp);
			if (c == EOF || c == '\r' || c == '\n')
			{
				break;
			}
			line[count++] = static_cast<char>(c);
		}
		if (c == EOF && count == 0)
		{
			return 0;
		}
		line[count++] = '\0';
		if (c == '\r' && fgetc(fp) != '\n')
		{
			fseek(fp, -1, SEEK_CUR);
		}
		offset = ftell(fp);
	}
	return count;
}
