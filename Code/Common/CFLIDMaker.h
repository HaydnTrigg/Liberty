#pragma once

#ifndef CFLIDMAKER_H
#define CFLIDMAKER_H

#include "Common.h"

/*
 * CFLIDMaker.h
 *
 * Makes ids: the ids of the objects created at run time (the server's shots,
 * mines, loot ...; 30 bits) and the static ids of nicknames (a CRC of the
 * name, built by Initialize). One maker for the process (GetInstance makes
 * it, Shutdown deletes it). operator= is the implicit one.
 */

class Crc;

class COMMON_DEC CFLIDMaker
{
public:
	unsigned int AllocateObjectID()
	{
		return m_nextObjectID++ & 0x3FFFFFFF;
	}

	unsigned int CreateStaticID(const char* name);
	static CFLIDMaker* GetInstance();
	int Initialize();
	static void Shutdown();

	static CFLIDMaker* m_pTheMaker;

protected:
	CFLIDMaker() : m_pCRC(nullptr), m_nextObjectID(1)
	{
	}

	~CFLIDMaker();

	Crc* m_pCRC;							// the CRC Initialize builds; the destructor deletes it
	unsigned int m_nextObjectID;
};

#endif // CFLIDMAKER_H
