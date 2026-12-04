#pragma once

#ifndef SYSTEMCONNECTIONS_SYSTEMCONNECTIONS_H
#define SYSTEMCONNECTIONS_SYSTEMCONNECTIONS_H

#include <map>

#include "ContentInternal.h"

/*
 * SystemConnections.h
 *
 * The tables of the shortest paths between the star systems, shared by the
 * files of SystemConnections: one table per ConnectionType (any connection,
 * the jump gates, the jump holes), each by the start system, then by the
 * system a path leads to.
 */

// The paths from one system, by the system they lead to.
typedef std::map<unsigned int, SystemPath> SystemPaths;

// The paths by start system.
typedef std::map<unsigned int, SystemPaths> SystemPathTable;

// The table of a ConnectionType (null for another value).
SystemPathTable* GetSystemPathTable(int type);

// The number of systems on the path from 'from' to 'to' (both included), -1
// if the table has none.
int GetPathLength(unsigned int from, unsigned int to, int type);

// Computes the three tables (once); 'save' writes them below ..\data.
void ComputeSystemPaths(bool save);

#endif // SYSTEMCONNECTIONS_SYSTEMCONNECTIONS_H
