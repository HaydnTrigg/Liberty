#pragma once

#ifndef CESCANNER_H
#define CESCANNER_H

#include <vector>

#include "CInternalEquip.h"
#include "Common.h"
#include "EquipDesc.h"
#include "ScanList.h"

/*
 * CEScanner.h
 *
 * A ship's scanner: the radar range, the cargo scan range and the objects it
 * sees (its scan list, filtered by the object types scan_for_types gives).
 * ScanCargo reads another object's cargo into scannedCargo.
 */

struct IObjRW;

namespace Archetype
{
	struct Scanner;
}

class COMMON_DEC CEScanner : public CInternalEquip, private ScanList::Filter
{
public:
	enum ScanResult : int
	{
		SCAN_OUT_OF_RANGE = 0,
		SCAN_NO_POWER = 1,
		SCAN_OK = 2,
		SCAN_NO_TARGET = 4,
	};

	CEScanner(CEqObj* owner, unsigned short id, const Archetype::Scanner* archetype, bool temporary);
	virtual ~CEScanner();

	float GetCargoScanRange() const;
	float GetRadarRange() const;
	ScanResult ScanCargo(CEqObj* object);
	const Archetype::Scanner* ScannerArch() const;
	virtual bool Update(float delta, unsigned int flags);

	static CEScanner* cast(CEquip* equip);
	static const CEScanner* cast(const CEquip* equip);

	void clear_cache();
	void scan_for_types(unsigned int types);

protected:
	virtual bool add_obj(IObjRW* obj);

public:
	ScanList scanList;
	std::vector<EquipDesc> scannedCargo;
	unsigned int scannedTypes;				// the object types scanned for since clear_cache
};

#endif // CESCANNER_H
