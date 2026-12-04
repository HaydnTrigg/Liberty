#pragma once

#ifndef LANCER_CMN_CACHEDWIRE_H
#define LANCER_CMN_CACHEDWIRE_H

#include <windows.h>

#include <EngBase/IEngine.h>

/*
 * cmn/CachedWire.h
 *
 * The wireframe of a model for the HUD's target views: Init collects the
 * lines of the root instance and of each of its children in model space - a
 * part's VMeshWire node if it has one, otherwise the sharp edges of its mesh -
 * with the vertices in the part's colour. Mark / HideMarked / Show switch
 * parts off and on (Show recolours them); Draw puts the visible parts into one
 * vertex buffer and draws them as a line list.
 */

struct ICamera;
class Transform;

class CachedWire
{
public:
	struct Part;

	CachedWire();

	~CachedWire()
	{
		Clear();
	}

	CachedWire(const CachedWire&) = delete;
	CachedWire& operator=(const CachedWire&) = delete;

	void Clear();
	// The wireframe of the root and its children, in one colour.
	bool Init(INSTANCE_INDEX root, DWORD color);
	void Mark(INSTANCE_INDEX inst, bool children);
	// The marked parts hidden, the root excepted.
	void HideMarked();
	// A part (and its children) shown in a colour.
	bool Show(INSTANCE_INDEX inst, bool children, DWORD color);
	void Draw(ICamera* camera, const Transform& xform);

private:
	Part* parts;						// new[]
	int num_parts;
	int num_indices;					// of all parts
	int num_vertices;					// of all parts
	U16* indices;						// the visible parts' lines, made by Draw
};

#endif // LANCER_CMN_CACHEDWIRE_H
