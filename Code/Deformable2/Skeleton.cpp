#include "Skeleton.h"

#include <ReadFile/FileSys_Utility.h>	// read_type

/*
 * Skeleton.cpp
 *
 * deformable2.dll - skeleton archetypes and instances.
 */

//--------------------------------------------------------------------------//
// BoneInstance
//--------------------------------------------------------------------------//

void BoneInstance::update(const Transform& world_to_root)
{
	skin = world_to_root * (transform * arch->bone_to_root);
}

//--------------------------------------------------------------------------//
// SkeletonArchetype
//--------------------------------------------------------------------------//

SkeletonArchetype::~SkeletonArchetype(void)
{
	// (The shipped destructor releases the invalid index of what did not load
	// as well.)
	for (const BoneArchetype& bone : bones)
	{
		if (bone.arch != INVALID_ARCHETYPE_INDEX)
		{
			ENG->release_archetype(bone.arch);
		}
	}

	if (root != INVALID_ARCHETYPE_INDEX)
	{
		ENG->release_archetype(root);
	}
}

bool SkeletonArchetype::load(const char* name, IFileSystem* file)
{
	WIN32_FIND_DATA found;
	HANDLE search;

	if ((search = file->FindFirstFile("*.3db", &found)) != INVALID_HANDLE_VALUE)
	{
		do
		{
			COMPTR<IFileSystem> bone_file;
			DAFILEDESC desc(found.cFileName);
			desc.hFindFirst = search;

			if (SUCCEEDED(file->CreateInstance(&desc, bone_file)))
			{
				BoneArchetype bone;

				BOOL in_dir = bone_file->SetCurrentDirectory("DFMSkeleton");
				HRESULT hr = read_type(bone_file, "Bone to root", &bone.bone_to_root);
				if (in_dir)
				{
					// As shipped: it is the model that is sent up a directory,
					// the file of the bone stays in "DFMSkeleton".
					file->SetCurrentDirectory("..");
				}

				if (SUCCEEDED(hr))
				{
					bone.arch = ENG->create_archetype(found.cFileName, bone_file);
					bones.push_back(bone);
				}
			}
		} while (file->FindNextFile(search, &found));

		file->FindClose(search);
	}

	// The parts of the compound are looked for in the model itself.
	IComponentFactory* search_path = NULL;
	ENG->get_search_path2(&search_path);
	ENG->set_search_path2(file);

	root = ENG->create_archetype(name, file);

	ENG->set_search_path2(search_path);
	if (search_path)
	{
		search_path->Release();
	}

	return (root != INVALID_ARCHETYPE_INDEX);
}

S32 SkeletonArchetype::add_ref(void)
{
	return ++ref_cnt;
}

S32 SkeletonArchetype::release(void)
{
	S32 result = --ref_cnt;
	if (result <= 0)
	{
		delete this;
	}
	return result;
}

//--------------------------------------------------------------------------//
// SkeletonInstance
//--------------------------------------------------------------------------//

static BOOL32 __cdecl create_instance_callback(INSTANCE_INDEX inst_index, ARCHETYPE_INDEX arch_index, void* context)
{
	return ((SkeletonInstance*)context)->on_create_instance(inst_index, arch_index);
}

// The engine instance 'inst_index' is bone number 'bone'.
BoneInstance* SkeletonInstance::attach(int bone, INSTANCE_INDEX inst_index)
{
	BoneInstance* b = &bones[bone];

	b->tracked = (bone == 0);
	b->arch = &arch->bones[bone];
	ENG->set_instance_handler(inst_index, b);

	return b;
}

// Called for every instance the engine creates while it instances the
// compound of the skeleton. The parts come in the order of the bones.
bool SkeletonInstance::on_create_instance(INSTANCE_INDEX inst_index, ARCHETYPE_INDEX arch_index)
{
	bool result = false;

	for (int i = next_bone; i < arch->num_bones(); i++)
	{
		result = (arch->bones[i].arch == arch_index);
		if (result)
		{
			next_bone = i;
			result = (attach(next_bone, inst_index) != NULL);
			next_bone++;
			break;
		}
	}

	return result;
}

bool SkeletonInstance::create(SkeletonArchetype* _arch)
{
	arch = _arch;

	// (The shipped code allocates no bone for a skeleton without bones and
	// reads the root of the part out of the empty array.)
	bones.resize(arch->num_bones() > 0 ? arch->num_bones() : 1);

	set_create_instance_callback(create_instance_callback, this);
	INSTANCE_INDEX inst = ENG->create_instance2(arch->root, NULL);
	set_create_instance_callback(NULL, NULL);

	if (inst != INVALID_INSTANCE_INDEX)
	{
		// bones that are not parts of the compound get instances of their own
		for (int i = 0; i < arch->num_bones(); i++)
		{
			if (bones[i].index == INVALID_INSTANCE_INDEX)
			{
				INSTANCE_INDEX bone_inst = ENG->create_instance2(arch->bones[i].arch, NULL);
				if (bone_inst != INVALID_INSTANCE_INDEX)
				{
					BoneInstance* b = attach(i, bone_inst);
					b->tracked = true;
				}
			}
		}
	}

	return true;
}

void SkeletonInstance::get_loose_instances(std::vector<INSTANCE_INDEX>& out) const
{
	for (const BoneInstance& b : bones)
	{
		if (b.index != INVALID_INSTANCE_INDEX && ENG->get_instance_parent(b.index) == INVALID_INSTANCE_INDEX)
		{
			out.push_back(b.index);
		}
	}
}

S32 SkeletonInstance::add_ref(void)
{
	return ++ref_cnt;
}

S32 SkeletonInstance::release(void)
{
	S32 result = --ref_cnt;
	if (result <= 0)
	{
		delete this;
	}
	return result;
}
