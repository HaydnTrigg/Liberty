#include "EngBase.h"

#include <ReadFile/FileSys_Utility.h>	// read_type

#include "HardPoint.h"
#include "PersistHardpoint.h"

/*
 * HardPoint.cpp
 *
 * The Hardpoint component. See HardPoint.h.
 */

HardPointComponent::HardPointComponent( void )
{
}

//

HardPointComponent::~HardPointComponent (void)
{
	for( const HardpointArchetypeMap::value_type & arch : archetypes ) {
		GENERAL_NOTICE( TEMPSTR( "Hardpoint: dtor: Archetype %d has dangling hardpoints\n", arch.first ) ) ;
	}

	engine = NULL;
}

//

GENRESULT HardPointComponent::init( SYSCONSUMERDESC *desc )
{
	unused( desc );
	return GR_OK;
}

//

GENRESULT HardPointComponent::Initialize (void)
{
	if( static_cast<IEngineComponent*>( this )->QueryInterface( IID_IEngine, (void**) &engine ) != GR_OK ) {
		GENERAL_ERROR( "HardPoint: Initialize: unable to acquire IID_IEngine, cannot continue" );
		return GR_GENERIC;
	}

	engine->Release();		// the engine is our outer component: no reference kept

	return GR_OK;
}

//

BOOL32 HardPointComponent::create_archetype( ARCHETYPE_INDEX arch_index, IFileSystem* fs )
{
	HardpointArchetypeMap::iterator arch = archetypes.end();
	WIN32_FIND_DATA dir_find, hp_find;
	HANDLE hDir, hHP;

	if( !fs->SetCurrentDirectory (HP_ROOT_NAME) ) {
		return FALSE;
	}

	if( (hDir = fs->FindFirstFile( "*", &dir_find )) == INVALID_HANDLE_VALUE ) {
		return FALSE;
	}

	do	// directory search loop: one directory per type of hardpoint
	{
		if( !fs->SetCurrentDirectory( dir_find.cFileName ) ) {

			// old style

			GENERAL_WARNING( TEMPSTR( "Hardpoint: create_archetype: '%s' has old hardpoint layout. If you see this message, mail pbleisch\n", dir_find.cFileName ) );

			continue;
		}

		// new style directory layout: one directory per hardpoint

		if( (hHP = fs->FindFirstFile( "*.*", &hp_find )) != INVALID_HANDLE_VALUE ) {

			do {
				if( fs->SetCurrentDirectory( hp_find.cFileName ) ) {

					if( arch == archetypes.end() ) {
						arch = archetypes.insert( HardpointArchetypeMap::value_type( arch_index, HardpointArchetype() ) ).first;
					}

					PartName name( hp_find.cFileName );

					arch->second.emplace_back( name );

					HardpointInfo & info = arch->second.back().info;

					info.type = jointtypename_to_jointtype( dir_find.cFileName );

					switch( info.type ) {
					case JT_REVOLUTE:
					case JT_PRISMATIC:
						read_type( fs, "Axis", &info.axis );
						read_type( fs, "Min", &info.min0 );
						read_type( fs, "Max", &info.max0 );
						// note the LACK of a break;
					case JT_FIXED:
						read_type( fs, "Position", &info.point );
						read_type( fs, "Orientation", &info.orientation );
						break;
					default:
						GENERAL_WARNING( "Hardpoint: unknown hardpoint type, probably random garbage" );
					}

					fs->SetCurrentDirectory( ".." );
				}
			}
			while( fs->FindNextFile( hHP, &hp_find ) ) ;

			fs->FindClose( hHP );
		}

		fs->SetCurrentDirectory( ".." );
	}
	while( fs->FindNextFile( hDir, &dir_find) );

	fs->FindClose( hDir );
	fs->SetCurrentDirectory ("..");

	return arch != archetypes.end();
}

//

bool HardPointComponent::retrieve_hardpoint_info( ARCHETYPE_INDEX arch_index, const PartName & name, HardpointInfo& out ) const
{
	HardpointArchetypeMap::const_iterator arch = archetypes.find( arch_index );

	if( arch == archetypes.end() ) {
		return false;
	}

	for( const Hardpoint & hpt : arch->second ) {
		if( hpt.crc == name.crc ) {
			out = hpt.info;
			return true;
		}
	}

	return false;
}

//

bool HardPointComponent::set_hardpoint_info( ARCHETYPE_INDEX arch_index, const PartName & name, const HardpointInfo& hp )
{
	HardpointArchetypeMap::iterator arch = archetypes.find( arch_index );

	if( arch == archetypes.end() ) {
		// insert new archetype
		arch = archetypes.insert( HardpointArchetypeMap::value_type( arch_index, HardpointArchetype() ) ).first;
	}

	for( Hardpoint & hpt : arch->second ) {
		if( hpt.crc == name.crc ) {
			hpt.info = hp;
			return true;
		}
	}

	arch->second.emplace_back( name, hp );

	return true;
}

//

void HardPointComponent::enumerate_hardpoints( HARDPOINT_ENUM_CALLBACK cbfn, ARCHETYPE_INDEX arch_index, void *misc ) const
{
	HardpointArchetypeMap::const_iterator arch = archetypes.find( arch_index );

	if( arch == archetypes.end() ) {
		return ;
	}

	for( const Hardpoint & hpt : arch->second ) {
		cbfn( hpt.label, misc );
	}
}

//

