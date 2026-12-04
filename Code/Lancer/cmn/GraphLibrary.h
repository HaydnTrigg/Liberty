#pragma once

#ifndef LANCER_CMN_GRAPHLIBRARY_H
#define LANCER_CMN_GRAPHLIBRARY_H

#include <math.h>

#include <algorithm>

#include <windows.h>

/*
 * cmn/GraphLibrary.h
 *
 * The graphs: the [IGraph] sections of the graph files, each the points
 * (t, value) of a curve of floats, integers or colours under a nickname.
 * GraphLib_Find hands a graph out as an IGraph with a reference; a graph
 * whose last reference goes is removed from the library. (IGraph,
 * IGraph::ElemType and its implementation GraphData are the original names.)
 */

struct IGraph
{
	// The type of the values ("Error: invalid IGraph::ElemType"; the [IGraph]
	// type values INTEGER, FLOAT, COLOR).
	enum ElemType
	{
		INTEGER = 1,
		FLOAT = 2,
		COLOR = 3
	};

	// Where t lies on the curve: clamped into [low, high) or repeating over
	// it.
	struct Range
	{
		Range(bool clamp, float low, float high) : clamp(clamp), low(low), high(high)
		{
		}

		// t moved into the range.
		float wrap(float t) const
		{
			if (clamp)
			{
				t = (std::max)(t, low);
				t = static_cast<float>((std::min<double>)(t, high - 0.001));
			}
			else
			{
				float length = high - low;
				double x = (t - low) / length;
				t = static_cast<float>(fabs(x - floor(x)) * length);
			}
			return t;
		}

		// t as a fraction of the range.
		float normalize(float t) const
		{
			return (t - low) / (high - low);
		}

		bool clamp;
		float low;
		float high;
	};

	// A point of the curve: FLOAT graphs hold a float, INTEGER and COLOR graphs
	// an integer (a colour: 0xAARRGGBB) in the same place.
	struct Point
	{
		float t;
		union
		{
			float value;
			DWORD packed;
		};
	};

	struct Desc
	{
		ElemType type;
		unsigned int count;
		Point* points;
	};

	virtual const char* get_name() const = 0;
	virtual ElemType get_type() const = 0;
	virtual unsigned int get_count() const = 0;
	virtual const Range* get_range() const = 0;
	virtual Desc get_desc() const = 0;
	virtual void set_desc(const Desc& desc) = 0;

	// The value at t; 'range' is the range of t (null: the graph's own).
	virtual float get_value(float t, const Range* range) const = 0;

	// The packed value (a colour) at t; 'range' as for get_value.
	virtual DWORD get_packed(float t, const Range* range) const = 0;

	virtual int AddRef() = 0;

	// Removes the graph from the library with the last reference; the
	// references left.
	virtual int Release() = 0;
};

// The graph of a nickname, with a reference (null and a warning: none).
IGraph* GraphLib_Find(const char* name);

// The [IGraph] sections of a file; the number loaded.
int GraphLib_Load(const char* file);

// Releases and removes every graph.
void GraphLib_Shutdown();

#endif // LANCER_CMN_GRAPHLIBRARY_H
