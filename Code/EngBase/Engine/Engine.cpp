#include "EngBase.h"

#include <ReadFile/FileSys_Utility.h>	// read_string
#include <ReadFile/SearchPath.h>		// ISearchPath

#include "Engine.h"
#include "LocalEngineInstance.h"
#include "PersistCompound.h"

/*
 * Engine.cpp
 *
 * The Engine component. See Engine.h.
 */

static const Transform IdentityTransform;
static const Vector &  ZeroVector = IdentityTransform.translation;
static const Matrix &	IdentityMatrix = IdentityTransform;

FreeList LocalEngineInstance::free_list( sizeof(LocalEngineInstance) );

//

Engine::Engine( void )
{
	have_loaded_components = false;
}

//

Engine::~Engine (void)
{
	EngineArchetype::free_list.purge();
	EngineInstance::free_list.purge();
	LocalEngineInstance::free_list.purge();

	fileFactory = NULL;

	engine_instance_roots.clear();
	engine_archetype_names.clear();

	// unload engine components

	for( LoadedDacomComponent & loaded : loaded_components ) {
		loaded.component->Release();
	}

	loaded_components.clear();
	engine_components.clear();
	have_loaded_components = false;
}

//

GENRESULT Engine::init( DACOMDESC *info )
{
	unused( info );
	return GR_OK;
}

//

inline EngineArchetype *Engine::get_archetype( ARCHETYPE_INDEX arch_index ) const
{
	if( arch_index == INVALID_ARCHETYPE_INDEX ) {
		return NULL;
	}

	return (EngineArchetype*) arch_index;
}

//

ARCHETYPE_INDEX Engine::get_arch_index( const PartName & arch_name ) const
{
	if( arch_name.crc == 0 ) {
		return INVALID_ARCHETYPE_INDEX ;
	}

	EngineArchetypeNameMap::const_iterator ea;

	if( (ea = engine_archetype_names.find( arch_name.crc )) == engine_archetype_names.end() ) {
		return INVALID_ARCHETYPE_INDEX;
	}

	return ea->second->get_index();
}

//

inline EngineInstance *Engine::get_instance( INSTANCE_INDEX inst_index ) const
{
	if( inst_index == INVALID_INSTANCE_INDEX ) {
		return NULL;
	}

	return (EngineInstance*) inst_index;
}

//

GENRESULT Engine::load_engine_components( struct IDAComponent *system )
{
	if( have_loaded_components ) {
		return GR_OK;
	}

	if( system == NULL ) {
		GENERAL_NOTICE( "Engine: load_engine_components: system parameter is NULL, continuing with complete faith in the client...\n" );
	}

	ICOManager *dacom = DACOM_Acquire ();
	COMPTR<IProfileParser> parser;
	HANDLE hSection;
	char buffer[256];
	int line=0;

	if( dacom->QueryInterface( IID_IProfileParser, parser ) != GR_OK ) {
		GENERAL_ERROR( "Engine: load_engine_components: unable to acquire IID_IProfileParser\n" );
		return GR_GENERIC;
	}

	if( (hSection = parser->CreateSection( "Engine" )) == 0 ) {
		have_loaded_components = true;
		return GR_OK;
	}

	// Every line of the section is "component [= description]"; a ';' starts
	// a comment.
	//
	while( parser->ReadProfileLine( hSection, line++, buffer, sizeof(buffer) ) != 0 ) {

		char* ptr = NULL;
		char* ptr2 = NULL;
		bool eq_seen = false;

		char* tok = strtok( buffer, " \t" );

		while( tok != NULL ) {
			if( *tok != ';' ) {
				if( !ptr ) {
					ptr = tok;
				}
				else if( eq_seen ) {
					ptr2 = tok;
				}
				else if( *tok == '=' ) {
					eq_seen = true;
				}
			}
			else {
				break;
			}

			tok = strtok( NULL, " \t" );
		}

		if( ptr == NULL ) {
			continue;
		}

		IDAComponent *inner = NULL;		//stash
		IDAComponent *discard = NULL;
		SYSCONSUMERDESC info;
		const char *response = "";

		info.system = system;
		info.interface_name = ptr;
		info.outer = static_cast<IEngine*>( this );
		info.inner = &inner;
		info.description = ptr2;

		if( dacom->CreateInstance( &info, (void **)&discard ) == GR_OK ) {
			response = "[OK]";
			loaded_components.push_back( LoadedDacomComponent( info.interface_name, inner ) );
		}
		else {
			response = "[FAILED]";
		}

		GENERAL_NOTICE( TEMPSTR( "ENGINE::load_engine_components: aggregation of '%s' [%s] returned %s\n",
					   info.interface_name,
					   info.description ? info.description : "",
					   response ) );

	} // end while( ReadLine() )

	IAggregateComponent *agg = NULL;
	IEngineComponent *engcomp = NULL;
	LoadedDacomComponentList::iterator nec, nen;

	// Initialize the aggregated components
	//
	// As shipped: a component that fails is dropped from the list without
	// being released, and the ones in front of it are initialized again.
	//
	nec = loaded_components.begin();
	nen = loaded_components.end();

	while( nec != nen ) {

		if( agg ) {
			agg->Release();
			agg = NULL;
		}

		if( (*nec).component->QueryInterface( IID_IAggregateComponent, (void**) &agg ) != GR_OK ||
			agg->Initialize() != GR_OK ) {

			GENERAL_WARNING( TEMPSTR( "ENGINE::load_engine_components: initialization of '%s' failed, removing from aggregate\n", (*nec).component_name.c_str() ) ) ;

			loaded_components.erase( nec );

			// start the traversal over
			nec = loaded_components.begin();
			nen = loaded_components.end();
		}
		else {
			nec++;
		}
	}

	if( agg ) {
		agg->Release();
		agg = NULL;
	}

	// Build engine components list from aggregated components list
	//
	for( LoadedDacomComponent & loaded : loaded_components ) {

		if( loaded.component->QueryInterface( IID_IEngineComponent, (void**)&engcomp ) == GR_OK ) {
			engcomp->Release();
			engine_components.push_back( LoadedEngineComponent( loaded.component_name.c_str(), engcomp ) );
		}
	}

	have_loaded_components = true;

	return GR_OK;
}

