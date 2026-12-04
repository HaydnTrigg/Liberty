#pragma once

#ifndef FUSEDB_H
#define FUSEDB_H

#include <list>

#include "Common.h"
#include "TString.h"

/*
 * FuseDB.h
 *
 * Common.dll's list of the ini files the fuses are read from; the server
 * reads its fuses from the same files. operator= is the implicit one.
 */

class COMMON_DEC FuseDB
{
public:
	static void AddFuseINIFile(const char* file);
	static void Shutdown();

protected:
	static std::list<TString<260>> m_FuseINIFiles;
};

#endif // FUSEDB_H
