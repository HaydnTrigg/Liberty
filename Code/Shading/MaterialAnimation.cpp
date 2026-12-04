#include <DACOM.h>

#include "MaterialAnimation.h"

#include <windows.h>
#include <string.h>

#include <list>

#include <ReadFile/FileSys.h>				// IFileSystem, DAFILEDESC

/*
 * MaterialAnimation.cpp
 *
 * shading.dll - the DACOM "MaterialAnimation" component.
 *
 * Ported from the shipped shading.dll. An animation file system holds one
 * directory per animation under "MaterialAnim"; each directory carries the
 * MACount / MAFlags / MADeltas / MAKeys files read into an MA_DATA.
 */

#define MATERIAL_ANIM_DIRECTORY		"MaterialAnim"

//--------------------------------------------------------------------------//
// MaterialAnimData - IMAData
//--------------------------------------------------------------------------//

struct MaterialAnimData final : public IMAData
{
	explicit MaterialAnimData(U32 _crc) :
		crc(_crc),
		data{},
		ref_count(1)
	{
	}

	~MaterialAnimData()
	{
		delete[] data.deltas;
		delete[] data.keys;
	}

	DEFMETHOD(QueryInterface)(const C8* interface_name, void** instance) override
	{
		if (strcmp(IID_IMAData, interface_name) == 0)
		{
			AddRef();
			*instance = static_cast<IMAData*>(this);
			return GR_OK;
		}

		*instance = nullptr;
		return GR_INTERFACE_UNSUPPORTED;
	}

	DEFMETHOD_(U32, AddRef)(void) override
	{
		return ++ref_count;
	}

	DEFMETHOD_(U32, Release)(void) override
	{
		if (ref_count != 0)
		{
			ref_count--;
		}

		if (ref_count == 0)
		{
			ref_count = 1;
			delete this;
			return 0;
		}
		return ref_count;
	}

	MA_DATA* get_data(void) override
	{
		return &data;
	}

	U32* get_crc(U32* out_crc) override
	{
		*out_crc = crc;
		return out_crc;
	}

	U32		crc;
	MA_DATA	data;
	U32		ref_count;
};

//--------------------------------------------------------------------------//
// MaterialAnimInstance - IMAInstance
//--------------------------------------------------------------------------//

struct MaterialAnimInstance final : public IMAInstance
{
	// Every live instance, in creation order; update(MAT_ANIM_ALL_LIBRARIES)
	// walks this list.
	static MaterialAnimInstance*	first;
	static MaterialAnimInstance*	last;
	static U32						count;

	MaterialAnimInstance() :
		animation(nullptr),
		time(0.0f),
		frame(0),
		next(nullptr),
		prev(last),
		ref_count(1)
	{
		if (last != nullptr)
		{
			last->next = this;
		}
		else
		{
			first = this;
		}
		last = this;
		count++;
	}

	~MaterialAnimInstance()
	{
		if (prev != nullptr)
		{
			prev->next = next;
		}
		else
		{
			first = next;
		}

		if (next != nullptr)
		{
			next->prev = prev;
		}
		else
		{
			last = prev;
		}
		count--;

		if (animation != nullptr)
		{
			animation->Release();
			animation = nullptr;
		}
	}

	DEFMETHOD(QueryInterface)(const C8* interface_name, void** instance) override
	{
		if (strcmp(IID_IMAInstance, interface_name) == 0)
		{
			AddRef();
			*instance = static_cast<IMAInstance*>(this);
			return GR_OK;
		}

		*instance = nullptr;
		return GR_INTERFACE_UNSUPPORTED;
	}

	DEFMETHOD_(U32, AddRef)(void) override
	{
		return ++ref_count;
	}

	DEFMETHOD_(U32, Release)(void) override
	{
		if (ref_count != 0)
		{
			ref_count--;
		}

		if (ref_count == 0)
		{
			ref_count = 1;
			delete this;
			return 0;
		}
		return ref_count;
	}

	MA_DATA* get_data(void) override
	{
		return animation->get_data();
	}

	GENRESULT reset(void) override
	{
		frame = 0;
		time = 0.0f;
		return GR_OK;
	}

	/*
	 * Advances the frame time, stepping (and wrapping) through the frames the
	 * time has passed.
	 */
	void update(float dt) override
	{
		if (animation == nullptr || dt <= 0.0f)
		{
			return;
		}

		const MA_DATA* data = get_data();
		if (data->frame_count == 0)
		{
			return;
		}

		time += dt;
		while (time > data->deltas[frame].duration)
		{
			time -= data->deltas[frame].duration;
			if (++frame >= data->frame_count)
			{
				frame = 0;
			}
		}
	}