//

int Engine::enumerate_engine_components( EngineComponentCallback callback )
{
	if( callback != NULL ) {
		for( LoadedEngineComponent & ec : engine_components ) {
			if( false == callback( ec.component_name.c_str(), ec.component ) )
			{
				break;
			}
		}
	}
	return (int) engine_components.size();
}

//

void Engine::set_search_path( const char *_path )
{
	SEARCHPATHDESC sdesc;
	COMPTR<ISearchPath> searchPath;
	if( _path == NULL ) {
		GENERAL_WARNING( "Engine: set_search_path: path is NULL" );
		return;
	}

	if( DACOM_Acquire()->CreateInstance( &sdesc, searchPath ) != GR_OK ) {
		GENERAL_WARNING( "Engine: set_search_path: unable to create search path" );
		return;
	}

	searchPath->SetPath( _path );

	fileFactory = searchPath;
}

//

void Engine::set_search_path2( struct IComponentFactory *_fileFactory )
{
	fileFactory = _fileFactory;
}

//

U32 Engine::get_search_path( char *out_path, U32 path_max_len ) const
{
	COMPTR<ISearchPath> searchPath;

	if( fileFactory == 0 || fileFactory->QueryInterface( IID_ISearchPath, searchPath ) != GR_OK ) {
		// (the shipped code writes the terminator even when out_path is NULL)
		if( out_path ) {
			*out_path = 0;
		}
		return 0;
	}

	return searchPath->GetPath( out_path, path_max_len );
}

//

void Engine::get_search_path2( struct IComponentFactory **_fileFactory ) const
{
	if( (*_fileFactory = fileFactory) == NULL ) {
		*_fileFactory = DACOM_Acquire();
	}

	(*_fileFactory)->AddRef();
}

//

GENRESULT Engine::create_file_system( const char *filename, IFileSystem **out_filesys, IComponentFactory *filesys_factory )
{
	if( filename == NULL || out_filesys == NULL ) {
		return GR_INVALID_PARMS;
	}

	DAFILEDESC desc( filename );

	if( filesys_factory == NULL ) {
		// check to see if user has given us an explicit path
		//
		if( filename[1] == ':' || (filename[0] == '\\' && filename[1] == '\\') ) {
			filesys_factory = DACOM_Acquire();
		}
		else if( (filesys_factory = fileFactory) == NULL ) {
			filesys_factory = fileFactory = DACOM_Acquire();
		}
	}

	return filesys_factory->CreateInstance( &desc, (void**)out_filesys );
}

//

ARCHETYPE_INDEX Engine::allocate_archetype( const PartName & arch_name )
{
	char buf[MAX_PATH];
	PartName name( NULL );

	if( arch_name.crc ) {
		name = arch_name;
	}
	else {
		// Allocate an anonymous archetype name.
		//
		// Start with a counter tacked on the end of a string.
		// Then search and make sure no one is using that archetype name already
		//
		static int anonymous_name_counter = 0;

		do {
			sprintf( buf, "anonymous-%d", anonymous_name_counter++ );		// get a unique name
		} while( get_arch_index( PartName( buf ) ) != INVALID_ARCHETYPE_INDEX );

		name = PartName( buf );
	}

	EngineArchetype *archetype = new EngineArchetype( name );

	// As shipped: a name that is taken already keeps its archetype; the new
	// one is only known by its index.
	engine_archetype_names.insert( EngineArchetypeNameMap::value_type( name.crc, archetype ) );

	hold_archetype( archetype->get_index() );

	return archetype->get_index();
}

//

// One part of a compound archetype: the directory 'part_dir' of the compound
// has the name of the part and the name of the file it is made from.
//
bool Engine::create_compound_archetype_part( const char *part_dir, IFileSystem *root_filesys, HANDLE part_dir_srch_in_root_filesys, IFileSystem *parts_filesys, EngineArchetype::EngineArchetypePart *out_part )
{
	char file_name[PARTFILENAME_MAX];
	COMPTR<IFileSystem> part_file;
	ARCHETYPE_INDEX new_arch_index;
	bool have_names = false;

	{
		COMPTR<IFileSystem> part_names_fs;
		DAFILEDESC part_names_desc (part_dir);
		part_names_desc.hFindFirst = part_dir_srch_in_root_filesys;

		if( GR_OK == root_filesys->CreateInstance ( &part_names_desc, part_names_fs) ) {

			HRESULT hr0 = read_string( part_names_fs, OBJECT_NAME, PARTNAME_MAX, out_part->part_name );
			HRESULT hr1 = read_string( part_names_fs, FILE_NAME, PARTFILENAME_MAX, file_name );

			have_names = SUCCEEDED(hr0) && SUCCEEDED(hr1);
		}
	}

	if( !have_names ) {
		return false;
	}

	// the file is looked for next to the compound first, then on the search path
	if( create_file_system( file_name, part_file, parts_filesys ) != GR_OK ) {
		if( create_file_system( file_name, part_file, NULL ) != GR_OK ) {
			return false;
		}
	}

	if( (new_arch_index = create_archetype( PartName( file_name ), part_file )) == INVALID_ARCHETYPE_INDEX ) {
		return false;
	}

	out_part->part_archetype = get_archetype( new_arch_index );
	out_part->part_crc = DACOM_CRC::GetCRC32( out_part->part_name );

	return true;
}

//

