#pragma once

#ifndef ENGINE_H
#define ENGINE_H

#include <list>
#include <map>
#include <string>

#include "EngBase.h"
#include "EngineArchetype.h"
#include "EngineInstance.h"

/*
 * Engine.h
 *
 * The DACOM "Engine" component, implementing IEngine2 (and thus IEngine):
 * the database of archetypes and instances, and the container of the
 * components named in the [Engine] section of the DACOM profile.
 *
 * Archetypes and instances are known to the clients by the addresses of the
 * EngineArchetype / EngineInstance. The engine keeps no maps of them, only
 * the archetypes by the CRC of their names and the roots of the compound
 * instances; whatever a client passes as an index is used as it is.
 *
 * Ported from the shipped engbase.dll (dalibs Src/Engine/engine.cpp).
 * Against the Conquest engine names travel as PartNames, the instance tree
 * is intrusive, and velocities and rendering are gone.
 */

#define CLSID_Engine "Engine"

// One of the components aggregated into the engine, under the name the
// [Engine] section has for it.
template< typename I >
struct LoadedComponent
{
	std::string component_name;
	I *component;

	LoadedComponent( const char *_component_name, I *_component ) : component_name( _component_name ), component( _component )
	{
	}
};

typedef LoadedComponent< IDAComponent >		LoadedDacomComponent;
typedef std::list< LoadedDacomComponent >	LoadedDacomComponentList;
typedef LoadedComponent< IEngineComponent >	LoadedEngineComponent;
typedef std::list< LoadedEngineComponent >	LoadedEngineComponentList;

struct DACOM_NO_VTABLE Engine : public IEngine2
{
public:
	// Define table of interfaces accessible through QueryInterface()
	//
	BEGIN_DACOM_MAP_INBOUND(Engine)
	DACOM_INTERFACE_ENTRY2(IID_IEngine,IEngine)
	DACOM_INTERFACE_ENTRY2(IID_IEngine2,IEngine2)
	END_DACOM_MAP()

protected:	// Types

	typedef std::map< INSTANCE_INDEX, EngineInstance* > EngineRootInstanceMap;
	typedef std::map< U32, EngineArchetype* > EngineArchetypeNameMap;

protected:	// Data

	COMPTR<IComponentFactory> fileFactory;			// used in create_file_system() call

	EngineRootInstanceMap		engine_instance_roots;		// the roots that have children
	EngineArchetypeNameMap		engine_archetype_names;		// by the CRC of the name

	bool have_loaded_components;
	LoadedDacomComponentList	loaded_components;	// contains "inner" interface pointers for all
													// components aggregated into the engine
	LoadedEngineComponentList	engine_components;	// contains IEngineComponent interface pointers
													// for "true" engine components.

protected: // Interface

	EngineArchetype *get_archetype( ARCHETYPE_INDEX arch_index ) const;
	ARCHETYPE_INDEX get_arch_index( const PartName & arch_name ) const;

	bool create_compound_archetype_part( const char *part_dir, IFileSystem *root_filesys, HANDLE part_dir_srch_in_root_filesys, IFileSystem *parts_filesys, EngineArchetype::EngineArchetypePart *out_part );
	bool create_compound_archetype( ARCHETYPE_INDEX arch_index, IFileSystem *root_filesys, IFileSystem *parts_filesys );
	INSTANCE_INDEX	create_compound_instance( ARCHETYPE_INDEX arch_index, IEngineInstance * userInstance);

	EngineInstance *get_instance( INSTANCE_INDEX inst_index ) const;
	void destroy_instance_tree( EngineInstance *instance );
	void update_joints_above( EngineInstance *instance );
	void update_joints_below( EngineInstance *root_instance );
	void update_instance( EngineInstance *instance, EngineFlags en_f_flags, SINGLE dt );

public:	// Interface

	// Local publics
	//
	Engine( void );
	virtual ~Engine( void );
	GENRESULT init( DACOMDESC *info );