	bool get_transform(float* out_matrix) override
	{
		if (out_matrix == nullptr)
		{
			return false;
		}

		for (U32 i = 0; i < 16; i++)
		{
			out_matrix[i] = (i % 5 == 0) ? 1.0f : 0.0f;
		}

		const MA_DATA* data = animation->get_data();

		MA_KEY key = {};
		if (frame != 0)
		{
			key = data->keys[frame - 1];
		}

		const MA_DELTA& delta = data->deltas[frame];
		out_matrix[2] = delta.u_offset * time + key.u_offset;
		out_matrix[6] = delta.v_offset * time + key.v_offset;
		out_matrix[0] = delta.u_scale * time + key.u_scale + 1.0f;
		out_matrix[5] = delta.v_scale * time + key.v_scale + 1.0f;
		return true;
	}

	IMAData*				animation;
	float					time;		// time into the current frame
	U32						frame;
	MaterialAnimInstance*	next;
	MaterialAnimInstance*	prev;
	U32						ref_count;
};

MaterialAnimInstance*	MaterialAnimInstance::first = nullptr;
MaterialAnimInstance*	MaterialAnimInstance::last = nullptr;
U32						MaterialAnimInstance::count = 0;

//--------------------------------------------------------------------------//
// Loading
//--------------------------------------------------------------------------//

// The set of animations returned by load_library; each entry holds a reference.
typedef std::list<IMAData*> ANIMATION_SET;

static HANDLE open_child(IFileSystem* IFS, const char* name)
{
	DAFILEDESC desc(name);
	return IFS->OpenChild(&desc);
}

static void read_u32(IFileSystem* IFS, const char* name, U32* out_value)
{
	HANDLE file = open_child(IFS, name);
	if (file == INVALID_HANDLE_VALUE)
	{
		return;
	}

	U32 value;
	DWORD bytes_read = 0;
	if (IFS->ReadFile(file, &value, sizeof(value), &bytes_read, 0) && bytes_read == sizeof(value))
	{
		*out_value = value;
	}
	IFS->CloseHandle(file);
}

/*
 * Reads one animation directory. Missing files leave the data empty; this
 * never fails.
 */
