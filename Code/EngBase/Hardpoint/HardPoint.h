#pragma once

#ifndef HARDPOINT_H
#define HARDPOINT_H

#include <list>
#include <map>

#include "EngBase.h"
#include "IHardpoint.h"

/*
 * HardPoint.h
 *
 * The DACOM "Hardpoint" engine component, implementing IHardpoint and
 * IEngineComponent: it keeps the hardpoints of the archetypes that have any
 * and joins two instances at a pair of them. The engine aggregates it (the
 * IDAComponent / aggregation plumbing is supplied by the
 * DAComponentAggregate<> wrapper).
 *
 * Ported from the shipped engbase.dll (dalibs Src/EngComps/Hardpoint/
 * HardPoint.cpp). Against the Conquest component a hardpoint is known by the
 * CRC of its name (the name itself is kept in lower case), an archetype gets
 * its entry when the first hardpoint is found, and the one-file-per-type
 * layout is no longer read.
 */

#define CLSID_Hardpoint "Hardpoint"

struct Hardpoint
{
	U32 crc;			// of the name as the client gave it
	char *label;		// the name, in lower case
	HardpointInfo info;

	Hardpoint (const PartName& name) : crc (0), label (NULL), info ()
	{
		set_name (name);
	}

	Hardpoint (const PartName& name, const HardpointInfo& _info) : crc (0), label (NULL), info (_info)
	{
		set_name (name);
	}

	Hardpoint (const Hardpoint& other) : crc (other.crc), label (NULL), info (other.info)
	{
		set_label (other.label);
	}

	Hardpoint& operator = (const Hardpoint&) = delete;

	~Hardpoint (void)
	{
		if (label)
			free (label);
	}

	void set_name (const PartName& name)
	{
		crc = name.crc;
		set_label (SafeName (name.name));
	}

	void set_label (const char* name)
	{
		if (name)
		{
			label = _strdup (name);
			_strlwr (label);
		}
	}
};

//

typedef std::list< Hardpoint >								HardpointArchetype;
typedef std::map< ARCHETYPE_INDEX, HardpointArchetype >		HardpointArchetypeMap;

//

struct HardPointComponent : public IHardpoint,
							public IEngineComponent
{
public: // Data
	BEGIN_DACOM_MAP_INBOUND(HardPointComponent)
	DACOM_INTERFACE_ENTRY2(IID_IHardpoint,IHardpoint)
	DACOM_INTERFACE_ENTRY2(IID_IEngineComponent,IEngineComponent)
	DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent,IAggregateComponent)
	END_DACOM_MAP()

protected: // Data

	HardpointArchetypeMap archetypes;

	IEngine *engine;

public: // Interface

	HardPointComponent (void);
	~HardPointComponent (void);
	DA_HEAP_DEFINE_NEW_OPERATOR(HardPointComponent);
	GENRESULT init (SYSCONSUMERDESC* desc);

	// IAggregateComponent
	DEFMETHOD(Initialize) (void) override;

	// IEngineComponent
	DEFMETHOD_(BOOL32, create_archetype)( ARCHETYPE_INDEX arch_index, IFileSystem *filesys ) override;
	DEFMETHOD_(void, duplicate_archetype)( ARCHETYPE_INDEX new_arch_index, ARCHETYPE_INDEX old_arch_index ) override;
	DEFMETHOD_(void, destroy_archetype)( ARCHETYPE_INDEX arch_index ) override;
	DEFMETHOD(query_archetype_interface)( ARCHETYPE_INDEX arch_index, const char *iid, IDAComponent **out_iif ) override;
	DEFMETHOD_(BOOL32, create_instance)( INSTANCE_INDEX inst_index, ARCHETYPE_INDEX arch_index ) override;
	DEFMETHOD_(void, destroy_instance)( INSTANCE_INDEX inst_index ) override;
	DEFMETHOD_(void, update_instance)( INSTANCE_INDEX inst_index, SINGLE dt ) override;
	DEFMETHOD(query_instance_interface)( INSTANCE_INDEX inst_index, const char *iid, IDAComponent **out_iif ) override;
	DEFMETHOD_(void, update)(SINGLE dt) override;

	// IHardpoint
	DEFMETHOD_(bool, retrieve_hardpoint_info)( ARCHETYPE_INDEX arch, const PartName & name, HardpointInfo& result ) const override;
	DEFMETHOD_(bool, set_hardpoint_info)(ARCHETYPE_INDEX arch, const PartName & name, const HardpointInfo& hp ) override;
	DEFMETHOD_(void, enumerate_hardpoints)( HARDPOINT_ENUM_CALLBACK, ARCHETYPE_INDEX arch, void* misc=0 ) const override;
	DEFMETHOD_(int, connect)( INSTANCE_INDEX parent, const PartName & parent_hardpoint, INSTANCE_INDEX child, const PartName & child_hardpoint ) override;
	DEFMETHOD_(const char*, get_hardpoint_name)( ARCHETYPE_INDEX arch, const U32 & crc ) const override;

protected: // Interface

	JointType jointtypename_to_jointtype( const char *jointtypename );
};

#endif // HARDPOINT_H
