#pragma once

#ifndef HARDPOINTSUMMARY_H
#define HARDPOINTSUMMARY_H

#include "Common.h"

/*
 * HardpointSummary.h
 *
 * The hardpoints of an engine instance and its children, collected once
 * (analyze_instance): the name, the HardpointInfo (EngBase's IHardpoint.h)
 * and the instance of each, by index or name. expire_instance forgets the
 * instances (they become -1). It is not copyable (it frees the names and
 * arrays it owns).
 */

struct HardpointInfo;

class COMMON_DEC HardpointSummary
{
public:
	virtual ~HardpointSummary();
	HardpointSummary();
	HardpointSummary(const HardpointSummary&) = delete;
	HardpointSummary& operator=(const HardpointSummary&) = delete;

	int analyze_instance(INSTANCE_INDEX instance);
	void clear();
	void destroy();
	void expire_instance();
	int find_name(const char* name) const;
	INSTANCE_INDEX find_name_instance(const char* name) const;
	int get_count() const;
	const HardpointInfo& get_info(int index) const;
	const HardpointInfo* get_info_by_name(const char* name) const;
	INSTANCE_INDEX get_instance(int index) const;
	const char* get_name(int index) const;

private:
	void count_hardpoints(INSTANCE_INDEX instance);
	static void count_hardpoints_callback(INSTANCE_INDEX instance, void* context);
	void fill_hardpoints(INSTANCE_INDEX instance);
	static void fill_hardpoints_callback(INSTANCE_INDEX instance, void* context);
	static void hardpoint_callback1(const char* name, void* context);
	static void hardpoint_callback2(const char* name, void* context);

	int count;
	char** names;							// one malloc'ed name per hardpoint
	HardpointInfo* infos;
	INSTANCE_INDEX* instances;						// -1 once expired
	INSTANCE_INDEX fillInstance;						// the part being filled in (-1 outside analyze_instance)
	ARCHETYPE_INDEX fillArchetype;						// its archetype (-1 outside analyze_instance)
	int fillIndex;							// the next hardpoint to fill in
};

#endif // HARDPOINTSUMMARY_H
