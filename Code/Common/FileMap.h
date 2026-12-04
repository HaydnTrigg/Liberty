#pragma once

#ifndef FILEMAP_H
#define FILEMAP_H

#include <stdlib.h>
#include <string.h>
#include <windows.h>

#include <string>

#include "BINI.h"
#include "Common.h"

/*
 * FileMap.h
 *
 * A file mapped into memory, or a copy of a memory block (open_memory), read
 * front to back. Everything is inline; Common.dll exports the members all
 * the same. The copy of a memory block is on the C heap.
 */

struct COMMON_DEC FileMap
{
	FileMap()
	{
		file = INVALID_HANDLE_VALUE;
		mapping = nullptr;
		data = nullptr;
		size = 0;
		pos = 0;
	}

	~FileMap()
	{
		close();
	}

	// Gives the open file to 'other' (its own is overwritten, not closed);
	// this map keeps its name but nothing to close.
	void handoff_to(FileMap& other)
	{
		other = *this;
		data = nullptr;
		mapping = nullptr;
		file = INVALID_HANDLE_VALUE;
	}

	void close()
	{
		name.clear();
		if (file != INVALID_HANDLE_VALUE)
		{
			if (mapping != nullptr)
			{
				if (data != nullptr)
				{
					UnmapViewOfFile(data);
					data = nullptr;
					size = 0;
				}
				CloseHandle(mapping);
				mapping = nullptr;
			}
			CloseHandle(file);
			file = INVALID_HANDLE_VALUE;
		}
		if (data != nullptr)
		{
			free(data);
			data = nullptr;
			size = 0;
		}
		pos = 0;
	}

	bool open(const char* file_name)
	{
		close();
		name = file_name;
		file = CreateFileA(file_name, GENERIC_READ, FILE_SHARE_READ, nullptr, OPEN_EXISTING, 0, nullptr);
		if (file != INVALID_HANDLE_VALUE)
		{
			mapping = CreateFileMappingA(file, nullptr, PAGE_READONLY, 0, 0, nullptr);
			if (mapping != nullptr)
			{
				size = GetFileSize(file, nullptr);
				data = MapViewOfFile(mapping, FILE_MAP_READ, 0, 0, size);
				if (data != nullptr)
				{
					pos = 0;
					return true;
				}
			}
		}
		close();
		return false;
	}

	bool open_memory(const void* memory, unsigned int length)
	{
		if (memory != nullptr && length != 0)
		{
			data = malloc(length);
			memcpy(data, memory, length);
			size = length;
			pos = 0;
			return true;
		}
		return false;
	}

	const char* get_file_name() const
	{
		return name.c_str();
	}

	unsigned int get_file_length() const
	{
		return size;
	}

	bool eof() const
	{
		return pos >= size;
	}

	unsigned int tell() const
	{
		if (data != nullptr)
		{
			return pos;
		}
		return 0;
	}

	void seek(unsigned int offset)
	{
		if (data != nullptr)
		{
			pos = offset > size ? size : offset;
		}
	}

	// Up to 'length' bytes at the read position, which moves past them;
	// 'length' becomes the count available.
	void* request_pointer(unsigned int& length)
	{
		if (data != nullptr && pos < size)
		{
			const unsigned int left = size - pos;
			if (length > left)
			{
				length = left;
			}
			void* const p = static_cast<char*>(data) + pos;
			pos += length;
			return p;
		}
		length = 0;
		return nullptr;
	}

	unsigned int read(void* buffer, unsigned int length)
	{
		unsigned int count = length;
		const void* const p = request_pointer(count);
		if (p != nullptr)
		{
			memcpy(buffer, p, count);
		}
		return count;
	}

	// The next record of a binary ini file, in place (null when the file
	// ends first).
	bool read_ptr(BINI_Header*& header)
	{
		unsigned int length = sizeof(BINI_Header);
		header = static_cast<BINI_Header*>(request_pointer(length));
		if (length != sizeof(BINI_Header))
		{
			header = nullptr;
			return false;
		}
		return true;
	}

	bool read_ptr(BINI_Block*& block)
	{
		unsigned int length = sizeof(BINI_Block);
		block = static_cast<BINI_Block*>(request_pointer(length));
		if (length != sizeof(BINI_Block))
		{
			block = nullptr;
			return false;
		}
		return true;
	}

	bool read_ptr(BINI_Value*& value)
	{
		unsigned int length = sizeof(BINI_Value);
		value = static_cast<BINI_Value*>(request_pointer(length));
		if (length != sizeof(BINI_Value))
		{
			value = nullptr;
			return false;
		}
		return true;
	}

	std::string name;
	HANDLE file;				// INVALID_HANDLE_VALUE when closed
	HANDLE mapping;
	void* data;					// the mapped view, or the copy of a memory block
	unsigned int size;
	unsigned int pos;
};

#endif // FILEMAP_H
