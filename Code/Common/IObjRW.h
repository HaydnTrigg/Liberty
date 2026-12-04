#pragma once

#ifndef IOBJRW_H
#define IOBJRW_H

#include "IObjAffect.h"
#include "IObjInspect.h"
#include "Watchable.h"

/*
 * IObjRW.h
 *
 * The object interface the server and the AI talk to: an object in space
 * can be looked at (IObjInspect) and asked to do things (IObjAffect), and
 * watched (Watchable). The server's objects implement it through
 * IObjInspectImpl (<Common/IObjInspectImpl.h>).
 */

struct IObjRW : public IObjInspect, public IObjAffect, public Watchable
{
};

#endif // IOBJRW_H
