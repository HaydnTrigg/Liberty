#pragma once

#ifndef LANCER_INTERFACE_ENGINECHARACTER_H
#define LANCER_INTERFACE_ENGINECHARACTER_H

#include <vector>

#include <Common/Common.h>
#include <Common/Costume.h>
#include <Common/CostumeDescriptions.h>
#include <Common/TString.h>
#include <Common/accessory.h>
#include <DACOM/FDump.h>
#include <DALib/DALib.h>
#include <Deformable2/IDeformable.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>

#include "cmn/CliArch.h"
#include "cmn/MaterialLib.h"
#include "cmn/MiscUtil.h"
#include "cmn/ObjectHandle.h"
#include "gf/CharacterInfo.h"

/*
 * Interface/EngineCharacter.h
 *
 * A character of the deformable component (DALib::Deform) made from a
 * costume: its body parts as one deformable, its accessories as models
 * connected to the body's hardpoints, and up to four motions of the
 * character scripts (gf/CharacterInfo.h) at a time. The menus' character
 * (UIWinDeform, Interface/UIWin.h) and the HUD's comm heads
 * (space/HUD_Comm.cpp) hold one. Everything here is inline (the original
 * was cmn\EngineCharacter.h, a header only).
 */

// A part of the body as the deformable component takes it: nothing yet, no
// levels of detail that follow the bones.
struct BodyPartDesc : public DeformPartDesc
{
	BodyPartDesc()
	{
		num_meshes = 0;
		meshes = nullptr;
		skeleton_parent = nullptr;
		file_name = nullptr;
		flags = 0;
		num_dynamic_lods = static_cast<U32>(-1);
	}
};

// A part's mesh: the file's name, its description for the component, and
// which part it is.
struct BodyPartMesh
{
	TString<128> name;
	DeformPartMeshDesc desc;
	int type;
};

// An accessory: its model and the hardpoints that connect it to the body.
struct Accessory
{
	// What a costume's accessory names.
	void set(const accessory* source)
	{
		mesh = source->get_mesh();
		characterHardpoint = source->get_character_hardpoint();
		accessoryHardpoint = source->get_accessory_hardpoint();
	}

	// The model loaded and connected to the part of the body that has the
	// character hardpoint (a warning when that fails, also when the body has
	// no such hardpoint).
	INSTANCE_INDEX attach(INSTANCE_INDEX root)
	{
		INSTANCE_INDEX instance = LoadModelInstance(mesh, DALib::Data, nullptr, 0, &materials, nullptr, nullptr);
		INSTANCE_INDEX part = -1;
		int result = -1;
		if (FindHardpoint(root, characterHardpoint, part))
		{
			result = DALib::Hardpoint->connect(part, PartName(characterHardpoint), instance,
				PartName(accessoryHardpoint));
		}
		if (result != 0)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
				"%s(%d) : *** WARNING: Accessory - connection failed! (%s)  acc_hp='%s'  obj_hp='%s'\n", __FILE__,
				__LINE__, mesh.data, accessoryHardpoint.data, characterHardpoint.data);
		}
		return instance;
	}

	TString<128> mesh;
	TString<64> accessoryHardpoint;
	TString<64> characterHardpoint;
	std::vector<Archetype::MaterialLibRef> materials;	// (empty)
};

// The parts of a body (at most 8; the body itself comes first).
struct BodyDesc : public DeformDesc
{
	enum
	{
		MAX_PARTS = 8
	};

	BodyDesc(const Costume& costume)
	{
		num_parts = 0;
		parts = partDescs;
		add_part(0, costume.body);
		add_part(1, costume.head);
		add_part(2, costume.leftHand);
		add_part(3, costume.rightHand);
	}

	// A part of a costume (type 0: the body, 1: the head, 2 / 3: the hands;
	// id 0: none).
	void add_part(int type, unsigned long id)
	{
		const CostumeDescriptions* costumes = GetCostumeDescriptions();
		if (id != 0)
			add(type, costumes->get_part_mesh(type, id));
	}

	// A part added while there is room; the body in front of the others.
	void add(int type, const char* mesh)
	{
		if (num_parts < MAX_PARTS)
		{
			int index = num_parts;
			num_parts++;
			if (type == 0 && index != 0)
			{
				shift();
				index = 0;
			}
			set(index, type, mesh);
		}
	}

	// A part of one mesh, its file in the data file system (the high levels
	// of detail skipped).
	void set(int index, int type, const char* mesh)
	{
		meshes[index].name = mesh;
		meshes[index].desc.mesh_parent = DALib::Data;
		meshes[index].desc.mesh_name = meshes[index].name.data;
		partDescs[index].meshes = &meshes[index].desc;
		partDescs[index].num_meshes = 1;
		partDescs[index].skeleton_parent = nullptr;
		partDescs[index].file_name = nullptr;
		partDescs[index].flags = DPD_SKIP_HIGH_LODS;
		meshes[index].type = type;
	}

	// Every part one place on (the last dropped), the pointers into the
	// copies set again.
	void shift()
	{
		for (int i = MAX_PARTS - 1; i > 0; i--)
		{
			meshes[i].name = meshes[i - 1].name;
			meshes[i].type = meshes[i - 1].type;
			meshes[i].desc = meshes[i - 1].desc;
			partDescs[i] = partDescs[i - 1];
			partDescs[i].meshes = &meshes[i].desc;
			meshes[i].desc.mesh_name = meshes[i].name.data;
		}
	}