bool Engine::create_compound_archetype( ARCHETYPE_INDEX arch_index, IFileSystem *root_filesys, IFileSystem *parts_filesys )
{
	WIN32_FIND_DATA find_data;
	HANDLE srch;
	char part_filter[32];
	EngineArchetype *compound_root_archetype = NULL;
	size_t part;

	if( (compound_root_archetype = get_archetype( arch_index )) == NULL ) {
		return false;
	}

	// step 1: create root archetype and other sub parts
	//
	part = compound_root_archetype->parts.size();
	compound_root_archetype->parts.resize( part + 1 );
	if( !create_compound_archetype_part( ROOT_OBJ_NAME, root_filesys, INVALID_HANDLE_VALUE, parts_filesys, &compound_root_archetype->parts[part] ) ) {
		GENERAL_WARNING( "Engine: create_compound_archetype: unable to create part archetype, ignoring..." );
		compound_root_archetype->parts.resize( part );
	}

	strcpy( part_filter, PART_STEM );
	strcat( part_filter, "*" );

	if( (srch = root_filesys->FindFirstFile( part_filter, &find_data )) != INVALID_HANDLE_VALUE ) {

		do {
			part = compound_root_archetype->parts.size();
			compound_root_archetype->parts.resize( part + 1 );
			if( !create_compound_archetype_part( find_data.cFileName, root_filesys, srch, parts_filesys, &compound_root_archetype->parts[part] ) ) {
				compound_root_archetype->parts.resize( part );

				GENERAL_WARNING( "Engine: create_compound_archetype: unable to create part archetype, ignoring..." );
			}
		}
		while( root_filesys->FindNextFile( srch, &find_data ) ) ;

		root_filesys->FindClose( srch );
	}

	// step 3: build connections
	//
	// One file per type of joint, named after the type, with one record per
	// joint. Every record starts with the names of the two parts.
	//
	if( !root_filesys->SetCurrentDirectory( CONNECTION_DIR_NAME ) ) {
		return true;
	}

	if( (srch = root_filesys->FindFirstFile( "*", &find_data )) != INVALID_HANDLE_VALUE ) {

		do {

			if( find_data.cFileName[0] == '.') {
				continue;
			}

			DAFILEDESC desc( find_data.cFileName );
			desc.hFindFirst = srch;

			HANDLE hFile;
			U32 sizeof_file, joint_count, joint, sizeof_type;
			DWORD br;
			JointType type;

			// room for the largest record
			union
			{
				char raw[sizeof(Cyl)];
				U32 align;
			} in;

			const char *parent_name = in.raw;
			const char *child_name = in.raw + PARTNAME_MAX;

			if( (hFile = root_filesys->OpenChild( &desc )) != INVALID_HANDLE_VALUE ) {

				sizeof_file = root_filesys->GetFileSize( hFile, NULL );

				type = JointInfo::get_type_from_name( find_data.cFileName );

				switch( type ) {
				case JT_FIXED:			sizeof_type = sizeof(Fix);		break;
				case JT_PRISMATIC:		sizeof_type = sizeof(Pris);		break;
				case JT_REVOLUTE:		sizeof_type = sizeof(Rev);		break;
				case JT_CYLINDRICAL:	sizeof_type = sizeof(Cyl);		break;
				case JT_SPHERICAL:		sizeof_type = sizeof(PersistSphere);	break;
				case JT_TRANSLATIONAL:	sizeof_type = sizeof(Trans);	break;
				case JT_LOOSE:			sizeof_type = sizeof(Loose);	break;
				default:
					sizeof_type = 0;

					GENERAL_WARNING( "Engine: unknown joint type, probably random garbage" );
				}

				// (the shipped code goes on to divide by the size of the unknown
				// type, which is zero)
				joint_count = sizeof_type ? sizeof_file / sizeof_type : 0;

				for( joint = 0; joint < joint_count; joint++ ) {

					if( (root_filesys->ReadFile( hFile, in.raw, sizeof_type, &br )) && br==sizeof_type ) {

						EngineArchetype::EngineArchetypeJoint eaj;

						eaj.parent_part = compound_root_archetype->get_part( PartName( parent_name ) );

						eaj.child_part = compound_root_archetype->get_part( PartName( child_name ) );

						if( eaj.parent_part == NULL || eaj.child_part == NULL ) {
							GENERAL_WARNING( TEMPSTR( "Joint %s<->%s not found!", parent_name, child_name ) );
							continue;
						}

						switch( eaj.joint_info.type = type ) {

						case JT_LOOSE:
						case JT_TRANSLATIONAL:
						case JT_FIXED:
							{
								const Fix *fix = (const Fix*) in.raw;
								eaj.joint_info.child_point = fix->pos;
								eaj.joint_info.rel_orientation = fix->orient;
							}
							break;

						case JT_PRISMATIC:
						case JT_REVOLUTE:
							{
								const Rev *rev = (const Rev*) in.raw;
								eaj.joint_info.parent_point = rev->parent_point;
								eaj.joint_info.child_point = rev->child_point;
								eaj.joint_info.rel_orientation = rev->rel_orientation;
								eaj.joint_info.axis = rev->axis;
								eaj.joint_info.min0 = rev->min;
								eaj.joint_info.max0 = rev->max;
							}
							break;

						case JT_CYLINDRICAL:
							{
								const Cyl *cyl = (const Cyl*) in.raw;
								eaj.joint_info.parent_point = cyl->parent_point;
								eaj.joint_info.child_point = cyl->child_point;
								eaj.joint_info.rel_orientation = cyl->rel_orientation;
								eaj.joint_info.axis = cyl->axis;
								eaj.joint_info.min0 = cyl->min_trans;
								eaj.joint_info.max0 = cyl->max_trans;
								eaj.joint_info.min1 = cyl->min_rot;
								eaj.joint_info.max1 = cyl->max_rot;
							}
							break;

						case JT_SPHERICAL:
							{
								const PersistSphere *sphere = (const PersistSphere*) in.raw;
								eaj.joint_info.parent_point = sphere->parent_point;
								eaj.joint_info.child_point = sphere->child_point;
								eaj.joint_info.rel_orientation = sphere->rel_orientation;
								eaj.joint_info.min0 = sphere->min_about_i;
								eaj.joint_info.max0 = sphere->max_about_i;
								eaj.joint_info.min1 = sphere->min_about_j;
								eaj.joint_info.max1 = sphere->max_about_j;
								eaj.joint_info.min2 = sphere->min_about_k;
								eaj.joint_info.max2 = sphere->max_about_k;
							}
							break;

						default:
							break;
						}

						compound_root_archetype->joints.push_back( eaj );
					}
				}

				root_filesys->CloseHandle( hFile );
			}

		}
		while( root_filesys->FindNextFile( srch, &find_data ) );

		root_filesys->FindClose( srch );
	}

	root_filesys->SetCurrentDirectory( ".." );

	return true;
}

//

