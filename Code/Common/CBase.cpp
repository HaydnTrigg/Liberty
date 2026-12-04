#include "CBase.h"
#include "CObject.h"

/*
 * CBase.cpp
 *
 * The out of line members of CBase.
 */

CBase::~CBase()
{
}

INSTANCE_INDEX CBase::get_index() const
{
	return cobj->get_index();
}
