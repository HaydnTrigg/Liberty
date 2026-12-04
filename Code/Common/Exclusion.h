#pragma once

#ifndef EXCLUSION_H
#define EXCLUSION_H

#include <vector>

#include <x86math/3dMath.h>

#include "Common.h"
#include "ID_String.h"

/*
 * Exclusion.h
 *
 * The exclusion zones of asteroid fields and nebulae: zones inside a field's
 * zone where no asteroids, dust or billboards are made (asteroids), or where
 * the fog ends (nebulae). A manager keeps the zones of one field or nebula,
 * sorted by their distance from the camera.
 */

namespace Universe
{
	struct IZone;
}

namespace Exclusion
{
	// What is_excluded is asked about (the enumerators are not known).
	enum ExcludeObjectType : int
	{
	};

	struct COMMON_DEC AsteroidExclusionZone
	{
		AsteroidExclusionZone();
		~AsteroidExclusionZone();

		const Universe::IZone* get_zone();
		bool set_zone(const Universe::IZone* zone, const Universe::IZone* field_zone);
		void update_dist(const Vector& position);

		const Universe::IZone* zone;
		float distance;						// 1e7 until update_dist
		bool excludeBillboards;				// exclude_billboards
		bool excludeDynamicAsteroids;		// exclude_dynamic_asteroids
		float emptyCubeFrequency;			// empty_cube_frequency (-1: the field's)
		float billboardCount;				// billboard_count (-1: none given)
	};

	class ExclusionZoneMgr
	{
	public:
		virtual void push_back(const Universe::IZone* zone, const Universe::IZone* field_zone) = 0;
		virtual bool is_excluded(const Vector& position, ExcludeObjectType type, void* data) = 0;
		virtual void sort(void* data) = 0;
	};

	class COMMON_DEC AsteroidExclusionZoneMgr final : public ExclusionZoneMgr
	{
	public:
		AsteroidExclusionZoneMgr();
		~AsteroidExclusionZoneMgr();

		AsteroidExclusionZone* back();
		int get_max_billboard_count();
		virtual bool is_excluded(const Vector& position, ExcludeObjectType type, void* data);
		void normalize_billboard_density(int total);
		virtual void push_back(const Universe::IZone* zone, const Universe::IZone* field_zone);

		void set_max_cliasteroid_exclusion_distance(float distance)
		{
			maxCliAsteroidDistanceSquared = distance * distance;
		}

		void set_max_dynamicasteroid_exclusion_distance(float distance)
		{
			maxDynamicAsteroidDistanceSquared = distance * distance;
		}

		virtual void sort(void* data);

	private:
		bool is_billboard_excluded(const Vector& position, float* count);
		bool is_cliasteroid_excluded(const Vector& position, float* density);
		bool is_cmnasteroid_excluded(const Vector& position, float* density);
		bool is_dynamic_asteroid_excluded(const Vector& position);

	public:
		std::vector<AsteroidExclusionZone*> zones;
		float maxCliAsteroidDistanceSquared;		// 2000^2
		float maxDynamicAsteroidDistanceSquared;	// 500^2
	};

	struct COMMON_DEC NebulaExclusionZone
	{
		NebulaExclusionZone();
		~NebulaExclusionZone();

		float get_fog_far();
		const Universe::IZone* get_zone();

		ID_String get_zone_shell_name()
		{
			return zoneShellName;
		}

		void set_fog_far(float fog_far);
		bool set_zone(const Universe::IZone* zone, const Universe::IZone* nebula_zone);
		void set_zone_shell_name(const char* name);
		void update_dist(const Vector& position);

		const Universe::IZone* zone;
		float distance;						// 1e7 until update_dist
		float fogFar;						// -1
		ID_String zoneShellName;
	};

	class COMMON_DEC NebulaExclusionZoneMgr final : public ExclusionZoneMgr
	{
	public:
		NebulaExclusionZoneMgr();
		~NebulaExclusionZoneMgr();

		NebulaExclusionZone* back();
		virtual bool is_excluded(const Vector& position, ExcludeObjectType type, void* data);
		bool is_in_exclusion_zone(const Vector& position, NebulaExclusionZone** found, float* immersion, bool check_distance);
		virtual void push_back(const Universe::IZone* zone, const Universe::IZone* nebula_zone);

		void set_max_distance(float distance)
		{
			maxDistanceSquared = distance * distance;
		}

		virtual void sort(void* data);

		std::vector<NebulaExclusionZone*> zones;
		float maxDistanceSquared;			// (not set by the constructor)
	};
}

#endif // EXCLUSION_H