ARCHETYPE_INDEX Engine::create_archetype( const PartName & arch_name, IFileSystem *filesys )
{
	ARCHETYPE_INDEX arch_index = INVALID_ARCHETYPE_INDEX;
	COMPTR<IFileSystem> cmpnd_dir;
	DAFILEDESC desc( IFS_COMPOUND_DIRECTORY );

	if( arch_name.crc == 0 ) {
		return INVALID_ARCHETYPE_INDEX;
	}

	// See if archetype has already been loaded
	// If so, return its index
	//
	if( (arch_index = get_arch_index( arch_name )) != INVALID_ARCHETYPE_INDEX ) {
		hold_archetype( arch_index );	// add reference to archetype
		return arch_index;
	}

	// Everything below here requires a filesystem
	//
	if( filesys == NULL ) {
		return INVALID_ARCHETYPE_INDEX;
	}

	// Allocate new archetype entry in engine list and all components' lists
	// Note that allocate_archetype() increments the reference count (to 1)
	//
	if( (arch_index = allocate_archetype( arch_name )) == INVALID_ARCHETYPE_INDEX ) {
		return INVALID_ARCHETYPE_INDEX;
	}

	if( filesys->CreateInstance( &desc, cmpnd_dir ) != GR_OK ||
		!create_compound_archetype( arch_index, cmpnd_dir, filesys ) ) {

		// Otherwise, try to load it as a simple engine archetype
		//

		for( LoadedEngineComponent & ec : engine_components ) {
			ec.component->create_archetype( arch_index, filesys );
		}
	}

	return arch_index;
}

//

ARCHETYPE_INDEX	Engine::duplicate_archetype( ARCHETYPE_INDEX arch_index, const PartName & new_arch_name )
{
	ARCHETYPE_INDEX new_arch_index;

	if( arch_index == INVALID_ARCHETYPE_INDEX ) {
		return INVALID_ARCHETYPE_INDEX;
	}

	if( get_archetype( arch_index ) && get_archetype( arch_index )->parts.size() > 0 ) {
		GENERAL_WARNING("Engine: duplicate_archetype: arch_index is a compound archetype (not valid).");
		return INVALID_ARCHETYPE_INDEX;
	}

	if( get_arch_index( new_arch_name ) != INVALID_ARCHETYPE_INDEX ) {
		GENERAL_WARNING("Engine: duplicate_archetype: archetype name already exists in duplicate_archetype().");
		return INVALID_ARCHETYPE_INDEX;
	}

	// Allocate new archetype entry in engine list and all components' lists
	// Note that allocate_archetype() increments the reference count (to 1)
	//
	if( (new_arch_index  = allocate_archetype( new_arch_name )) == INVALID_ARCHETYPE_INDEX ) {
		return INVALID_ARCHETYPE_INDEX;
	}

	for( LoadedEngineComponent & ec : engine_components ) {
		ec.component->duplicate_archetype( new_arch_index, arch_index );
	}

	return new_arch_index;
}

//

void Engine::hold_archetype( ARCHETYPE_INDEX arch_index )
{
	EngineArchetype *ea;
	if( (ea = get_archetype( arch_index )) != NULL ) {
		ea->add_ref( this );
	}
}

//

void Engine::release_archetype( ARCHETYPE_INDEX arch_index )
{
	EngineArchetype *ea;
	if( (ea = get_archetype( arch_index )) != NULL ) {

		int ref_cnt = ea->release_ref( this );

		if( ref_cnt == 0 ) {

			for( LoadedEngineComponent & ec : engine_components ) {
				ec.component->destroy_archetype( arch_index );
			}

			if( engine_archetype_names.erase( ea->arch_crc ) == 0 ) {
				GENERAL_ERROR( TEMPSTR( "Failed to find %s in archetype name map\n", ea->arch_name.c_str() ) );
			}

			delete ea;

			return;
		}
	}
}

//

ARCHETYPE_INDEX Engine::get_archetype_by_name( const PartName & arch_name )
{
	ARCHETYPE_INDEX arch_index;

	if( (arch_index = get_arch_index( arch_name )) != INVALID_ARCHETYPE_INDEX ) {
		hold_archetype( arch_index );
	}

	return arch_index;
}

//

GENRESULT Engine::query_archetype_interface( ARCHETYPE_INDEX arch_index, const char *iid, IDAComponent **out_iif )
{
	*out_iif = NULL;

	if( arch_index == INVALID_ARCHETYPE_INDEX || iid == NULL ) {
		return GR_INVALID_PARMS;
	}

	for( LoadedEngineComponent & ec : engine_components ) {
		if( ec.component->query_archetype_interface( arch_index, iid, out_iif ) == GR_OK ) {
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

//

INSTANCE_INDEX Engine::create_instance( const PartName & arch_name, IFileSystem *filesys, IEngineInstance *UserInstance  )
{
	ARCHETYPE_INDEX arch_index;
	INSTANCE_INDEX inst_index;

	// Create archetype for named object, or simply retrieve its index if it
	// has already been created
	//
	if( (arch_index = create_archetype( arch_name, filesys )) == INVALID_ARCHETYPE_INDEX ) {
		//emaurer:  if the intention was to create an archetype
		//and it didn't happen, return failure.
		return INVALID_INSTANCE_INDEX;
	}

	// Create instance based on specified archetype
	//
	inst_index = create_instance2( arch_index, UserInstance );

	release_archetype( arch_index );	// release our local archetype reference

	return inst_index;
}

//

INSTANCE_INDEX Engine::create_instance2( ARCHETYPE_INDEX arch_index, IEngineInstance *userInstance )
{
	INSTANCE_INDEX inst_index = INVALID_INSTANCE_INDEX;
	EngineArchetype *archetype;

	if( (archetype = get_archetype( arch_index )) == NULL ) {
		return INVALID_INSTANCE_INDEX;
	}

	if( archetype->parts.size() > 0 ) {
		// Create compound instance by creating an instance tree based
		// on the joint template stored in the archetype.
		//

		if( (inst_index = create_compound_instance( arch_index, userInstance ) ) == INVALID_INSTANCE_INDEX ) {
			return INVALID_INSTANCE_INDEX;
		}

		// As shipped: the handler of the root has been told once already, when
		// the root was created as a part.
		get_instance( inst_index )->instance_handler->create_instance( inst_index );
	}
	else {
		// Create simple instance based on specified archetype in lists maintained by
		// engine and all of its components
		//

		hold_archetype( arch_index );

		inst_index = (new EngineInstance( archetype ))->get_index();

		set_instance_handler( inst_index, userInstance );

		for( LoadedEngineComponent & ec : engine_components ) {
			ec.component->create_instance( inst_index, arch_index );
		}

		get_instance( inst_index )->instance_handler->create_instance( inst_index );
	}

	return inst_index;
}

//

void Engine::destroy_instance_tree( EngineInstance *instance )
{
	// destroy our children first
	//
	EngineInstance *child_instance;

	while( (child_instance = instance->children.first()) != NULL ) {
		// note that this call will remove the child from our children
		//
		destroy_instance_tree( child_instance );
	}

	// destroy this instance
	//
	instance->instance_handler->destroy_instance( instance->get_index() );

	if( instance->parent ) {
		instance->parent->remove_child( instance );		// remove us from our parent
	}

	for( LoadedEngineComponent & ec : engine_components ) {
		ec.component->destroy_instance( instance->get_index() );
	}

	if( instance->ei_f_flags & EI_F_DELETE_INSTANCE_HANDLER ) {
		delete static_cast<LocalEngineInstance*>( instance->instance_handler );
	}
	instance->instance_handler = NULL;

	engine_instance_roots.erase( instance->get_index() );

	release_archetype( instance->archetype->get_index() );

	if( instance->root_archetype ) {
		release_archetype( instance->root_archetype->get_index() );
	}

	delete instance;
}

//

void Engine::destroy_instance( INSTANCE_INDEX inst_index )
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index )) != NULL ) {

		destroy_instance_tree( instance );
	}
}

