#pragma once

#ifndef _PERSISTANIM_H_
#define _PERSISTANIM_H_

/*
 * PersistAnim.h
 *
 * The animation scripts of a file system: "Animation\Script" holds one
 * directory per script, and a script one directory per channel mapping. The
 * stem of the directory's name says what the channel drives (a joint, an
 * object or an event handler); inside are the names of the parts and the
 * "Channel" directory with the channel archetype.
 *
 * Conquest's <PersistAnim.h>; the older layout with one file of mapping
 * records per script is no longer read.
 */

#define ANIMATION_DIR_NAME "Animation"
#define SCRIPT_DIR_NAME "Script"

const char PersistAnimJointMapStem[] = "Joint map";
const char PersistAnimObjectMapStem[] = "Object map";
const char PersistAnimEventMapStem[] = "Event map";

const char PersistAnimParentFilename[] = "Parent name";
const char PersistAnimChildFilename[] = "Child name";
const char PersistAnimChannelData[] = "Channel";
const char PersistAnimRootHeightFilename[] = "Root height";

#endif // _PERSISTANIM_H_
