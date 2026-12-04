#include <stdlib.h>
#include <string.h>

#include <algorithm>
#include <list>
#include <string>

#include <windows.h>

#include <Common/INI_Reader.h>
#include <Common/TString.h>
#include <Core/LegacyCrt.h>
#include <DACOM/DACOM.h>

#include "cmn/GraphLibrary.h"

/*
 * cmn/GraphLibrary.cpp
 *
 * The graph library: the [IGraph] sections of the graph files (nickname,
 * type FLOAT / COLOR / INTEGER and the points (t, value) of a curve), kept as
 * GraphData objects in a list by nickname and handed out as IGraph with a
 * reference count. A graph whose last reference goes is removed from the
 * list. The values between two points are interpolated.
 */

namespace
{
	// The most points of one graph.
	const int MAX_GRAPH_POINTS = 1024;

	// A graph of the library: an IGraph with its nickname, its points and
	// the range of their t.
	struct GraphData final : public IGraph
	{
		GraphData() : range(false, 0.0f, 0.0f)
		{
			desc.type = static_cast<ElemType>(0);
			desc.count = 0;
			desc.points = nullptr;
		}

		~GraphData()
		{
			free_points();
		}

		GraphData(const GraphData&) = delete;
		GraphData& operator=(const GraphData&) = delete;

		const char* get_name() const override
		{
			return name.c_str();
		}

		ElemType get_type() const override
		{
			return desc.type;
		}

		unsigned int get_count() const override
		{
			return desc.count;
		}

		const Range* get_range() const override
		{
			return &range;
		}

		Desc get_desc() const override
		{
			return desc;
		}

		void set_desc(const Desc& d) override;
		float get_value(float t, const Range* r) const override;
		DWORD get_packed(float t, const Range* r) const override;

		int AddRef() override
		{
			return ++refs;
		}

		int Release() override;

		// Gives a new graph (no points, no references) its nickname and its
		// first reference.
		bool init(const char* nickname)
		{
			if (refs == 0 && desc.points == nullptr)
			{
				name = nickname;
				AddRef();
				return true;
			}

			return false;
		}

		void free_points()
		{
			if (desc.points)
			{
				free(desc.points);
				desc.points = nullptr;
			}
		}

		void allocate(unsigned int count)
		{
			if (desc.points == nullptr || count != desc.count)
			{
				desc.points = static_cast<Point*>(realloc(desc.points, count * sizeof(Point)));
				desc.count = count;
			}
		}

		float find(float t, const Range* r, const Point*& p0, const Point*& p1) const;

		std::string name;				// the nickname
		Desc desc;
		Range range;					// the t of the points
		int refs = 0;
	};

	std::list<GraphData> graphs;

	int GraphData::Release()
	{
		if (--refs != 0)
		{
			return refs;
		}

		for (auto i = graphs.begin(); i != graphs.end(); ++i)
		{
			if (this == &*i)
			{
				graphs.erase(i);
				break;
			}
		}

		return 0;
	}

	// d has at least one point.
	void GraphData::set_desc(const Desc& d)
	{
		desc.type = d.type;

		const bool same = d.points == desc.points && d.count <= desc.count;
		if (d.count != desc.count)
		{
			if (d.count > 0)
			{
				allocate(d.count);
			}
			else
			{
				free_points();
			}
		}

		if (!same)
		{
			memcpy(desc.points, d.points, d.count * sizeof(Point));
		}

		range.low = range.high = desc.points[0].t;
		for (unsigned int i = 1; i < desc.count; i++)
		{
			const float t = desc.points[i].t;
			range.low = (std::min)(range.low, t);
			range.high = (std::max)(range.high, t);
		}
	}

	// t on the curve (r: t's range, mapped onto the graph's own; null: t in
	// the graph's own range) and the points around it - the first / last one
	// outside the curve.
	float GraphData::find(float t, const Range* r, const Point*& p0, const Point*& p1) const
	{
		float x;
		if (r != nullptr)
		{
			x = r->normalize(r->wrap(t)) * (range.high - range.low) + range.low;
		}
		else
		{
			x = range.wrap(t);
		}

		int i0 = 0;
		int i1 = desc.count - 1;
		if (x <= desc.points[0].t)
		{
			i1 = 0;
		}
		else if (x >= desc.points[i1].t)
		{
			i0 = i1;
		}
		else
		{
			while (i1 - i0 > 1)
			{
				const int i = (i0 + i1) / 2;
				if (x < desc.points[i].t)
				{
					i1 = i;
				}
				else
				{
					i0 = i;
				}
			}
		}

		p0 = &desc.points[i0];
		p1 = &desc.points[i1];
		return x;
	}

	float GraphData::get_value(float t, const Range* r) const
	{
		const Point* p0;
		const Point* p1;
		const float x = find(t, r, p0, p1);

		// f: p0's share.
		const float d = p1->t - p0->t;
		const float f = d > 0.0f ? (p1->t - x) / d : 1.0f;
		return (1.0f - f) * p1->value + p0->value * f;
	}