//

PartName Engine::get_archetype_name( ARCHETYPE_INDEX arch_index ) const
{
	EngineArchetype *ea;
	if( (ea = get_archetype( arch_index )) != NULL ) {
		return PartName( ea->arch_name.c_str(), ea->arch_crc );
	}

	return PartName( NULL );
}

//

ARCHETYPE_INDEX Engine::get_instance_archetype( INSTANCE_INDEX inst_index )
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index )) == NULL ) {
		return INVALID_ARCHETYPE_INDEX;
	}

	hold_archetype( instance->archetype->get_index() );

	return instance->archetype->get_index();
}

//

void Engine::set_instance_handler( INSTANCE_INDEX inst_index, IEngineInstance *newUserInstance )
{
	IEngineInstance *new_instance_handler;
	IEngineInstance *old_instance_handler;
	EngineInstance *instance;
	U32 old_ei_f_flags;

	if( (instance = get_instance( inst_index )) == NULL ) {
		return ;
	}

	old_instance_handler = instance->instance_handler;
	old_ei_f_flags = instance->ei_f_flags;

	if( newUserInstance == NULL ) {
		instance->ei_f_flags |= EI_F_DELETE_INSTANCE_HANDLER;
		new_instance_handler = new LocalEngineInstance;
	}
	else {
		instance->ei_f_flags &= ~(EI_F_DELETE_INSTANCE_HANDLER);
		new_instance_handler = newUserInstance;
	}

	if( new_instance_handler == old_instance_handler ) {
		return;
	}

	new_instance_handler->initialize_instance( inst_index );

	if( old_instance_handler ) {
		Vector radius_center;
		float radius;

		// set the state in the new handler based on the old handler
		new_instance_handler->set_transform( inst_index, old_instance_handler->get_transform( inst_index ) );
		old_instance_handler->get_centered_radius( inst_index, &radius, &radius_center );
		new_instance_handler->set_centered_radius( inst_index, radius, radius_center );
		new_instance_handler->set_instance_flags( inst_index, old_instance_handler->get_instance_flags( inst_index ) );

		old_instance_handler->destroy_instance( inst_index );
	}

	if( old_ei_f_flags & EI_F_DELETE_INSTANCE_HANDLER ) {
		delete static_cast<LocalEngineInstance*>( old_instance_handler );
		old_instance_handler = NULL;
	}

	instance->instance_handler = new_instance_handler;
}

//

void Engine::get_instance_handler( INSTANCE_INDEX inst_index, IEngineInstance **out_UserInstance )
{
	EngineInstance *instance;

	*out_UserInstance = NULL;

	if( (instance = get_instance( inst_index )) != NULL ) {
		*out_UserInstance = instance->instance_handler;
	}
}

//

GENRESULT Engine::query_instance_interface( INSTANCE_INDEX inst_index, const char *iid, IDAComponent **out_iif )
{
	*out_iif = NULL;

	if( inst_index == INVALID_INSTANCE_INDEX || iid == NULL ) {
		return GR_INVALID_PARMS;
	}

	for( LoadedEngineComponent & ec : engine_components ) {
		if( ec.component->query_instance_interface( inst_index, iid, out_iif ) == GR_OK ) {
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

//

void Engine::set_user_data( INSTANCE_INDEX inst_index, intptr_t data )
{
	EngineInstance *instance;
	if( (instance = get_instance( inst_index )) != NULL ) {
		instance->user_data = data;
	}
}

//

intptr_t Engine::get_user_data( INSTANCE_INDEX inst_index ) const
{
	EngineInstance *instance;
	if( (instance = get_instance( inst_index )) != NULL ) {
		return instance->user_data ;
	}

	return 0;
}

//

void Engine::set_instance_bounding_sphere( INSTANCE_INDEX inst_index, EngineFlags en_f_flags, const float radius, const Vector &center )
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index )) == NULL ) {
		return;
	}

	instance->set_bounding_sphere( radius, center, (en_f_flags & EN_DONT_RECURSE) != 0 );
}

//

void Engine::get_instance_bounding_sphere( INSTANCE_INDEX inst_index, EngineFlags en_f_flags, float *out_radius, Vector *out_center ) const
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index )) == NULL ) {
		*out_radius = -1.0f;
		out_center->zero();
		return;
	}

	instance->get_bounding_sphere( (en_f_flags & EN_DONT_RECURSE) == 0, out_radius, out_center );
}

//

void Engine::set_position( INSTANCE_INDEX inst_index, const Vector &position )
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index ))== NULL ) {
		return;
	}

	instance->instance_handler->set_position( inst_index, position );
}