	DA_HEAP_DEFINE_NEW_OPERATOR(Engine)

	// IEngine methods
	DEFMETHOD(load_engine_components)( struct IDAComponent *system ) override;
	DEFMETHOD_(int, enumerate_engine_components)( EngineComponentCallback callback ) override;
	DEFMETHOD_(void, update)( SINGLE dt ) override;
	DEFMETHOD_(void, set_search_path)( const char *path ) override;
	DEFMETHOD_(U32, get_search_path)( char *out_path, U32 max_path_len ) const override;
	DEFMETHOD_(void, set_search_path2)( struct IComponentFactory * fileFactory ) override;
	DEFMETHOD_(void, get_search_path2)( struct IComponentFactory **fileFactory ) const override;
	DEFMETHOD(create_file_system)( const char *filename, IFileSystem **out_filesystem, IComponentFactory *filesystem_factory ) override;

	DEFMETHOD_(ARCHETYPE_INDEX, allocate_archetype)( const PartName & arch_name ) override;
	DEFMETHOD_(ARCHETYPE_INDEX, create_archetype)( const PartName & arch_name, IFileSystem *filesys ) override;
	DEFMETHOD_(ARCHETYPE_INDEX, duplicate_archetype)( ARCHETYPE_INDEX arch_index, const PartName & new_arch_name ) override;
	DEFMETHOD_(void, hold_archetype)( ARCHETYPE_INDEX arch_index ) override;
	DEFMETHOD_(void, release_archetype)( ARCHETYPE_INDEX arch_index ) override;
	DEFMETHOD_(PartName, get_archetype_name)( ARCHETYPE_INDEX arch_index ) const override;
	DEFMETHOD_(ARCHETYPE_INDEX, get_archetype_by_name)( const PartName & arch_name ) override;
	DEFMETHOD(query_archetype_interface)( ARCHETYPE_INDEX arch_index, const char *iid, IDAComponent **out_iif ) override;
	DEFMETHOD_(BOOL32, is_archetype_compound)( ARCHETYPE_INDEX arch_index ) const override;
	DEFMETHOD(enumerate_archetype_joints)( ARCHETYPE_INDEX arch_index, EngineArchetypeCallback callback, void *user_data ) const override;
	DEFMETHOD(enumerate_archetype_parts)( ARCHETYPE_INDEX arch_index, EngineArchetypeCallback callback, void *user_data ) const override;

