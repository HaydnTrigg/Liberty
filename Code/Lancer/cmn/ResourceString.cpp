#include <string.h>
#include <wchar.h>

#include "cmn/ResourceString.h"
#include "Interface/RichTextWin.h"

/*
 * cmn/ResourceString.cpp
 *
 * LoadResourceString: the string table entry of an id, read directly from
 * the resource DLL its high word selects (block (id >> 4) + 1, entry id & 15,
 * as LoadStringW does), else the HTML resource of the id.
 */

// The length of the id's string table entry (no buffer), or the number of
// characters copied into 'buffer'. 'module' is not used.
static int LoadStringTableEntry(HINSTANCE, unsigned int id, wchar_t* buffer, int count)
{
	HINSTANCE dll = RichDisplay_GetResourceModule(&id);
	const unsigned int block = (id >> 4) + 1;
	unsigned int index = id & 15;
	HRSRC resource = FindResourceExA(dll, RT_STRING, MAKEINTRESOURCEA(block), 0);
	const wchar_t* text = nullptr;
	if (resource != nullptr)
	{
		text = static_cast<const wchar_t*>(LockResource(LoadResource(dll, resource)));
	}
	if (text == nullptr)
	{
		if (buffer != nullptr)
		{
			*buffer = 0;
		}
		return 0;
	}

	// Each entry is its length followed by its characters.
	while (index > 0)
	{
		index--;
		text += *text + 1;
	}

	const unsigned int length = *text;
	if (buffer == nullptr)
	{
		return length;
	}

	unsigned int n = count - 1;
	if (n >= length)
	{
		n = length;
	}
	wcsncpy(buffer, text + 1, n);
	buffer[n] = 0;
	return n;
}

int LoadResourceString(HINSTANCE module, unsigned int id, wchar_t* buffer, int count)
{
	if (count < 1)
	{
		return 0;
	}

	const int length = LoadStringTableEntry(module, id, buffer, count);
	if (length == 0)
	{
		HINSTANCE dll = RichDisplay_GetResourceModule(&id);
		const unsigned int html = static_cast<unsigned short>(id);
		unsigned int size = 0;
		const wchar_t* text = nullptr;
		if (RichDisplay_FindHtml(dll, html, &text, &size))
		{
			// The first character is skipped unchecked: the byte order
			// mark the HTML resources start with.
			unsigned int n = size - 1;
			if (n >= static_cast<unsigned int>(count - 1))
			{
				n = count - 1;
			}
			memcpy(buffer, text + 1, n * sizeof(wchar_t));
			buffer[n] = 0;
			return n;
		}
	}
	return length;
}
