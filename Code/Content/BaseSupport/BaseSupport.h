#pragma once

#ifndef BASESUPPORT_BASESUPPORT_H
#define BASESUPPORT_BASESUPPORT_H

#include "BaseClasses.h"

/*
 * BaseSupport/BaseSupport.h
 *
 * What the two parts of BaseSupport share: the news of the bases
 * (News.cpp) that BaseSupport.cpp hands a player who enters a base.
 */

// The news broadcasts of the base for the player (by his story state), made
// and kept in his visit.
void AddBaseNews(BaseVisit& visit, unsigned int base, const MPlayer* player);

#endif // BASESUPPORT_BASESUPPORT_H
