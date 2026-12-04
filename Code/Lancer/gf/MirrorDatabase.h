#pragma once

#ifndef LANCER_GF_MIRRORDATABASE_H
#define LANCER_GF_MIRRORDATABASE_H

#include <memory>
#include <vector>

#include <DACOM/DACOM.h>

#include "LoginMgr.h"

/*
 * gf/MirrorDatabase.h
 *
 * The client's copy of a list of records the server keeps for a base (its
 * missions and news) or for a room (its characters, script behaviors and
 * ambient scripts): copies the client owns, in the order they came, and
 * whether the server has sent all of them. update replaces the record of the
 * same key (the new one goes to the end) or appends it, destroy removes one,
 * reset forgets the "all sent" before the records are asked for, the
 * server's "complete" packet sets it, and synchronize waits for it.
 * T is one of Common's record classes (get_key).
 */

template <class T>
class MirrorDatabase
{
public:
	// Deletes the records; the server's records are to come again.
	void clear()
	{
		records.clear();
		reset();
	}

	// The server's records are to come (again).
	void reset()
	{
		synchronized = false;
	}

	// The record of the key (nullptr: none).
	T* find(unsigned long key)
	{
		for (const std::unique_ptr<T>& record : records)
		{
			if (record->get_key() == key)
			{
				return record.get();
			}
		}
		return nullptr;
	}

	int count() const
	{
		return static_cast<int>(records.size());
	}

	// The record at the index (nullptr: none).
	T* at(int index)
	{
		if (index < 0 || index >= count())
		{
			return nullptr;
		}
		return records[index].get();
	}

	// Deletes the record of the key (false: none).
	bool remove(unsigned long key)
	{
		for (auto it = records.begin(); it != records.end(); ++it)
		{
			if ((*it)->get_key() == key)
			{
				records.erase(it);
				return true;
			}
		}
		return false;
	}

	// A copy of the record replaces the one of its key, or is appended.
	void update(const T& record)
	{
		remove(record.get_key());
		records.push_back(std::make_unique<T>(record));
	}

	// Removes the record of the key (the server's destroy packet).
	void destroy(unsigned long key)
	{
		if (!remove(key))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
				"Cannot find record to remove\n");
		}
	}

	// The server has sent all records.
	void complete()
	{
		synchronized = true;
	}

	// Waits for the server's records (5 seconds, 60 online); false: they did
	// not come.
	bool synchronize()
	{
		if (WaitForAnswer(&synchronized, 5.0f, 60.0f) != 1)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
				"Synchronization failed\n");
			synchronized = false;
		}
		return synchronized;
	}

	std::vector<std::unique_ptr<T>> records;
	bool synchronized = false;			// the server's "complete" packet came
};

#endif // LANCER_GF_MIRRORDATABASE_H
