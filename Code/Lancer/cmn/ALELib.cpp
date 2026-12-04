#include <string.h>

#include <map>
#include <string>

#include <Alchemy/IAlchemy.h>
#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <ReadFile/FileSys.h>

#include "cmn/ALELib.h"

/*
 * cmn/ALELib.cpp
 *
 * The register of the loaded Alchemy effect libraries, by file name
 * (without case). A library is never unloaded: Release only counts down.
 */

namespace
{
	struct NoCaseLess
	{
		bool operator()(const std::string& a, const std::string& b) const
		{
			return _stricmp(a.c_str(), b.c_str()) < 0;
		}
	};

	struct ALELibEntry
	{
		int refs;
		int id;
	};

	std::map<std::string, ALELibEntry, NoCaseLess> libs;
	int nextID = 1;
}

int ALELib::Load(const UniqueCacheString& file)
{
	if (*file.value == 0)
	{
		return -1;
	}

	auto it = libs.find(file.value);
	if (it != libs.end())
	{
		++it->second.refs;
		return it->second.id;
	}

	if (DALib::Alchemy == nullptr)
	{
		return -1;
	}

	COMPTR<IFileSystem> fs;
	DAFILEDESC desc(file);
	if (DALib::Data->CreateInstance(&desc, fs) != GR_OK)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Failed to load %s.", __FILE__, __LINE__, static_cast<const char*>(file));
		return -1;
	}

	DALib::Alchemy->read(fs);
	DALib::FxEffectLibrary->read(fs);

	const int id = nextID++;
	libs.emplace(file.value, ALELibEntry{ 1, id });
	return id;
}

int ALELib::Release(int id)
{
	if (id == -1)
	{
		return -1;
	}

	for (auto& [name, entry] : libs)
	{
		if (entry.id == id)
		{
			const int refs = --entry.refs;
			if (refs < 0)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s ref count < 0!", __FILE__, __LINE__, name.c_str());
			}
			return refs;
		}
	}
	return -1;
}

int ALELib::Shutdown()
{
	int dangling = 0;
	for (const auto& [name, entry] : libs)
	{
		if (entry.refs > 0)
		{
			++dangling;
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: ALELib::Shutdown(): %s has %d dangling refs.", __FILE__, __LINE__, name.c_str(), entry.refs);
		}
	}

	libs.clear();
	return dangling;
}