int HardPointComponent::connect( INSTANCE_INDEX parent_inst_index, const PartName & parent_hp_name, INSTANCE_INDEX child_inst_index, const PartName & child_hp_name )
{
	int ret_code = 0;
	ARCHETYPE_INDEX parent_arch_index = INVALID_ARCHETYPE_INDEX;
	ARCHETYPE_INDEX child_arch_index = INVALID_ARCHETYPE_INDEX;
	HardpointInfo parent_hp_info, child_hp_info;
	JointInfo ji;

	if( ((parent_arch_index = engine->get_instance_archetype( parent_inst_index )) == INVALID_ARCHETYPE_INDEX) ||
		!retrieve_hardpoint_info( parent_arch_index, parent_hp_name, parent_hp_info ) ) {
		ret_code = 1;
	}
	else if( ((child_arch_index = engine->get_instance_archetype( child_inst_index )) == INVALID_ARCHETYPE_INDEX) ||
		!retrieve_hardpoint_info( child_arch_index, child_hp_name, child_hp_info ) ) {
		ret_code = 2;
	}
	else {

		ret_code = 3;

		// What the joint does not use of its JointInfo is left as it is.
		//
		switch( ji.type = child_hp_info.type ) {

		case JT_FIXED:
			{
				// BBALDWIN - The desired behavior in connecting 2 hardpoints to form a FIXED joint
				// is to make the hardpoint positions & orientations coincide. This causes connections
				// to behave identically regardless OF which object is the parent and which is the child.
				//
				//      R_child * R_child_hp = R_parent * R_parent_hp
				//
				//  ==> R_child = R_parent * R_parent_hp * R_child_hp.get_transpose()
				//
				//  ==> R_child = R_parent * R_rel
				//
				//  where R_rel = R_parent_hp * R_child_hp.get_transpose().
				//
				Matrix R_rel( parent_hp_info.orientation * child_hp_info.orientation.get_transpose());

				ji.child_point = parent_hp_info.point - R_rel * child_hp_info.point;
				ji.rel_orientation = R_rel;
			}
			break;

		case JT_REVOLUTE:
		case JT_PRISMATIC:
			{
				ji.parent_point = parent_hp_info.point;
				ji.child_point = child_hp_info.point;
				ji.rel_orientation = parent_hp_info.orientation * child_hp_info.orientation;
				ji.axis = ji.rel_orientation * child_hp_info.axis;
				ji.min0 = child_hp_info.min0;
				ji.max0 = child_hp_info.max0;
			}
			break;

		default:
			break;

		} // end switch( joint.type )

		if( engine->create_joint( parent_inst_index, child_inst_index, &ji ) ) {
			ret_code = 0;
		}
	}

	// get_instance_archetype() holds the archetype
	engine->release_archetype( child_arch_index );
	engine->release_archetype( parent_arch_index );

	return ret_code;
}

//

const char* HardPointComponent::get_hardpoint_name( ARCHETYPE_INDEX arch_index, const U32 & crc ) const
{
	HardpointArchetypeMap::const_iterator arch = archetypes.find( arch_index );

	if( arch == archetypes.end() ) {
		return NULL;
	}

	for( const Hardpoint & hpt : arch->second ) {
		if( hpt.crc == crc ) {
			return hpt.label;
		}
	}

	return NULL;
}

//

void HardPointComponent::destroy_archetype( ARCHETYPE_INDEX arch_index )
{
	archetypes.erase( arch_index );
}

//

void HardPointComponent::duplicate_archetype( ARCHETYPE_INDEX new_arch_index, ARCHETYPE_INDEX old_arch_index )
{
	HardpointArchetypeMap::const_iterator old_arch = archetypes.find( old_arch_index );

	if( old_arch == archetypes.end() ) {
		return ;
	}

	// (an archetype that has hardpoints already keeps them)
	archetypes.insert( HardpointArchetypeMap::value_type( new_arch_index, old_arch->second ) );
}

//

GENRESULT HardPointComponent::query_archetype_interface( ARCHETYPE_INDEX, const char *, IDAComponent ** )
{
	return GR_GENERIC;
}

//

BOOL32 HardPointComponent::create_instance( INSTANCE_INDEX, ARCHETYPE_INDEX )
{
	return FALSE;
}

//

void HardPointComponent::destroy_instance( INSTANCE_INDEX )
{
}

//

void HardPointComponent::update_instance( INSTANCE_INDEX , SINGLE )
{
}

//

GENRESULT HardPointComponent::query_instance_interface( INSTANCE_INDEX, const char *, IDAComponent ** )
{
	return GR_GENERIC;
}

//

void HardPointComponent::update( SINGLE )
{
}

//

// The directories of the hardpoints are named after their types.
//
JointType HardPointComponent::jointtypename_to_jointtype( const char *jointtypename )
{
	if( strcmp( jointtypename, HP_FIXED_NAME ) == 0 ) {
		return JT_FIXED;
	}
	else if( strcmp( jointtypename, HP_REVOLUTE_NAME ) == 0 ) {
		return JT_REVOLUTE;
	}
	else if( strcmp( jointtypename, HP_PRISMATIC_NAME ) == 0 ) {
		return JT_PRISMATIC;
	}

	GENERAL_WARNING( "HardPoint: unknown joint type, returning JT_FIXED" );

	return JT_FIXED;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_hardpointFactory = nullptr;

extern "C"
{
	/*
	 * Registers the Hardpoint component factory with the component manager.
	 */
	void Register_Hardpoint()
	{
		g_hardpointFactory = RegisterComponentFactory<DAComponentAggregate<HardPointComponent>, SYSCONSUMERDESC>(DACOM_LIBRARY_NAME, CLSID_Hardpoint, DACOM_NORMAL_PRIORITY);
	}

	/*
	 * Unregisters the Hardpoint component factory.
	 */
	void Shutdown_Hardpoint()
	{
		if (g_hardpointFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_hardpointFactory, CLSID_Hardpoint);
			g_hardpointFactory = nullptr;
		}
	}
}
