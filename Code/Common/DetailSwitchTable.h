#pragma once

#ifndef DETAILSWITCHTABLE_H
#define DETAILSWITCHTABLE_H

#include <vector>

#include "Common.h"

/*
 * DetailSwitchTable.h
 *
 * The distances at which a body part switches its level of detail: pairs
 * read from the "switch" lines of an ini block, for a field of view and a
 * screen width; get_switch_distance interpolates between them. The copy
 * constructor and operator= are the implicit ones.
 */

class INI_Reader;

class COMMON_DEC DetailSwitchTable
{
public:
	DetailSwitchTable();
	~DetailSwitchTable();

	float adjust_distance(float distance, float newFov, float newWidth) const;
	float get_switch_distance(float distance) const;
	void read_from_ini(INI_Reader* ini);

private:
	void add_table_entry(float distance, float value);

public:
	std::vector<std::pair<float, float>> table;	// 16 entries reserved
	float fov;								// half the horizontal field of view (degrees): "fovx" halved
	float sizex;							// "sizex" (1280 when constructed)
};

#endif // DETAILSWITCHTABLE_H
