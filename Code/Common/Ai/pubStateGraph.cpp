#include <stdio.h>
#include <string.h>
#include <windows.h>

#include <Common/Common.h>
#include <Common/StateGraph.h>

#include "../CommonInternal.h"
#include "StateGraphDB.h"

/*
 * pubStateGraph.cpp
 *
 * pub::StateGraph: the AI's state graphs, read from AI\state_graph.db
 * (DataConfig::startup loads them, DataConfig::shutdown frees them).
 */

// The state graphs read.
struct StateGraphList
{
	~StateGraphList()
	{
		clear();
	}

	void clear()
	{
		delete[] graphs;
		graphs = nullptr;
		count = 0;
	}

	void allocate(int n)
	{
		count = n;
		graphs = new IStateGraph[n];
	}

	int count = 0;
	IStateGraph* graphs = nullptr;
};

static StateGraphList state_graphs;

int pub::StateGraph::get_state_graph(const char* name, Type type)
{
	for (int i = 0; i < state_graphs.count; i++)
	{
		if (!_stricmp(state_graphs.graphs[i].name, name) && state_graphs.graphs[i].escort == type)
		{
			return state_graphs.graphs[i].id;
		}
	}
	return -1;
}

// The graph of that type with the name of the graph at 'index'.
int pub::StateGraph::get_state_graph(int index, Type type)
{
	for (int i = 0; i < state_graphs.count; i++)
	{
		if (!_stricmp(state_graphs.graphs[i].name, state_graphs.graphs[index].name) &&
			state_graphs.graphs[i].escort == type)
		{
			return state_graphs.graphs[i].id;
		}
	}
	return -1;
}

const IStateGraph* pub::StateGraph::get_state_graph_internal(int id)
{
	for (int i = 0; i < state_graphs.count; i++)
	{
		if (state_graphs.graphs[i].id == id)
		{
			return &state_graphs.graphs[i];
		}
	}
	return nullptr;
}

void pub::StateGraph::refresh_state_graph()
{
	state_graphs.clear();
	char path[MAX_PATH];
	GetFileSysPath(path, "AI\\state_graph.db", nullptr);
	load_state_graphs(path);
}

// The header gives the number of graphs and of behaviours, then each graph
// its name, its kind and the 21 x 21 weights.
void pub::StateGraph::load_state_graphs(const char* file)
{
	FILE* f = fopen(file, "r");
	if (!f)
	{
		COMMON_ERROR("pub::StateGraph: unable to load state graph definitions");
		return;
	}

	int count = 0;
	fscanf(f, "%*s%d", &count);
	int behaviors = 0;
	fscanf(f, "%*s%d", &behaviors);
	if (behaviors != 21)
	{
		COMMON_ERROR("pub::StateGraph: state graph definitions don't sync with current behavior list, "
			"need to re-save state_graph.ini");
		fclose(f);
		return;
	}

	state_graphs.allocate(count);
	for (int i = 0; i < count; i++)
	{
		IStateGraph& graph = state_graphs.graphs[i];
		fscanf(f, "%s", graph.name);
		char kind[256];
		fscanf(f, "%s", kind);
		graph.escort = strstr(kind, "ESCORT") != nullptr;
		for (int from = 0; from < 21; from++)
		{
			for (int to = 0; to < 21; to++)
			{
				fscanf(f, "%f", &graph.weights[from][to]);
			}
		}
		graph.id = i;
	}
	fclose(f);
}

void pub::StateGraph::free_state_graphs()
{
	state_graphs.clear();
}
