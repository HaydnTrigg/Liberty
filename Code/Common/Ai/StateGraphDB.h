#pragma once

#ifndef STATEGRAPHDB_H
#define STATEGRAPHDB_H

/*
 * StateGraphDB.h
 *
 * The state graphs' loader and its release (pubStateGraph.cpp, not
 * exported): DataConfig::startup loads AI\state_graph.db with it,
 * DataConfig::shutdown frees the graphs. The exported queries are in
 * StateGraph.h.
 */

namespace pub
{
	namespace StateGraph
	{
		void load_state_graphs(const char* file);
		void free_state_graphs();
	}
}

#endif // STATEGRAPHDB_H
