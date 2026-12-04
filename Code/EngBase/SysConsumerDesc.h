#pragma once

#ifndef __SYSCONSUMERDESC_H
#define __SYSCONSUMERDESC_H

#include <DACOM.h>

/*
 * SysConsumerDesc.h
 *
 * The descriptor the engine (engbase.dll) creates its aggregated components
 * with: an aggregation descriptor that also hands over the system container.
 * Conquest's <SysConsumerDesc.h>; the factories of the components check this
 * size and read the system at this offset.
 */

struct SYSCONSUMERDESC : public AGGDESC
{
	struct IDAComponent* system;	// +0x14 system component provider

	SYSCONSUMERDESC(const C8* _interface_name = 0) : AGGDESC(_interface_name), system(0)
	{
		size = sizeof(*this);
	}
};

#endif // __SYSCONSUMERDESC_H