	// The deformable of the parts (nullptr: none, or it failed).
	HANDLE create() const
	{
		HANDLE handle = nullptr;
		if (num_parts != 0)
		{
			MaterialLibEntry* libs[MAX_PARTS];
			for (int i = 0; i < num_parts; i++)
				libs[i] = MaterialLib_Load(parts[i].meshes->mesh_name, true, -1);
			GENRESULT result = DALib::Deform->create(handle, *this, nullptr, nullptr, nullptr);
			if (result != GR_OK)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
					"%s(%d) : *** WARNING: BodyDesc - failed to create deformable with %d parts\n", __FILE__,
					__LINE__, num_parts);
				handle = nullptr;
			}
			for (int i = 0; i < num_parts; i++)
				MaterialLib_Release(&libs[i]);
		}
		return handle;
	}

	BodyPartDesc partDescs[MAX_PARTS];
	BodyPartMesh meshes[MAX_PARTS];
};

struct EngineCharacter
{
	enum
	{
		MAX_ACCESSORIES = 4,
		MAX_SCRIPTS = 4
	};

	EngineCharacter() : deformable(nullptr), timeScale(1.0f)
	{
		for (int i = 0; i < MAX_SCRIPTS; i++)
			scripts[i] = -1;
	}

	~EngineCharacter()
	{
		destroy();
	}

	bool is_valid() const
	{
		return deformable != nullptr;
	}

	// Its motions stopped.
	void stop()
	{
		if (deformable != nullptr)
		{
			DALib::Deform->stop_motion(deformable);
			for (int i = 0; i < MAX_SCRIPTS; i++)
			{
				if (scripts[i] != -1)
				{
					scriptNames[i] = "";
					scripts[i] = -1;
				}
			}
		}
	}

	void destroy()
	{
		stop();
		for (int i = 0; i < MAX_ACCESSORIES; i++)
			accessories[i].release();
		if (deformable != nullptr)
		{
			DALib::Deform->destroy(deformable);
			deformable = nullptr;
		}
	}

	// The body's root instance (-1: none).
	INSTANCE_INDEX get_root() const
	{
		INSTANCE_INDEX root = -1;
		if (deformable != nullptr)
			DALib::Deform->get_root(deformable, root);
		return root;
	}

	// The root's transform.
	Transform get_transform() const
	{
		return DALib::Engine->get_transform(get_root());
	}

	// No motion runs.
	bool is_idle() const
	{
		U32 count = 0;
		DALib::Deform->get_num_active_scripts(deformable, count);
		return count == 0;
	}

	// Made from a costume (false: no body); accessories past the fourth are
	// left out.
	bool create(const Costume& costume)
	{
		destroy();

		BodyDesc body(costume);
		deformable = body.create();

		const CostumeDescriptions* costumes = GetCostumeDescriptions();
		for (int i = 0; i < costume.accessories; i++)
		{
			if (i >= MAX_ACCESSORIES)
				break;
			const accessory* found = costumes->find_accessory(costume.accessory[i]);
			if (found != nullptr)
			{
				Accessory desc;
				desc.set(found);
				accessories[i].instance = desc.attach(get_root());
				const std::list<std::string>& materials = found->get_materials();
				if (!materials.empty())
					accessories[i].load_materials(materials.begin()->c_str(), nullptr);
			}
		}
		return deformable != nullptr;
	}

	void set_floor_height(float height)
	{
		if (deformable != nullptr)
			DALib::Deform->set_floor_height(deformable, height);
	}

	void set_position(const Vector& position)
	{
		DALib::Deform->set_position(deformable, position);
	}

	void set_orientation(const Matrix& orientation)
	{
		DALib::Deform->set_orientation(deformable, orientation);
	}

	// Its motions moved on; the script names forgotten once none is left.
	void update(float dt)
	{
		if (deformable != nullptr)
		{
			dt *= timeScale;
			DALib::Anim->update_instance(get_root(), dt);
			DALib::Engine->update_instance(get_root(), 0, dt);
			if (is_idle())
			{
				for (int i = 0; i < MAX_SCRIPTS; i++)
				{
					scriptNames[i] = "";
					scripts[i] = -1;
				}
			}
		}
	}

	// A motion of the character's script sets started in a free slot (true:
	// it runs; false with all four slots taken).
	bool play(const char* name, float start, float transition, float scale, unsigned int flags)
	{
		int result = -1;
		transform = get_transform();
		if (name != nullptr && *name != 0)
		{
			int slot = -1;
			for (int i = 0; i < MAX_SCRIPTS; i++)
			{
				if (scripts[i] == -1)
				{
					slot = i;
					break;
				}
			}
			if (slot == -1)
				return false;
			scriptNames[slot] = name;
			SCRIPT_SET_ARCH set = CharacterInfo_GetManager()->load_scripts(scriptNames[slot]);
			result = DALib::Deform->start_motion(deformable, scripts[slot], set, name, start, transition, scale, 1.0f,
				flags, -1.0f, nullptr);
			if (result != 0)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
					"%s(%d) : *** WARNING: failed to play character animation '%s'\n", __FILE__, __LINE__, name);
			}
		}
		return result == 0;
	}

	// Moved on by a time, in steps of a fifth of a second at most.
	void advance(float time)
	{
		while (time > 0.0f)
		{
			float dt = time < 0.2f ? time : 0.2f;
			update(dt);
			time -= dt;
		}
	}

	HANDLE deformable;							// (nullptr: none)
	ObjectHandle accessories[MAX_ACCESSORIES];
	TString<128> scriptNames[MAX_SCRIPTS];		// the motions started
	int scripts[MAX_SCRIPTS];					// (-1: none)
	float timeScale;							// (1)
	Transform transform;						// the root's, kept by play
};

#endif // LANCER_INTERFACE_ENGINECHARACTER_H
