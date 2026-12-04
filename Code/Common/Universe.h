#pragma once

#ifndef UNIVERSE_H
#define UNIVERSE_H

#include <list>

#include <DACOM/DACOM.h>
#include <x86math/3dMath.h>

#include "Common.h"
#include "Geometry.h"
#include "ID_String.h"
#include "INI_Reader.h"
#include "TString.h"

/*
 * Universe.h
 *
 * The universe as Common.dll loads it from universe.ini: the star systems,
 * the zones in them and the bases. Systems, zones and bases are interfaces
 * Common.dll implements (its SYSTEM, ZONE and BASE). SphereCull and
 * FrustumCull are in Common.h.
 */

struct CacheString;
struct ISpatialPartition;

template <class T>
class weighted_vector;

namespace CmnAsteroid
{
	struct LootableZone;
}

// The shape of a zone ("shape" of a system file's [Zone]; the server hands it
// out through pub::Zone::GetShape).
enum ZoneShape : int
{
	ZS_NONE = 0,
	ZS_SPHERE = 1,
	ZS_ELLIPSOID = 2,
	ZS_BOX = 3,
	ZS_CYLINDER = 4,
	ZS_RING = 5,
	ZS_MESH = 6,
};

namespace Universe
{
	struct IZone;

	// A base: what universe.ini's [Base] section and the base's own file
	// give.
	struct DACOM_NO_VTABLE IBase
	{
		virtual unsigned int get_id() const = 0;
		virtual const char* get_nickname() const = 0;
		virtual unsigned int get_name() const = 0;					// a string resource ("strid_name")
		virtual const char* get_file() const = 0;					// relative to the data directory
		virtual unsigned int get_system() const = 0;
		virtual const char* get_base_run_by() const = 0;			// "BGCS_base_run_by"
		virtual unsigned int get_ship_sml_01() const = 0;			// "ship_sml_01" ...
		virtual unsigned int get_ship_sml_02() const = 0;
		virtual unsigned int get_ship_sml_03() const = 0;
		virtual unsigned int get_ship_mdm_01() const = 0;
		virtual unsigned int get_ship_mdm_02() const = 0;
		virtual unsigned int get_ship_mdm_03() const = 0;
		virtual unsigned int get_ship_lrg_01() const = 0;
		virtual unsigned int get_ship_lrg_02() const = 0;
		virtual unsigned int get_ship_lrg_03() const = 0;
		virtual unsigned int get_terrain_tiny() const = 0;			// "terrain_tiny" ...
		virtual unsigned int get_terrain_sml() const = 0;
		virtual unsigned int get_terrain_mdm() const = 0;
		virtual unsigned int get_terrain_lrg() const = 0;
		virtual unsigned int get_terrain_dyna_01() const = 0;
		virtual unsigned int get_terrain_dyna_02() const = 0;
		virtual bool is_autosave_forbidden() const = 0;				// "autosave_forbidden"
		virtual void set_system(unsigned int system) = 0;
		virtual unsigned int get_space_object() const = 0;			// the object of the system that is the base
		virtual unsigned char get_visit() const = 0;
		virtual void set_space_object(unsigned int object) = 0;
		virtual void set_visit(unsigned char visit) = 0;
	};

	// A star system. (Common.dll's SYSTEM is a CommReferrable as well: its
	// GetMsgIdPrefix overrides both bases' slot.)
	struct DACOM_NO_VTABLE ISystem
	{
		// A zone as the system file has it: where its section starts in the
		// file, and the zone.
		struct Zone
		{
			INI_Reader::State state;
			const IZone* zone;
		};

		// An object of the system file.
		struct Object
		{
			TString<64> nickname;
			Vector position;
			unsigned int archID;
			unsigned int idsName;
			unsigned int idsInfo;
			TString<32> reputation;
			unsigned int dockWith;
			unsigned int gotoSystem;
			unsigned int baseID;				// the base the object is ("base")
			TString<64> nextRing;				// "next_ring"
			TString<64> prevRing;				// "prev_ring"
			unsigned char visit;				// "visit" (1 for a star)
		};

		// A connection to another system (a jump gate or hole).
		struct Connection
		{
			unsigned int object;				// the system the connection leads to
			ID_String destination;
			unsigned int gate;					// the jump gate or hole (as shipped, destination holds it as well)
			Vector position;
			unsigned char visit;				// the object's "visit"
			int type;							// 1, 2
		};

		virtual unsigned int get_id() const = 0;
		virtual const TString<64>& GetMsgIdPrefix() const = 0;
		virtual const char* get_nickname() const = 0;
		virtual unsigned int get_name() const = 0;					// a string resource
		virtual unsigned int get_ids_info() const = 0;				// "ids_info"
		virtual const char* get_file() const = 0;					// relative to the universe directory
		virtual const std::list<Zone>* get_zones() const = 0;

		// The spatial partition of the system's zones (made on the first
		// call): its entries are the zones (IZone*, as IObjRW*).
		virtual ISpatialPartition* get_zone_tree() const = 0;

		// The properties of the zones a sphere touches: those of the
		// smallest zone with a density flag (0x7FC0), or-ed with all the
		// others'.
		virtual unsigned long get_zone_properties(const Geometry::Sphere& sphere) const = 0;
		virtual unsigned long get_nested_properties(const Geometry::Sphere& sphere) const = 0;

