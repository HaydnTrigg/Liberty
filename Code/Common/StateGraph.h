#pragma once

#ifndef STATEGRAPH_H
#define STATEGRAPH_H

#include <string.h>

#include "Common.h"

/*
 * StateGraph.h
 *
 * The AI's state graphs (AI\state_graph.db): for each behaviour the weight
 * of each behaviour that may follow it (IBehaviorManager's choice of the
 * next behaviour). A graph has an id, a name and a kind (escort or not);
 * pub::StateGraph finds them.
 */

// A state graph of the database.
struct IStateGraph
{
	IStateGraph()
	{
		memset(weights, 0, sizeof(weights));
		id = -1;
	}

	int id;
	int escort;					// 1 when the graph's kind names ESCORT
	char name[0x40];
	float weights[21][21];		// [current behaviour][candidate]
};

namespace pub
{
	namespace StateGraph
	{
		// The kind of a graph: 0, 1 escort (the enumerators are not known).
		enum Type : int
		{
		};

		// The id of the graph of that name and kind (-1 when there is none);
		// the second form takes the name of the graph at 'index'.
		COMMON_DEC int get_state_graph(const char* name, Type type);
		COMMON_DEC int get_state_graph(int index, Type type);

		// The graph of an id (null when there is none).
		COMMON_DEC const IStateGraph* get_state_graph_internal(int id);

		// Reads the database again.
		COMMON_DEC void refresh_state_graph();
	}
}

#endif // STATEGRAPH_H
