#pragma once

#ifndef LANCER_GF_SCRIPTBEHAVIORLIST_H
#define LANCER_GF_SCRIPTBEHAVIORLIST_H

#include <Common/ScriptBehavior.h>

#include "gf/MirrorDatabase.h"

/*
 * gf/ScriptBehaviorList.h
 *
 * The script behaviors of a room (Common's ScriptBehavior: a character's
 * scripts and mission offer). They are one of the location controller's
 * mirror databases of the room (LocationController::get_script_behaviors);
 * gf/CharacterInfo.h starts them, finding a behavior by its key.
 */

using ScriptBehaviorList = MirrorDatabase<ScriptBehavior>;

#endif // LANCER_GF_SCRIPTBEHAVIORLIST_H