//

const Vector & Engine::get_position( INSTANCE_INDEX inst_index ) const
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index )) == NULL ) {
		return ZeroVector;
	}

	return instance->instance_handler->get_position( inst_index );
}

//

void Engine::set_orientation( INSTANCE_INDEX inst_index, const Matrix &orientation )
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index ))== NULL ) {
		return;
	}

	instance->instance_handler->set_orientation( inst_index, orientation );
}

//

const Matrix & Engine::get_orientation( INSTANCE_INDEX inst_index ) const
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index )) == NULL ) {
		return IdentityMatrix;
	}

	return instance->instance_handler->get_orientation( inst_index );
}

//

void Engine::set_transform( INSTANCE_INDEX inst_index, const Transform &transform )
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index ))== NULL ) {
		return;
	}

	instance->instance_handler->set_transform( inst_index, transform );
}

//

const Transform & Engine::get_transform( INSTANCE_INDEX inst_index ) const
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index )) == NULL ) {
		return IdentityTransform;
	}

	return instance->instance_handler->get_transform( inst_index );
}

//

void Engine::set_velocity( INSTANCE_INDEX, const Vector & )
{
}

//

const Vector & Engine::get_velocity( INSTANCE_INDEX ) const
{
	return ZeroVector;
}

//

void Engine::set_angular_velocity( INSTANCE_INDEX, const Vector & )
{
}

//

const Vector & Engine::get_angular_velocity( INSTANCE_INDEX ) const
{
	return ZeroVector;
}

//

void Engine::set_instance_flags( INSTANCE_INDEX inst_index, U32 flags )
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index ))== NULL ) {
		return;
	}

	instance->instance_handler->set_instance_flags( inst_index, flags );
}

//

U32 Engine::get_instance_flags( INSTANCE_INDEX inst_index ) const
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index )) == NULL ) {
		return 0;
	}

	return instance->instance_handler->get_instance_flags( inst_index );
}

//
// Convert all relative coordinates to absolute Cartesian coordinates.
//
void Engine::update( SINGLE dt )
{
	for( LoadedEngineComponent & ec : engine_components ) {
		ec.component->update( dt ) ;
	}

	// Update trees based on new state
	//
	EngineRootInstanceMap::iterator r_end = engine_instance_roots.end();
	EngineRootInstanceMap::iterator root;
	for( root = engine_instance_roots.begin(); root != r_end; root++ ) {
		update_joints_below( root->second );
	}
}

//

void Engine::update_instance( INSTANCE_INDEX inst_index, EngineFlags en_f_flags, SINGLE dt )
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index )) == NULL ) {
		return ;
	}

	if( EN_UPDATE_WO_ANCESTORS != (EN_UPDATE_WO_ANCESTORS & en_f_flags) ) {
		update_joints_above( instance );
	}

	update_instance( instance, en_f_flags, dt );
}

//

void Engine::update_instance( EngineInstance *instance, EngineFlags en_f_flags, SINGLE dt )
{
	if( EN_UPDATE_COMPONENTS == (EN_UPDATE_COMPONENTS & en_f_flags) )
	{
		for( LoadedEngineComponent & ec : engine_components ) {
			ec.component->update_instance( instance->get_index(), dt );
		}
	}

	if( EN_DONT_RECURSE != (EN_DONT_RECURSE & en_f_flags) )
	{
		for( EngineInstance *child_instance = instance->children.first(); child_instance; child_instance = child_instance->next ) {
			child_instance->update_joint();

			update_instance( child_instance, en_f_flags, dt );
		}
	}
}

//

// this will update instance and all it's parents
void Engine::update_joints_above( EngineInstance *instance )
{
	if( instance && instance->parent )
	{
		update_joints_above( instance->parent );

		instance->update_joint();
	}
}

//

// this will NOT update root_instance (only it's children)
void Engine::update_joints_below( EngineInstance *root_instance )
{
	for( EngineInstance *child_instance = root_instance->children.first(); child_instance; child_instance = child_instance->next ) {
		child_instance->update_joint();
		update_joints_below( child_instance );
	}
}

//

BOOL32 Engine::create_joint( INSTANCE_INDEX parent_inst_index, INSTANCE_INDEX child_inst_index, const JointInfo *joint_info )
{
	EngineInstance *parent_instance;
	EngineInstance *child_instance;

	if( (parent_instance = get_instance( parent_inst_index )) == NULL ) {
		return FALSE;
	}

	if( (child_instance = get_instance( child_inst_index )) == NULL ) {
		GENERAL_WARNING( TEMPSTR( "Engine: create_joint: Failing to connect %d <- %d, invalid instances.", parent_inst_index, child_inst_index ) );
		return FALSE;
	}

	if( child_instance->parent != NULL ) {
		GENERAL_WARNING( TEMPSTR( "Engine: create_joint: Failing to connect %d <- %d, child already has a parent.\n", parent_inst_index, child_inst_index ) );
		return FALSE;
	}

	// the child stops being a root, the parent may become one
	if( child_instance->children.count() > 0) {
		engine_instance_roots.erase( child_instance->get_index() );
	}

	parent_instance->add_child( child_instance, joint_info );

	if( parent_instance->children.count() == 1 && parent_instance->parent == NULL ) {
		engine_instance_roots.insert( EngineRootInstanceMap::value_type( parent_instance->get_index(), parent_instance ) );
	}

	update_instance(child_inst_index, 0, 0.0f);

	return TRUE;
}

//

BOOL32 Engine::destroy_joint( INSTANCE_INDEX parent_inst_index, INSTANCE_INDEX child_inst_index )
{
	EngineInstance *child_instance;
	EngineInstance *parent_instance;

	if( (child_instance = get_instance( child_inst_index )) == NULL ) {
		GENERAL_WARNING( TEMPSTR( "Engine: destroy_joint: Failing to disconnect %d <- %d, child not found.", parent_inst_index, child_inst_index ) );
		return FALSE;
	}

	// As shipped: the child is taken off whatever parent it has;
	// parent_inst_index is only used in the messages.
	parent_instance = child_instance->parent;
	if( parent_instance == NULL ) {
		GENERAL_WARNING( TEMPSTR( "Engine: destroy_joint: Failing to disconnect %d <- %d, not connected.", parent_inst_index, child_inst_index ) );
		return FALSE;
	}

	parent_instance->remove_child( child_instance ); // sets child_instance->parent to NULL

	if( parent_instance->children.count() == 0 && parent_instance->parent == NULL ) {
		engine_instance_roots.erase( parent_instance->get_index() );
	}

	if( child_instance->children.count() > 0 ) {
		engine_instance_roots.insert( EngineRootInstanceMap::value_type( child_instance->get_index(), child_instance ) );
	}

	return TRUE;
}