	DWORD GraphData::get_packed(float t, const Range* r) const
	{
		const Point* p0;
		const Point* p1;
		const float x = find(t, r, p0, p1);

		// f: p1's share.
		const float d = p1->t - p0->t;
		const float f = d > 0.0f ? (x - p0->t) / d : 1.0f;
		const float g = 1.0f - f;

		const DWORD c0 = p0->packed;
		const DWORD c1 = p1->packed;
		const DWORD red = static_cast<DWORD>(((c0 >> 16) & 0xFF) * g + ((c1 >> 16) & 0xFF) * f);
		const DWORD alpha = static_cast<DWORD>((c0 >> 24) * g + (c1 >> 24) * f);
		const DWORD green = static_cast<DWORD>(((c0 >> 8) & 0xFF) * g + ((c1 >> 8) & 0xFF) * f);
		const DWORD blue = static_cast<DWORD>((c0 & 0xFF) * g + (c1 & 0xFF) * f);
		return ((alpha & 0xFF) << 24) | ((red & 0xFF) << 16) | ((green & 0xFF) << 8) | (blue & 0xFF);
	}

	// GraphLib_Load's errors.
	void Error(const char* text, const char* caption)
	{
		MessageBoxA(nullptr, text, caption, MB_OK);
	}

	// The element type of an [IGraph] type value (0: none of them).
	IGraph::ElemType GetElemType(const char* value)
	{
		if (_stricmp(value, "FLOAT") == 0)
		{
			return IGraph::FLOAT;
		}

		if (_stricmp(value, "COLOR") == 0)
		{
			return IGraph::COLOR;
		}

		if (_stricmp(value, "INTEGER") == 0)
		{
			return IGraph::INTEGER;
		}

		return static_cast<IGraph::ElemType>(0);
	}

	// The graph of a nickname (not case sensitive); null if there is none.
	GraphData* FindGraph(const char* nickname)
	{
		for (GraphData& graph : graphs)
		{
			if (_stricmp(graph.get_name(), nickname) == 0)
			{
				return &graph;
			}
		}

		return nullptr;
	}

	// A new graph of a nickname (one reference); null if the nickname is
	// taken.
	GraphData* CreateGraph(const char* nickname)
	{
		if (FindGraph(nickname))
		{
			return nullptr;
		}

		GraphData* graph = &graphs.emplace_back();
		if (graph->init(nickname))
		{
			return graph;
		}

		graphs.pop_back();
		return nullptr;
	}
}

IGraph* GraphLib_Find(const char* nickname)
{
	GraphData* graph = FindGraph(nickname);
	if (graph)
	{
		graph->AddRef();
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: GraphLib - failed to find '%s'\n", __FILE__, __LINE__, nickname);
	}

	return graph;
}

int GraphLib_Load(const char* file)
{
	IGraph::Point points[MAX_GRAPH_POINTS];
	int loaded = 0;

	INI_Reader ini;
	if (!ini.open(file, false))
	{
		Error(file, "Error: unable to open IGraph file");
		return loaded;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("IGraph"))
		{
			continue;
		}

		// The nickname, then the type; every value after the type is a
		// point. An invalid type skips only the type's line.
		TString<128> nickname;
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				nickname = ini.get_value_ptr();
				continue;
			}

			if (!ini.is_value("type"))
			{
				continue;
			}

			const IGraph::ElemType type = GetElemType(ini.get_value_ptr());
			if (!type)
			{
				Error(ini.get_value_ptr(), "Error: invalid IGraph::ElemType");
				continue;
			}

			// The points past MAX_GRAPH_POINTS are left out.
			int count = 0;
			while (ini.read_value())
			{
				if (ini.is_value("point"))
				{
					if (count == MAX_GRAPH_POINTS)
					{
						(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: GraphLib - '%s' has more than %d points\n", __FILE__, __LINE__, static_cast<const char*>(nickname), MAX_GRAPH_POINTS);
						continue;
					}

					points[count].t = ini.get_value_float(0);
					if (type == IGraph::FLOAT)
					{
						points[count].value = ini.get_value_float(1);
					}
					else
					{
						// A colour above INT_MAX wraps as VC6's conversion did.
						points[count].packed = LegacyFtol(ini.value_num(1));
					}

					count++;
				}
				else
				{
					Error(ini.get_line_ptr(), "Error: unknown IGraph parameter");
				}
			}

			if (count == 0)
			{
				Error(nickname, "Error: IGraph without points");
				continue;
			}

			GraphData* graph = CreateGraph(nickname);
			if (graph)
			{
				IGraph::Desc desc;
				desc.type = type;
				desc.count = count;
				desc.points = points;
				graph->set_desc(desc);
				loaded++;
			}
			else
			{
				Error(nickname, "Error: unable to create IGraph object (duplicate?)");
			}
		}
	}

	return loaded;
}

void GraphLib_Shutdown()
{
	while (!graphs.empty())
	{
		graphs.front().Release();
	}

	graphs.clear();
}
