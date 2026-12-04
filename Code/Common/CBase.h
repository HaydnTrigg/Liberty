#pragma once

#ifndef CBASE_H
#define CBASE_H

#include "Common.h"

/*
 * CBase.h
 *
 * The link from an object of the server or the client to the Common.dll
 * object (CObject) it stands for. The CObject advises its CBases when it
 * goes away (CObject::advise / notify_of_destruction); the base class does
 * nothing with either notification.
 */

struct CObject;

struct COMMON_DEC CBase
{
	virtual ~CBase();

	CBase() : cobj(nullptr)
	{
	}

	void advise(bool on)
	{
	}

	void cobject(CObject* object)
	{
		cobj = object;
	}

	CObject* cobject() const
	{
		return cobj;
	}

	INSTANCE_INDEX get_index() const;

	void notify_of_destruction(void* object)
	{
	}

	CObject* cobj;		// the Common.dll object
};

#endif // CBASE_H