//

INSTANCE_INDEX Engine::get_root_instance_next( INSTANCE_INDEX prev_root_inst_index ) const
{
	EngineRootInstanceMap::const_iterator inst;

	if( prev_root_inst_index == INVALID_INSTANCE_INDEX ) {
		if( (inst = engine_instance_roots.begin()) != engine_instance_roots.end() ) {
			return inst->first;
		}
	}
	else {
		if( (inst = engine_instance_roots.find( prev_root_inst_index )) != engine_instance_roots.end() ) {
			inst++;
			if( inst != engine_instance_roots.end() ) {
				return inst->first;
			}
		}
	}

	return INVALID_INSTANCE_INDEX;
}

//

GENRESULT Engine::enumerate_archetype_joints( ARCHETYPE_INDEX arch_index, EngineArchetypeCallback callback, void *user_data ) const
{
	if( arch_index == INVALID_ARCHETYPE_INDEX ) {
		return GR_GENERIC;
	}

	EngineArchetype *ea = get_archetype( arch_index );

	for( const EngineArchetype::EngineArchetypeJoint & cx : ea->joints ) {
		if( false == callback( cx.parent_part->part_archetype->get_index(), cx.child_part->part_archetype->get_index(), &cx.joint_info, user_data ) ) {
			break;
		}
	}

	return GR_OK;
}

//

GENRESULT Engine::enumerate_archetype_parts( ARCHETYPE_INDEX arch_index, EngineArchetypeCallback callback, void *user_data ) const
{
	if( arch_index == INVALID_ARCHETYPE_INDEX ) {
		return GR_GENERIC;
	}

	EngineArchetype *ea = get_archetype( arch_index );

	for( const EngineArchetype::EngineArchetypePart & al : ea->parts ) {
		if( false == callback( arch_index, al.part_archetype->get_index(), NULL, user_data ) ) {
			break;
		}
	}

	return GR_OK;
}

//

BOOL32 Engine::is_archetype_compound( ARCHETYPE_INDEX arch_index ) const
{
	EngineArchetype *archetype;

	if( (archetype = get_archetype( arch_index )) == NULL ) {
		return FALSE;
	}

	return archetype->parts.size() != 0;
}

//

const C8* Engine::get_archetype_part_name2( ARCHETYPE_INDEX arch_index, ARCHETYPE_INDEX part_arch_index ) const
{
	EngineArchetype *archetype;

	if( (archetype = get_archetype( arch_index )) == NULL ) {
		return NULL;
	}

	for( const EngineArchetype::EngineArchetypePart & cx : archetype->parts )
	{
		if (cx.part_archetype == (EngineArchetype*) part_arch_index)
		{
			return cx.part_name;
		}
	}

	return NULL;
}

//

INSTANCE_INDEX Engine::get_instance_root( INSTANCE_INDEX inst_index ) const
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index )) == NULL ) {
		return INVALID_INSTANCE_INDEX;
	}

	while( instance->parent ) {
		instance = instance->parent;
	}

	return instance->get_index();
}

//

INSTANCE_INDEX Engine::get_instance_parent( INSTANCE_INDEX inst_index ) const
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index )) == NULL ) {
		return INVALID_INSTANCE_INDEX;
	}

	return instance->parent ? instance->parent->get_index() : INVALID_INSTANCE_INDEX ;
}

//

INSTANCE_INDEX Engine::get_instance_child_next( INSTANCE_INDEX parent_inst_index, EngineFlags en_f_flags, INSTANCE_INDEX prev_child_inst_index ) const
{
	EngineInstance *parent_instance = get_instance( parent_inst_index );
	EngineInstance *child_instance = get_instance( prev_child_inst_index );
	EngineInstance *next;

	if( parent_instance == NULL ) {
		return INVALID_INSTANCE_INDEX;
	}

	if( child_instance == NULL ) {
		// First child
		//
		next = parent_instance->children.first();

		return next ? next->get_index() : INVALID_INSTANCE_INDEX;
	}
	else if( en_f_flags & EN_DONT_RECURSE ) {
		// Don't recurse.  Return the next child after us in our parent's list.
		//
		next = child_instance->next;

		return next ? next->get_index() : INVALID_INSTANCE_INDEX;
	}
	else {
		// Recurse. This is done as a depth-first traversal of our tree.
		//
		if( (next = child_instance->children.first()) != NULL ) {
			// Return our first child
			//
			return next->get_index();
		}

		do
		{
			if( (next = child_instance->next) != NULL ) {
				// Return the next sibling after us in our parent's list
				//
				return next->get_index();
			}

			child_instance = child_instance->parent;

		// child chould never be NULL if prev_child_inst_index is really below parent_inst_index
		}while( child_instance && child_instance != parent_instance );

		return INVALID_INSTANCE_INDEX;
	}
}

//

PartName Engine::get_instance_part_name( INSTANCE_INDEX inst_index ) const
{
	EngineInstance *instance;

	if( (instance = get_instance( inst_index )) == NULL ) {
		return PartName( NULL );
	}

	if( instance->root_archetype == NULL ) {
		return PartName( NULL );
	}

	return PartName( instance->part->part_name, instance->part->part_crc );
}

//

const JointInfo *Engine::get_joint_info( INSTANCE_INDEX child_inst_index ) const
{
	EngineInstance *instance;

	if( (instance = get_instance( child_inst_index )) == NULL ) {
		return NULL;
	}

	if( instance->parent == NULL ) {
		return NULL;	 // not connected
	}

	return &instance->joint.info;
}

//

