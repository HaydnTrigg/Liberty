#pragma once

#ifndef PHYARCH_H
#define PHYARCH_H

#include <functional>
#include <map>

#include <x86math/3dMath.h>

#include "CheapSet.h"
#include "Common.h"

/*
 * PhyArch.h
 *
 * The physical parts of an archetype, as LoadSurfaces reads them from its
 * .sur file (Archetype::Root::get_phy_part): the IVP surface of each part,
 * its extents and its hardpoint ids.
 */

class IVP_Compact_Surface;

namespace PhyArch
{
	// The copy constructor is implicit (it shares the surface); operator= is
	// written out (it frees the surface and copies the other's).
	struct COMMON_DEC Part
	{
		Part();
		~Part();

		void clear();
		Part& operator=(const Part& other);

		bool fixed;								// true after the constructor and clear, "!fxd" clears it (a part not fixed becomes an object of its own)
		IVP_Compact_Surface* surface;			// "surf" (freed with ivp_free_aligned)
		Vector extentsMin;						// the extents' minimum ("exts")
		Vector extentsMax;						// the extents' maximum ("exts")
		CheapSet<unsigned int, std::less<unsigned int>> hardpoints;	// the part's hardpoint ids ("hpid")
	};

	COMMON_DEC const Part* GetDefaultPart();

	COMMON_DEC bool LoadSurfaces(const char* file, std::map<unsigned int, Part>& parts);
}

#endif // PHYARCH_H
