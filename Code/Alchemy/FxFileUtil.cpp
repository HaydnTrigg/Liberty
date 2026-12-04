#include "FxFileUtil.h"

/*
 * FxFileUtil.cpp
 *
 * One file of an IFileSystem (FxFileUtil.h).
 */

FxFileUtil::FxFileUtil(IFileSystem* fileSystem, const char* name, bool write) : fileSystem(fileSystem)
{
	DAFILEDESC desc(name, "FileSystem");
	if (write)
	{
		desc.dwShareMode = 0;
		desc.dwDesiredAccess = GENERIC_READ | GENERIC_WRITE;
		desc.dwCreationDistribution = CREATE_ALWAYS;
	}

	file = fileSystem->OpenChild(&desc);
	if (file == INVALID_HANDLE_VALUE)
	{
		// As shipped: the same text when a file to read is missing.
		GENERAL_ERROR("Couldn't create write chunk\n");
	}
}

FxFileUtil::~FxFileUtil()
{
	if (file != INVALID_HANDLE_VALUE)
	{
		fileSystem->CloseHandle(file);
		file = INVALID_HANDLE_VALUE;
	}
}

int FxFileUtil::write(const void* data, U32 size)
{
	DWORD written = static_cast<DWORD>(-1);
	if (!fileSystem->WriteFile(file, data, size, &written, nullptr))
	{
		return -1;
	}
	return written != size ? -1 : 0;
}

int FxFileUtil::read(void* data, U32 size)
{
	DWORD done = static_cast<DWORD>(-1);
	if (!fileSystem->ReadFile(file, data, size, &done, nullptr))
	{
		return -1;
	}
	return done != size ? -1 : 0;
}

int FxFileUtil::write_string(const char* text)
{
	U16 length = 0;
	if (text != nullptr)
	{
		length = static_cast<U16>(strlen(text) + 1);
	}

	write(&length, 2);
	if (length == 0)
	{
		return 0;
	}

	int result = write(text, length);
	if (length & 1)
	{
		const U8 pad = 0;
		return write(&pad, 1);
	}
	return result;
}

int FxFileUtil::read_string(char* text, U32 capacity)
{
	U16 length;
	if (read(&length, 2) < 0)
	{
		return -1;
	}

	if (length == 0)
	{
		*text = 0;
		return 0;
	}
	if (length > capacity)
	{
		return -1;
	}

	int result = read(text, length);
	if (length & 1)
	{
		U8 pad;
		return read(&pad, 1);
	}
	return result;
}
