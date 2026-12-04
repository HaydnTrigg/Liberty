#pragma once

#ifndef LANCER_INTERFACE_REGKEYSTACK_H
#define LANCER_INTERFACE_REGKEYSTACK_H

#include <stdlib.h>
#include <string.h>

#include <windows.h>

/*
 * Interface/RegKeyStack.h
 *
 * A stack of open registry keys, each opened inside the one below it; the
 * bottom one is a root key (HKEY_CURRENT_USER). The values are read and
 * written in the key on top. Used for the stored logins
 * (network/LoginList.cpp) and the layout of the intro's tables
 * (Interface/Intro.cpp, Interface/UIFastTable.cpp).
 */

class RegKeyStack
{
public:
	enum
	{
		MAX_KEYS = 32
	};

	RegKeyStack() : count(0)
	{
	}

	~RegKeyStack()
	{
		close();
	}

	// The stack closed and started again with a root key.
	void set_root(HKEY root)
	{
		close();
		push(root);
	}

	HKEY top() const
	{
		if (count > 0)
			return keys[count - 1];
		return NULL;
	}

	void push(HKEY key)
	{
		keys[count++] = key;
	}

	HKEY pop()
	{
		if (count > 0)
			return keys[--count];
		return NULL;
	}

	// The key on top closed and popped.
	void close_top()
	{
		if (count > 0)
			RegCloseKey(pop());
	}

	// Every key closed (the root key too).
	void close()
	{
		while (count > 0)
			RegCloseKey(pop());
	}

	// A key inside the one on top opened and pushed (NULL: failed).
	HKEY open(const char* name, REGSAM access)
	{
		HKEY parent = top();
		if (parent == NULL)
			return NULL;
		if (count >= MAX_KEYS)
			return NULL;

		HKEY key;
		if (RegOpenKeyExA(parent, name, 0, access, &key) == ERROR_SUCCESS)
		{
			push(key);
			return key;
		}
		return NULL;
	}

	// A key inside the one on top opened or created, and pushed (NULL:
	// failed).
	HKEY create(const char* name)
	{
		HKEY parent = top();
		if (parent == NULL)
			return NULL;
		if (count >= MAX_KEYS)
			return NULL;

		HKEY key;
		DWORD disposition;
		if (RegCreateKeyExA(parent, name, 0, const_cast<char*>(""), 0, KEY_READ | KEY_WRITE, NULL, &key,
			&disposition) == ERROR_SUCCESS)
		{
			push(key);
			return key;
		}
		return NULL;
	}

	// A key inside the one on top deleted.
	bool remove(const char* name)
	{
		HKEY parent = top();
		if (parent == NULL)
			return false;
		return RegDeleteKeyA(parent, name) == ERROR_SUCCESS;
	}

	// The size of a string value (-1: none).
	int get_string_size(const char* name)
	{
		DWORD type;
		DWORD size = 0;
		if (RegQueryValueExA(top(), name, NULL, &type, NULL, &size) != ERROR_SUCCESS)
			return -1;
		if (type != REG_SZ)
			return -1;
		return size;
	}

	// A string value read into the buffer; its size (-1: none).
	int get_string(const char* name, char* buffer, DWORD size)
	{
		DWORD type;
		if (RegQueryValueExA(top(), name, NULL, &type, reinterpret_cast<BYTE*>(buffer), &size) != ERROR_SUCCESS)
			return -1;
		if (type != REG_SZ)
			return -1;
		return size;
	}

	// A number value: a REG_DWORD, or a string of digits.
	bool get_int(const char* name, int& value)
	{
		char data[32];
		DWORD type;
		DWORD size = sizeof(data) - 1;
		if (RegQueryValueExA(top(), name, NULL, &type, reinterpret_cast<BYTE*>(data), &size) != ERROR_SUCCESS)
			return false;
		data[size] = 0;		// a string's terminator: the registry does not guarantee one
		if (type == REG_DWORD)
			value = *reinterpret_cast<int*>(data);
		else if (type == REG_SZ)
			value = atoi(data);
		else
			return false;
		return true;
	}

	void set_string(const char* name, const char* value)
	{
		RegSetValueExA(top(), name, 0, REG_SZ, reinterpret_cast<const BYTE*>(value), strlen(value) + 1);
	}

	void set_int(const char* name, int value)
	{
		RegSetValueExA(top(), name, 0, REG_DWORD, reinterpret_cast<const BYTE*>(&value), sizeof(value));
	}

	int count;
	HKEY keys[MAX_KEYS];
};

#endif // LANCER_INTERFACE_REGKEYSTACK_H