	DEFMETHOD_(INSTANCE_INDEX, create_instance)( const PartName & arch_name, IFileSystem *filesys, IEngineInstance *UserInstance ) override;
	DEFMETHOD_(INSTANCE_INDEX, create_instance2)( ARCHETYPE_INDEX arch_index, IEngineInstance *UserInstance ) override;
	DEFMETHOD_(void, destroy_instance)( INSTANCE_INDEX inst_index ) override;
	DEFMETHOD_(ARCHETYPE_INDEX, get_instance_archetype)( INSTANCE_INDEX inst_index ) override;
	DEFMETHOD_(PartName, get_instance_part_name)( INSTANCE_INDEX inst_index ) const override;
	DEFMETHOD_(void, update_instance)( INSTANCE_INDEX inst_index, EngineFlags en_f_flags, SINGLE dt ) override;
	DEFMETHOD_(void, set_instance_handler)( INSTANCE_INDEX inst_index, IEngineInstance *newUserInstance ) override;
	DEFMETHOD_(void, get_instance_handler)( INSTANCE_INDEX inst_index, IEngineInstance **out_UserInstance ) override;
	DEFMETHOD(query_instance_interface)( INSTANCE_INDEX inst_index, const char *iid, IDAComponent **out_iif ) override;
	DEFMETHOD_(void, set_user_data)( INSTANCE_INDEX inst_index, intptr_t data ) override;
	DEFMETHOD_(intptr_t, get_user_data)( INSTANCE_INDEX inst_index ) const override;
	DEFMETHOD_(void, set_instance_bounding_sphere)( INSTANCE_INDEX inst_index, EngineFlags en_f_flags, const float radius, const Vector &center ) override;
	DEFMETHOD_(void, get_instance_bounding_sphere)( INSTANCE_INDEX inst_index, EngineFlags en_f_flags, float *radius, Vector *center ) const override;
	DEFMETHOD_(void, set_position)( INSTANCE_INDEX inst_index, const Vector &position ) override;
	DEFMETHOD_(const Vector &, get_position)( INSTANCE_INDEX inst_index ) const override;
	DEFMETHOD_(void, set_orientation)( INSTANCE_INDEX inst_index, const Matrix &orientation ) override;
	DEFMETHOD_(const Matrix &, get_orientation)( INSTANCE_INDEX inst_index ) const override;
	DEFMETHOD_(void, set_transform)( INSTANCE_INDEX inst_index, const Transform &transform ) override;
	DEFMETHOD_(const Transform &, get_transform)( INSTANCE_INDEX inst_index ) const override;
	DEFMETHOD_(void, set_velocity)( INSTANCE_INDEX inst_index, const Vector &vel ) override;
	DEFMETHOD_(const Vector &, get_velocity)( INSTANCE_INDEX inst_index ) const override;
	DEFMETHOD_(void, set_angular_velocity)( INSTANCE_INDEX inst_index, const Vector &ang ) override;
	DEFMETHOD_(const Vector &, get_angular_velocity)( INSTANCE_INDEX inst_index ) const override;
	DEFMETHOD_(void, set_instance_flags)( INSTANCE_INDEX inst_index, U32 flags ) override;
	DEFMETHOD_(U32, get_instance_flags)( INSTANCE_INDEX inst_index ) const override;

	DEFMETHOD_(BOOL32, create_joint)( INSTANCE_INDEX parent_inst_index, INSTANCE_INDEX child_inst_index, const JointInfo *joint_info ) override;
	DEFMETHOD_(BOOL32, destroy_joint)( INSTANCE_INDEX parent_inst_index, INSTANCE_INDEX child_inst_index ) override;
	DEFMETHOD_(const JointInfo *, get_joint_info)( INSTANCE_INDEX child_inst_index ) const override;
	DEFMETHOD_(BOOL32, set_joint_state)( INSTANCE_INDEX child_inst_index, IE_JOINTSTATETYPE state_type, const float *state_vector ) const override;
	DEFMETHOD_(BOOL32, get_joint_state)( INSTANCE_INDEX child_inst_index, IE_JOINTSTATETYPE state_type, float *out_state_vector ) const override;
	DEFMETHOD_(INSTANCE_INDEX, get_root_instance_next)( INSTANCE_INDEX prev_root_inst_index = INVALID_INSTANCE_INDEX ) const override;
	DEFMETHOD_(INSTANCE_INDEX, get_instance_parent)( INSTANCE_INDEX child_inst_index ) const override;
	DEFMETHOD_(INSTANCE_INDEX, get_instance_child_next)( INSTANCE_INDEX parent_inst_index, EngineFlags en_f_flags, INSTANCE_INDEX prev_child_inst_index = INVALID_INSTANCE_INDEX ) const override;
	DEFMETHOD_(INSTANCE_INDEX, get_instance_root)( INSTANCE_INDEX inst_index ) const override;

	// IEngine2 methods
	DEFMETHOD_(const C8*, get_archetype_part_name2)( ARCHETYPE_INDEX arch_index, ARCHETYPE_INDEX part_arch_index ) const override;
	DEFMETHOD_(S32, IEngine2_reserved)( U32, U32 ) const override;
};

// The component as it is created: an interface that the engine does not
// implement itself is looked for in the components it has aggregated.
struct EngineComponent : public DAComponent<Engine>
{
	DEFMETHOD(QueryInterface)( const C8 *interface_name, void **instance ) override;
};

#endif // ENGINE_H
