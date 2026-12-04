#pragma once

#ifndef BASEHINT_H
#define BASEHINT_H

#include "Common.h"

/*
 * BaseHint.h
 *
 * A hint the server gives a client about what it will have to load soon
 * (FLPACKET_SERVER_LOADHINT). The copy constructor and operator= are the
 * implicit ones.
 */

struct COMMON_DEC BaseHint
{
	virtual ~BaseHint()
	{
	}

	BaseHint()
	{
	}

	unsigned int type;						// the kind of hint (1: a costume)
};

#endif // BASEHINT_H
