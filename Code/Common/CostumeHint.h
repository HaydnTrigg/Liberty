#pragma once

#ifndef COSTUMEHINT_H
#define COSTUMEHINT_H

#include "BaseHint.h"
#include "Common.h"
#include "Costume.h"

/*
 * CostumeHint.h
 *
 * A load hint that names a costume (the hint kind 1). The copy constructor
 * and operator= are the implicit ones.
 */

struct COMMON_DEC CostumeHint : public BaseHint
{
	CostumeHint();

	virtual ~CostumeHint()
	{
	}

	Costume costume;
};

#endif // COSTUMEHINT_H