BOOL32 Engine::get_joint_state( INSTANCE_INDEX child_inst_index, IE_JOINTSTATETYPE state_type, float *out_state_vector ) const
{
	EngineInstance *instance;

	if( (instance = get_instance( child_inst_index )) == NULL ) {
		return FALSE;
	}

	if( instance->parent == NULL ) {
		return FALSE;	 // not connected
	}

	// There are no derivatives; asking for them succeeds and gives nothing.
	switch( state_type ) {
	case IE_JST_BASIC:
		instance->joint.get_state_vector( out_state_vector );
		break;

	default:
		break;
	}

	return TRUE;
}

//

BOOL32 Engine::set_joint_state( INSTANCE_INDEX child_inst_index, IE_JOINTSTATETYPE state_type, const float *state_vector ) const
{
	EngineInstance *instance;

	if( (instance = get_instance( child_inst_index )) == NULL ) {
		return FALSE;
	}

	if( instance->parent == NULL ) {
		return FALSE;	 // not connected
	}

	switch( state_type ) {
	case IE_JST_BASIC:
		instance->joint.set_state_vector( state_vector );
		break;

	default:
		break;
	}

	return TRUE;
}

//

// Creates an instance of every part of the compound archetype and joins them
// as the archetype says. Returns the root of the tree.
//
INSTANCE_INDEX Engine::create_compound_instance( ARCHETYPE_INDEX root_arch_index, IEngineInstance *instance_handler )
{
	typedef std::map< U32, EngineInstance* > PartNameToInstanceMap;

	EngineArchetype *root_archetype;

	if( (root_archetype = get_archetype( root_arch_index )) == NULL ) {
		return INVALID_INSTANCE_INDEX;
	}

	// first, create all of the necessary parts
	//
	// The handler of the client goes to the first part (the root); the others
	// get handlers of the engine.
	//
	INSTANCE_INDEX part_inst_index;
	EngineInstance *part_instance;
	PartNameToInstanceMap part_inst_map;

	IEngineInstance *i_handler = instance_handler;

	for( EngineArchetype::EngineArchetypePart & c_cur : root_archetype->parts ) {

		if( (part_inst_index = create_instance2( c_cur.part_archetype->get_index(), i_handler )) == INVALID_INSTANCE_INDEX ) {
			continue;
		}

		part_instance = get_instance( part_inst_index );

		part_instance->root_archetype = root_archetype;
		part_instance->part = &c_cur;

		part_inst_map[c_cur.part_crc] = part_instance;

		hold_archetype( root_arch_index );

		i_handler = NULL;
	}

	// (the shipped code takes the first entry of the map below even when no
	// part could be created)
	if( part_inst_map.empty() ) {
		return INVALID_INSTANCE_INDEX;
	}

	// next, connect the instances according to the archetype joint template
	//
	PartNameToInstanceMap::iterator child_inst;
	PartNameToInstanceMap::iterator parent_inst;
	EngineInstance *child_instance = NULL;
	EngineInstance *parent_instance = NULL;

	for( EngineArchetype::EngineArchetypeJoint & j_cur : root_archetype->joints ) {

		if( j_cur.child_part == NULL || j_cur.parent_part == NULL ) {
			continue;
		}

		// find parts

		if( (child_inst = part_inst_map.find( j_cur.child_part->part_crc )) == part_inst_map.end() ) {
			GENERAL_WARNING( TEMPSTR( "Unable to find child part '%s' in archetype '%s'", j_cur.child_part->part_name, get_archetype_name( root_arch_index ).name ) );
			continue;
		}

		child_instance = child_inst->second;

		if( (parent_inst = part_inst_map.find( j_cur.parent_part->part_crc )) == part_inst_map.end() ) {
			GENERAL_WARNING( TEMPSTR( "Unable to find parent part '%s' in archetype '%s'", j_cur.parent_part->part_name, get_archetype_name( root_arch_index ).name ) );
			continue;
		}

		parent_instance = parent_inst->second;

		if( !parent_instance->add_child( child_instance, &j_cur.joint_info ) ) {
			GENERAL_WARNING( "Unable to connect child to parent" );
		}
	}

	// next, find the root of the tree: above the parent of the last joint, or
	// the first of the parts if there is no joint
	//
	if( parent_instance ) {
		while( parent_instance->parent ) // find root
		{
			parent_instance = parent_instance->parent;
		}
	}
	else {
		parent_instance = part_inst_map.begin()->second;
	}

	engine_instance_roots.insert( EngineRootInstanceMap::value_type( parent_instance->get_index(), parent_instance ) );

	return parent_instance->get_index();
}

//

S32 Engine::IEngine2_reserved( U32, U32 ) const
{
	return -1;
}

//

GENRESULT EngineComponent::QueryInterface( const C8 *interface_name, void **instance )
{
	if( DAComponent<Engine>::QueryInterface(interface_name, instance) == GR_OK ) {
		return GR_OK;
	}

	// search components first (things like the deformable component)
	//
	for( LoadedDacomComponent & loaded : loaded_components ) {
		if( loaded.component->QueryInterface( interface_name, instance ) == GR_OK ) {
			return GR_OK;
		}
	}

	*instance = 0;
	return GR_INTERFACE_UNSUPPORTED;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_engineFactory = nullptr;

extern "C"
{
	/*
	 * Registers the Engine component factory with the component manager.
	 * The engine is not an aggregate: it is created with a plain DACOMDESC.
	 */
	void Register_Engine()
	{
		IComponentFactory* factory = new DAComponentFactory<EngineComponent, DACOMDESC>(CLSID_Engine);

		ICOManager* DACOM = DACOM_Acquire();
		if (DACOM != NULL)
		{
			if (DACOM->RegisterComponent(factory, CLSID_Engine, DACOM_LOW_PRIORITY) == GR_OK)
			{
				g_engineFactory = factory;
			}
		}

		// The manager keeps its own reference.
		factory->Release();
	}

	/*
	 * Unregisters the Engine component factory.
	 */
	void Shutdown_Engine()
	{
		if (g_engineFactory != nullptr)
		{
			ICOManager* DACOM = DACOM_Acquire();
			if (DACOM != NULL)
			{
				DACOM->UnregisterComponent(g_engineFactory, CLSID_Engine);
			}
			g_engineFactory = nullptr;
		}
	}
}