		// The smallest zone that holds a point: of all zones, of those that
		// change a ship's flight (IZone::changes_flight), of those with one
		// of the property flags.
		virtual const IZone* find_zone(const Vector& position) const = 0;
		virtual const IZone* find_flight_zone(const Vector& position) const = 0;
		virtual const IZone* find_zone_with_properties(const Vector& position, unsigned long properties) const = 0;

		virtual int get_connection_count() const = 0;
		virtual bool get_connection(int index, Connection& connection) const = 0;	// (As shipped: returns false, also when it copied the connection.)
		virtual unsigned int get_object_count() const = 0;
		virtual bool get_object(int index, Object& object) const = 0;
		virtual const Vector& get_position() const = 0;				// universe.ini "pos": the square of the nav map's grid
		virtual unsigned char get_visit() const = 0;				// "visit"
		virtual void set_visit(unsigned char visit) = 0;
		virtual float get_nav_map_scale() const = 0;
		virtual unsigned int get_music() const = 0;					// the [Music] section's "space"
	};

	// How deep a point is inside a zone (1 at the centre; 0 outside).
	struct DACOM_NO_VTABLE IZoneImmersion
	{
		virtual float get_immersion(const Vector& position) const = 0;
	};

	// A zone of a star system.
	struct DACOM_NO_VTABLE IZone : public IZoneImmersion
	{
		virtual unsigned int get_id() const = 0;
		virtual unsigned int get_system() const = 0;
		virtual const Transform& get_transform() const = 0;
		virtual const Vector& get_position() const = 0;
		virtual const Matrix& get_orientation() const = 0;
		virtual ZoneShape get_shape() const = 0;
		virtual unsigned long get_properties() const = 0;
		virtual bool has_fog() const = 0;							// one of the property flags 0x8000 / 0x10000 is set
		virtual const Vector& get_fog_color() const = 0;			// "property_fog_color"
		virtual Vector get_size() const = 0;
		virtual ARCHETYPE_INDEX get_mesh() const = 0;							// the "mesh" archetype
		virtual float get_radius() const = 0;
		virtual bool in_zone(const Vector& position, float radius) const = 0;
		virtual bool in_zone_xz(const Vector& position, float radius) const = 0;	// in_zone in the x / z plane
		virtual float get_distance(const Vector& position) const = 0;
		virtual float get_edge_distance(const Vector& direction) const = 0;	// along a unit direction from the centre
		virtual Vector get_edge_point(const Vector& position) const = 0;	// the point of the edge towards the position
		virtual float classify_point(const Vector& position) const = 0;
		virtual bool intersect(const Vector& from, const Vector& to, Vector& intersection) const = 0;
		virtual float get_edge_fraction() const = 0;
		virtual bool changes_flight() const = 0;					// the zone changes a ship's flight (drag, interference, damage)
		virtual float get_drag_modifier() const = 0;				// "drag_modifier"
		virtual float get_damage() const = 0;						// per second, to a ship inside
		virtual float get_interference() const = 0;					// "interference"
		virtual unsigned int get_faction_count() const = 0;			// the number of "faction" entries
		virtual bool get_faction(int index, unsigned int& faction, float& weight) const = 0;	// one of them
		virtual const weighted_vector<unsigned int>* get_population() const = 0;
		virtual bool has_path_label() const = 0;					// "path_label"
		virtual ID_String get_music() const = 0;					// "music"
		virtual bool get_spacedust(CacheString& spacedust, int& max_particles) const = 0;	// "spacedust", "spacedust_maxparticles"
		virtual const CmnAsteroid::LootableZone* get_lootable() const = 0;
		virtual unsigned char get_visit() const = 0;				// "visit"
		virtual unsigned int get_name() const = 0;					// a string resource
		virtual unsigned int get_ids_info() const = 0;				// "ids_info"
		virtual void set_lootable(CmnAsteroid::LootableZone* loot) = 0;	// takes the object over
		virtual void set_visit(int visit) = 0;						// stores visit | 0x20
	};

	COMMON_DEC bool Startup(const char* file_name);
	COMMON_DEC void Shutdown();

	// The path of a file of the universe.
	COMMON_DEC void get_filename(char* path, const char* file_name);

	COMMON_DEC unsigned int num_systems();
	COMMON_DEC const ISystem* get_system(unsigned int id);
	COMMON_DEC unsigned int get_system_id(const char* nickname);
	COMMON_DEC ISystem* GetFirstSystem();
	COMMON_DEC ISystem* GetNextSystem();

	COMMON_DEC unsigned int num_bases();
	COMMON_DEC IBase* get_base(unsigned int id);
	COMMON_DEC unsigned int get_base_id(const char* nickname);
	COMMON_DEC IBase* GetFirstBase();
	COMMON_DEC IBase* GetNextBase();

	// The system a jump gate or hole leads to.
	COMMON_DEC unsigned int get_gate_system(unsigned int gate);

	COMMON_DEC const IZone* get_zone(unsigned int id);
	COMMON_DEC const IZone* get_zone(unsigned int system, const char* nickname);
	COMMON_DEC IZone* get_non_const_zone(unsigned int system, unsigned int id);
	COMMON_DEC IZone* get_non_const_zone(unsigned int system, const char* nickname);

	// The zones of a system, one after the other.
	COMMON_DEC const IZone* first_zone(unsigned int system);
	COMMON_DEC const IZone* next_zone(const IZone* zone);
}

#endif // UNIVERSE_H