static GENRESULT load_animation_data(IFileSystem* IFS, MA_DATA* data)
{
	read_u32(IFS, "MACount", &data->frame_count);
	if (data->frame_count == 0)
	{
		return GR_OK;
	}

	read_u32(IFS, "MAFlags", &data->flags);

	HANDLE deltas_file = open_child(IFS, "MADeltas");
	if (deltas_file != INVALID_HANDLE_VALUE)
	{
		const U32 delta_count = data->frame_count;
		data->deltas = new MA_DELTA[delta_count];

		DWORD bytes_read;
		IFS->ReadFile(deltas_file, data->deltas, delta_count * sizeof(MA_DELTA), &bytes_read, 0);
		IFS->CloseHandle(deltas_file);
	}

	if (data->frame_count > 1)
	{
		HANDLE keys_file = open_child(IFS, "MAKeys");
		if (keys_file != INVALID_HANDLE_VALUE)
		{
			const U32 key_count = data->frame_count - 1;
			data->keys = new MA_KEY[key_count];

			DWORD bytes_read;
			IFS->ReadFile(keys_file, data->keys, key_count * sizeof(MA_KEY), &bytes_read, 0);
			IFS->CloseHandle(keys_file);
		}
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// MaterialAnimation
//--------------------------------------------------------------------------//

MaterialAnimation::~MaterialAnimation()
{
	for (std::map<U32, IMAData*>::value_type& it : animations)
	{
		if (it.second != nullptr)
		{
			it.second->Release();
		}
	}
	animations.clear();
}

/*
 * One-time initialization, driven by the DACOM factory.
 */
GENRESULT MaterialAnimation::init(AGGDESC* info)
{
	return GR_OK;
}

//--------------------------------------------------------------------------//
// IMatAnimLibrary
//--------------------------------------------------------------------------//

/*
 * Each animation directory is opened as a child file system (by name, through
 * the search handle) and loaded into a new IMAData, which replaces any loaded
 * animation of the same name. As in the shipped code the search handle is not
 * closed: it is handed to the child file systems.
 */
HMATANIMLIBRARY MaterialAnimation::load_library(IFileSystem* IFS)
{
	ANIMATION_SET* set = nullptr;

	if (!IFS->SetCurrentDirectory(MATERIAL_ANIM_DIRECTORY))
	{
		return nullptr;
	}

	WIN32_FIND_DATA find_data;
	HANDLE search = IFS->FindFirstFile("*.*", &find_data);
	if (search != INVALID_HANDLE_VALUE)
	{
		do
		{
			if ((find_data.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) == 0 || find_data.cFileName[0] == '.')
			{
				continue;
			}

			const U32 crc = DACOM_CRC::GetCRC32(find_data.cFileName);
			MaterialAnimData* animation = new MaterialAnimData(crc);

			DAFILEDESC desc(find_data.cFileName);
			desc.hFindFirst = search;

			IFileSystem* animation_fs = nullptr;
			if (IFS->CreateInstance(&desc, (void**)&animation_fs) >= GR_OK)
			{
				if (load_animation_data(animation_fs, animation->get_data()) >= GR_OK)
				{
					if (set == nullptr)
					{
						set = new ANIMATION_SET;
					}

					IMAData*& loaded = animations[crc];
					if (loaded != animation)
					{
						if (loaded != nullptr)
						{
							loaded->Release();
						}
						loaded = animation;
						animation->AddRef();
					}

					animation->AddRef();
					set->push_back(animation);
				}

				animation_fs->Release();
			}

			animation->Release();
		}
		while (IFS->FindNextFile(search, &find_data));
	}

	IFS->SetCurrentDirectory("..");
	return reinterpret_cast<HMATANIMLIBRARY>(set);
}

/*
 * Unloads every animation of the set by name (whichever IMAData is currently
 * loaded under that name) and frees the set.
 */
void MaterialAnimation::free_library(HMATANIMLIBRARY library)
{
	if (library == nullptr || library == MAT_ANIM_ALL_LIBRARIES)
	{
		return;
	}

	ANIMATION_SET* set = reinterpret_cast<ANIMATION_SET*>(library);

	for (IMAData* animation : *set)
	{
		U32 crc;
		animation->get_crc(&crc);

		std::map<U32, IMAData*>::iterator it = animations.find(crc);
		if (it != animations.end())
		{
			if (it->second != nullptr)
			{
				it->second->Release();
			}
			animations.erase(it);
		}
	}

	for (IMAData* animation : *set)
	{
		if (animation != nullptr)
		{
			animation->Release();
		}
	}

	delete set;
}

GENRESULT MaterialAnimation::create_instance(HMATANIMLIBRARY library, const CRCString* name, IMAInstance** out_instance)
{
	std::map<U32, IMAData*>::iterator it = animations.find(name->CRC);
	if (it == animations.end())
	{
		return GR_GENERIC;
	}

	MaterialAnimInstance* instance = new MaterialAnimInstance;
	instance->animation = it->second;
	if (instance->animation != nullptr)
	{
		instance->animation->AddRef();
	}

	*out_instance = instance;
	return GR_OK;
}

GENRESULT MaterialAnimation::update(HMATANIMLIBRARY library, float dt)
{
	if (library == MAT_ANIM_ALL_LIBRARIES)
	{
		for (MaterialAnimInstance* instance = MaterialAnimInstance::first; instance != nullptr; instance = instance->next)
		{
			instance->update(dt);
		}
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// IAggregateComponent
//--------------------------------------------------------------------------//

/*
 * Nothing to do: the shipped Initialize simply returns GR_OK.
 */
GENRESULT MaterialAnimation::Initialize(void)
{
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (Shading/DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_materialAnimationFactory = nullptr;

extern "C"
{
	/*
	 * Registers the MaterialAnimation component factory with the component manager.
	 */
	void Register_MaterialAnimation()
	{
		g_materialAnimationFactory = RegisterComponentFactory<DAComponentAggregate<MaterialAnimation>>(DACOM_LIBRARY_NAME, CLSID_MaterialAnimation, DACOM_LOW_PRIORITY);
	}

	/*
	 * Unregisters the MaterialAnimation component factory.
	 */
	void Shutdown_MaterialAnimation()
	{
		if (g_materialAnimationFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_materialAnimationFactory, CLSID_MaterialAnimation);
			g_materialAnimationFactory = nullptr;
		}
	}
}
