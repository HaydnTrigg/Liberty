#pragma once

#ifndef PERSISTCOMPOUND_H__
#define PERSISTCOMPOUND_H__

#include <Core/PersistMath.h>	// PersistVector, PersistMatrix
#include <Core/typedefs.h>

#include "JointInfo.h"			// JT_*_NAME: the files of the connections are named after the joint types

/*
 * PersistCompound.h
 *
 * A compound archetype as it is stored in a file system: the "Cmpnd"
 * directory with one directory per part ("Root", "Part..."), each holding
 * the name of the part and the file it is made from, and the "Cons"
 * directory with one file of fixed size records per type of joint.
 *
 * Conquest's <PersistCompound.h>, without the damped spring.
 */

const int PARTNAME_MAX = 64;
const int PARTFILENAME_MAX = PARTNAME_MAX;

#define IFS_COMPOUND_DIRECTORY "Cmpnd"
#define CONNECTION_DIR_NAME "Cons"
#define PART_STEM "Part"
#define ROOT_OBJ_NAME "Root"

const char OBJECT_NAME[] = "Object name";
const char FILE_NAME[] = "File name";

struct Fix
{
	char parent[PARTNAME_MAX];
	char child[PARTNAME_MAX];
	PersistVector pos;
	PersistMatrix orient;
};

typedef Fix Loose;
typedef Fix Trans;

struct Rev
{
	char parent[PARTNAME_MAX];
	char child[PARTNAME_MAX];
	PersistVector parent_point;
	PersistVector child_point;
	PersistMatrix rel_orientation;
	PersistVector axis;
	SINGLE min; // Radians
	SINGLE max;
};

typedef Rev Pris;

struct Cyl
{
	char parent[PARTNAME_MAX];
	char child[PARTNAME_MAX];
	PersistVector parent_point;
	PersistVector child_point;
	PersistMatrix rel_orientation;
	PersistVector axis;
	SINGLE min_trans;
	SINGLE max_trans;
	SINGLE min_rot;
	SINGLE max_rot;
};

struct PersistSphere
{
	char parent[PARTNAME_MAX];
	char child[PARTNAME_MAX];

	PersistVector parent_point;
	PersistVector child_point;

	PersistMatrix rel_orientation;

	SINGLE min_about_i;
	SINGLE max_about_i;

	SINGLE min_about_j;
	SINGLE max_about_j;

	SINGLE min_about_k;
	SINGLE max_about_k;
};

#endif // PERSISTCOMPOUND_H__
