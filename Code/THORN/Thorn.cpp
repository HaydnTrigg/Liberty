#include <DACOM.h>
#include <TSmartPointer.h>

#include "Thorn.h"
#include "ThornInterface.h"
#include "ThornEntity.h"
#include "ThornEvents.h"
#include "LuaScriptParser.h"

#include <ReadFile/FileSys.h>

#include <list>
#include <map>
#include <set>
#include <string>
#include <vector>

/*
 * Thorn.cpp
 *
 * The script engine component (IScriptEngine / IScriptControl /
 * IGeoTransformControl): it keeps the entities and the events of one script,
 * plays the script (start / update / stop) and reads and writes it through a
 * ScriptFileReader / ScriptFileWriter.
 *
 * Playing a script: the events wait on a list in the order of their times.
 * An update starts the ones whose time has come - bringing the script to the
 * time of each one first - and then updates the running events, entity by
 * entity and, for one entity, in the order of the event types. An event that
 * refers to a second entity comes after the events of that entity.
 *
 * What differs from the shipped DLL:
 *   - save_script without a name, or to a file that cannot be made, fails
 *     (the shipped code uses the file it did not get), and the calls that
 *     take a name or a component fail without one.
 *   - The camera of a script with one camera and one monitor is set from an
 *     event that is given back afterwards (the shipped code leaks it).
 */

//--------------------------------------------------------------------------//
// Sorting events
//--------------------------------------------------------------------------//
//
// The order of events that are equal as far as a sort is concerned (the same
// time, the same type) is what the sort of the C++ library of the shipped DLL
// leaves, and that sort is not stable: sixteen elements and fewer are sorted
// by insertion, more by a quicksort around the median of the first, the
// middle and the last element. This is that sort, so that the events of a
// script start and update in the order they always did.

typedef std::vector<ScriptEvent*> EventList;

static const int K_SORT_MAX = 16;

template <class Less>
static ScriptEvent* median(ScriptEvent* x, ScriptEvent* y, ScriptEvent* z, Less less)
{
	if (less(x, y))
	{
		return less(y, z) ? y : less(x, z) ? z : x;
	}

	return less(x, z) ? x : less(y, z) ? z : y;
}

// Moves a value down from 'last' to behind the last element that is not
// greater.
template <class Less>
static void insert_sorted(ScriptEvent** first, ScriptEvent** last, ScriptEvent* value, Less less)
{
	ScriptEvent** hole = last;

	while (hole != first && less(value, hole[-1]))
	{
		hole[0] = hole[-1];
		hole--;
	}

	*hole = value;
}

template <class Less>
static ScriptEvent** partition_events(ScriptEvent** first, ScriptEvent** last, ScriptEvent* pivot, Less less)
{
	for (;; ++first)
	{
		while (less(*first, pivot))
		{
			++first;
		}

		do
		{
			--last;
		} while (less(pivot, *last));

		if (last <= first)
		{
			return first;
		}

		std::swap(*first, *last);
	}
}

template <class Less>
static void quick_sort_events(ScriptEvent** first, ScriptEvent** last, Less less)
{
	while (K_SORT_MAX < last - first)
	{
		ScriptEvent** middle = partition_events(first, last, median(*first, first[(last - first) / 2], last[-1], less), less);

		if (last - middle <= middle - first)
		{
			quick_sort_events(middle, last, less);
			last = middle;
		}
		else
		{
			quick_sort_events(first, middle, less);
			first = middle;
		}
	}
}

template <class Less>
static void sort_events(EventList& events, Less less)
{
	if (events.empty())
	{
		return;
	}

	ScriptEvent** first = events.data();
	ScriptEvent** last = first + events.size();

	if (K_SORT_MAX < last - first)
	{
		quick_sort_events(first, last, less);
	}

	for (ScriptEvent** next = first + 1; next != last; ++next)
	{
		insert_sorted(first, next, *next, less);
	}
}

// orders the events of a script by the time they start at
static bool event_time_less(ScriptEvent* a, ScriptEvent* b)
{
	return a && b && a->time < b->time;
}

// orders the running events by their type: that is the order they are updated in
static bool event_type_less(ScriptEvent* a, ScriptEvent* b)
{
	return a && b && a->type < b->type;
}

//--------------------------------------------------------------------------//
// ScriptEngine
//--------------------------------------------------------------------------//

struct ScriptEngine : public IScriptEngine, public IGeoTransformControl, public IScriptControl
{
	BEGIN_DACOM_MAP_INBOUND(ScriptEngine)
	DACOM_INTERFACE_ENTRY2(IID_IScriptEngine, IScriptEngine)
	DACOM_INTERFACE_ENTRY2(IID_IGeoTransformControl, IGeoTransformControl)
	DACOM_INTERFACE_ENTRY2(IID_IScriptControl, IScriptControl)
	END_DACOM_MAP()

	ScriptEngine(void);
	~ScriptEngine(void);

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(AGGDESC* desc);

	// *** IComponentFactory methods ***

	DEFMETHOD(CreateInstance)(DACOMDESC* descriptor, void** instance) override;

	// *** IScriptEngine methods ***

	DEFMETHOD(read_script_file)(IFileSystem* file) override;
	DEFMETHOD(write_script_file)(IFileSystem* file) override;
	DEFMETHOD_(U32, get_entity_count)(void) override;
	DEFMETHOD_(S32, get_entity_id)(U32 index) override;
	DEFMETHOD_(const ThornEntity*, get_entity_data_by_index)(U32 index) override;
	DEFMETHOD_(const ThornEntity*, get_entity_data)(S32 entity_id) override;
	DEFMETHOD(get_entity_position)(S32 entity_id, Vector& position) override;
	DEFMETHOD(get_entity_orientation)(S32 entity_id, Matrix& orientation) override;
	DEFMETHOD(bind_entity)(U32 index, IDAComponent* entityInterface) override;
	DEFMETHOD(release_entity)(U32 index) override;
	DEFMETHOD_(U32, get_event_count)(void) override;
	DEFMETHOD_(const ThornEvent*, get_event_data_by_index)(U32 index) override;
	DEFMETHOD_(const ThornEvent*, get_event_data)(S32 event_id) override;
	DEFMETHOD_(U32, get_duration)(void) override;
	DEFMETHOD(set_duration)(U32 newDuration) override;
	DEFMETHOD_(U32, get_current_time)(void) override;
	GENRESULT set_looping(bool state) override;
	DEFMETHOD_(ThornState, get_current_state)(void) override;
	DEFMETHOD(start)(U32 startTime) override;
	DEFMETHOD(stop)(void) override;
	DEFMETHOD(pause)(void) override;
	DEFMETHOD(resume)(U32 resumeTime) override;
	DEFMETHOD(update)(S32 deltaTime) override;
	DEFMETHOD_(U32, get_entity_user_value_count)(U32 entityIndex) override;
	DEFMETHOD_(const char*, get_entity_user_value_name)(U32 entityIndex, U32 propertyIndex) override;
	DEFMETHOD(get_entity_user_value)(U32 entityIndex, const char* propertyName, SINGLE& value) override;
	DEFMETHOD(set_entity_user_value)(U32 entityIndex, const char* propertyName, SINGLE value) override;
	DEFMETHOD_(U32, get_entity_user_string_count)(U32 entityIndex) override;
	DEFMETHOD_(const char*, get_entity_user_string_name)(U32 entityIndex, U32 propertyIndex) override;
	DEFMETHOD(get_entity_user_string)(U32 index, const char* propertyName, const char*& string) override;
	DEFMETHOD(set_entity_user_string)(U32 index, const char* propertyName, const char* string) override;
	DEFMETHOD(add_entity)(ThornEntity& entity, S32& entity_id) override;
	DEFMETHOD(remove_entity)(S32 entity_id) override;
	DEFMETHOD(set_entity_data)(U32 entity_id, ThornEntity& entity) override;
	DEFMETHOD(add_event)(ThornEvent& event, S32& event_id) override;
	DEFMETHOD(remove_event)(S32 event_id) override;
	DEFMETHOD(set_user_event_strings)(IUserEventStrings* strings) override;
	DEFMETHOD(set_script_reader)(ScriptFileReader* parser) override;
	DEFMETHOD(set_script_writer)(ScriptFileWriter* writer) override;
	DEFMETHOD(load_script)(const char* string) override;
	DEFMETHOD(save_script)(const char* string) override;

	// *** IGeoTransformControl methods ***

	DEFMETHOD(set_position)(const Vector& position) override;
	DEFMETHOD(set_orientation)(const Matrix& orientation) override;
	DEFMETHOD(get_position)(Vector& position) override;
	DEFMETHOD(get_orientation)(Matrix& orientation) override;

	// *** IScriptControl methods ***

	DEFMETHOD(start_script)(U32 startTime) override
	{
		return start(startTime);
	}

	DEFMETHOD(update_script)(S32 deltaTime) override
	{
		return update(deltaTime);
	}

	DEFMETHOD(stop_script)(void) override
	{
		return stop();
	}

	DEFMETHOD_(U32, get_script_duration)(void) override
	{
		return get_duration();
	}

protected:

	// the running events of one entity
	struct EventGroup
	{
		EventList	events;
		bool		visited = false;
	};

	typedef std::map<S32, EventGroup> EventGroupMap;

	// The entity of an id; NULL if there is none.
	ScriptEntity*	find_entity(U32 entity_id);

	// Forgets the script.
	void			reset(void);

	// Takes an event out of the script: stops it if it runs, and deletes it.
	EventList::iterator remove_event(EventList::iterator event);

	// Starts the pending events whose time lies in [from, to].
	void			start_events(U32 from, U32 to);

	// Starts events: brings the script to the time of each one first.
	GENRESULT		start_events(EventList::iterator first, EventList::iterator last);

	// Puts the running events in the order they have to be updated in.
	void			order_running_events(void);
	static void		add_group(EventGroupMap& groups, EventGroup& group, EventList& list);

	// Lets the controls that want it know how much time has passed.
	void			update_entities(U32 time);

	// Updates the running events; the ones that have ended are stopped.
	void			update_events(U32 time);

	void			stop_events(void);

	std::string					script_name;			// the file of load_script / save_script
	COMPTR<IUserEventStrings>	user_event_strings;
	U32							duration;				// ms
	U32							current_time;			// ms
	U32							update_time;			// the time the update in progress is heading for
	ThornState					state;
	bool						looping;
	Transform					scene;					// where the scene is in the space of the application
	Transform					scene_inverse;
	Axis						up;						// the "up" and
	Axis						front;					// the "front" of the scene entity
	U32							loop_time;
	U32							entity_count;			// the id the next entity gets
	ScriptEntityMap				entities;
	EventList					events;					// all events, by event_time
	EventList					pending_events;			// the ones that have not started yet
	EventList					running_events;			// the ones that have started and not ended
	std::list<SINGLE>			end_times;				// when the running events end
	std::list<ScriptEntity*>	updated_entities;		// the entities whose controls want an update per time step
	ScriptFileReader*			reader;					// what the application has given the engine to read
	ScriptFileWriter*			writer;					// and to write scripts with, if it has
};

// As shipped: a script without a scene entity has the X axis for both its
// "up" and its "front".
ScriptEngine::ScriptEngine(void)
{
	duration = 0;
	current_time = 0;
	update_time = 0;
	state = K_THORN_INVALID;
	looping = false;
	up = kXAxis;
	front = kXAxis;
	loop_time = 0;
	entity_count = 0;
	reader = NULL;
	writer = NULL;

	scene.set_identity();
	scene_inverse.set_identity();
}

ScriptEngine::~ScriptEngine(void)
{
	set_user_event_strings(NULL);

	reset();
}

GENRESULT ScriptEngine::init(AGGDESC* desc)
{
	unused(desc);

	return GR_OK;
}

// (IComponentFactory: the engine creates nothing.)
GENRESULT ScriptEngine::CreateInstance(DACOMDESC* descriptor, void** instance)
{
	unused(descriptor);
	unused(instance);

	return GR_OK;
}

ScriptEntity* ScriptEngine::find_entity(U32 entity_id)
{
	if (entity_id < entity_count)
	{
		const auto it = entities.find((S32)entity_id);

		if (it != entities.end())
		{
			return it->second;
		}
	}

	return NULL;
}

void ScriptEngine::reset(void)
{
	stop_events();

	updated_entities.clear();
	pending_events.clear();

	for (ScriptEvent* event : events)
	{
		delete event;
	}

	events.clear();

	for (const auto& entry : entities)
	{
		delete entry.second;
	}

	entities.clear();

	entity_count = 0;
	duration = 0;
	state = K_THORN_INVALID;
}

//--------------------------------------------------------------------------//
// Reading and writing
//--------------------------------------------------------------------------//

GENRESULT ScriptEngine::load_script(const char* string)
{
	COMPTR<IFileSystem> file;

	if (string)
	{
		script_name = string;

		DAFILEDESC desc(string);

		desc.dwDesiredAccess = GENERIC_READ;
		desc.dwShareMode = FILE_SHARE_READ;

		const GENRESULT result = DACOM_Acquire()->CreateInstance(&desc, file);

		if (result < GR_OK)
		{
			return result;
		}
	}

	return read_script_file(file);
}

GENRESULT ScriptEngine::read_script_file(IFileSystem* file)
{
	if (state != K_THORN_INVALID)
	{
		reset();
	}

	if (file == NULL)
	{
		return GR_OK;
	}

	GENRESULT result = GR_GENERIC;

	// a reader of the engine's own, unless the application has given it one
	LuaScriptParser* own_reader = NULL;
	ScriptFileReader* script_reader = reader;

	if (script_reader == NULL)
	{
		script_reader = own_reader = new LuaScriptParser;
	}

	if (script_reader->read(file) >= GR_OK)
	{
		duration = script_reader->get_duration();
		script_reader->parse(file, this, user_event_strings);
		state = K_THORN_READY;
		duration = script_reader->get_duration();

		sort_events(events, event_time_less);

		result = GR_OK;
	}

	delete own_reader;

	if (result >= GR_OK)
	{
		// a script with one camera and one monitor does not have to say that
		// the monitor shows that camera
		S32 monitor = 0;
		U32 monitors = 0;
		S32 camera = 0;
		U32 cameras = 0;

		for (const auto& entry : entities)
		{
			switch (entry.second->get_type())
			{
			case K_ENTITY_CAMERA:
				camera = entry.first;
				cameras++;
				break;

			case K_ENTITY_MONITOR:
				monitor = entry.first;
				monitors++;
				break;

			default:
				break;
			}
		}

		if (monitors == 1 && cameras == 1)
		{
			bool found = false;

			for (ScriptEvent* event : events)
			{
				if (event->type == K_EVENT_SET_CAMERA)
				{
					found = true;
					break;
				}
			}

			if (!found)
			{
				ThornEvent event;

				event.event_time = 0;
				event.event_type = K_EVENT_UNDEFINED;
				event.event_id = K_EVENT_INVALID_INDEX;
				event.entity_index1 = monitor;
				event.entity_index2 = camera;
				event.duration = 0;
				event.event_flags = 0;
				event.thorn_flags = 0;
				event.user_info = 0;
				event.param_curve = NULL;
				event.pcurve_period = -1;

				// (as the script reader makes its events)
				ScriptEvent* set_camera = create_script_event(K_EVENT_SET_CAMERA, event);
				S32 event_id;

				add_event(*set_camera->get_data(), event_id);

				delete set_camera;
			}
		}
	}

	return result;
}

GENRESULT ScriptEngine::save_script(const char* string)
{
	if (string == NULL)
	{
		return GR_GENERIC;
	}

	script_name = string;

	COMPTR<IFileSystem> file;
	DAFILEDESC desc(script_name.c_str());

	desc.dwCreationDistribution = CREATE_ALWAYS;
	desc.dwDesiredAccess = GENERIC_READ | GENERIC_WRITE;
	desc.dwShareMode = FILE_SHARE_READ;

	GENRESULT result = DACOM_Acquire()->CreateInstance(&desc, file);

	if (result >= GR_OK)
	{
		result = write_script_file(file);
	}

	return result;
}

GENRESULT ScriptEngine::write_script_file(IFileSystem* file)
{
	if (file == NULL)
	{
		return GR_GENERIC;
	}

	// keeps the file while it is written
	COMPTR<IFileSystem> script = file;

	// a writer of the engine's own, unless the application has given it one
	LuaScriptWriter own_writer;
	ScriptFileWriter* script_writer = writer ? writer : &own_writer;

	script_writer->set_entity_count((U32)entities.size());
	script_writer->set_event_count((U32)events.size());
	script_writer->set_duration(duration);

	return script_writer->write(file, this, user_event_strings);
}

GENRESULT ScriptEngine::set_script_reader(ScriptFileReader* parser)
{
	reader = parser;

	return GR_OK;
}

GENRESULT ScriptEngine::set_script_writer(ScriptFileWriter* new_writer)
{
	writer = new_writer;

	return GR_OK;
}

// As shipped: the engine counts two references on what it is given.
GENRESULT ScriptEngine::set_user_event_strings(IUserEventStrings* strings)
{
	if (user_event_strings)
	{
		user_event_strings->Release();
		user_event_strings = NULL;
	}

	user_event_strings = strings;

	if (user_event_strings)
	{
		user_event_strings->AddRef();
		return GR_OK;
	}

	return GR_GENERIC;
}

//--------------------------------------------------------------------------//
// Entities
//--------------------------------------------------------------------------//

U32 ScriptEngine::get_entity_count(void)
{
	return (U32)entities.size();
}

const ThornEntity* ScriptEngine::get_entity_data(S32 entity_id)
{
	ScriptEntity* entity = find_entity(entity_id);

	return entity ? entity->get_data() : NULL;
}

S32 ScriptEngine::get_entity_id(U32 index)
{
	if (index < entities.size())
	{
		return std::next(entities.begin(), index)->first;
	}

	return K_ENTITY_INVALID_INDEX;
}

const ThornEntity* ScriptEngine::get_entity_data_by_index(U32 index)
{
	if (index < entities.size())
	{
		return std::next(entities.begin(), index)->second->get_data();
	}

	return NULL;
}

// Where the script put the entity: what it has to begin with, not where it
// is now.
GENRESULT ScriptEngine::get_entity_position(S32 entity_id, Vector& position)
{
	ScriptEntity* entity = find_entity(entity_id);

	if (entity)
	{
		position = entity->initial_position;

		if (entity->scene)
		{
			position = *entity->scene * position;
		}

		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT ScriptEngine::get_entity_orientation(S32 entity_id, Matrix& orientation)
{
	ScriptEntity* entity = find_entity(entity_id);

	if (entity)
	{
		orientation = entity->initial_orientation;

		if (entity->scene)
		{
			orientation = entity->scene->get_orientation() * orientation;
		}

		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT ScriptEngine::set_entity_data(U32 entity_id, ThornEntity& entity)
{
	ScriptEntity* script_entity = find_entity(entity_id);

	if (script_entity)
	{
		script_entity->set_data(entity);
		return GR_OK;
	}

	return GR_GENERIC;
}

U32 ScriptEngine::get_entity_user_value_count(U32 entityIndex)
{
	unused(entityIndex);

	return 0;
}

const char* ScriptEngine::get_entity_user_value_name(U32 entityIndex, U32 propertyIndex)
{
	unused(entityIndex);
	unused(propertyIndex);

	return NULL;
}

GENRESULT ScriptEngine::get_entity_user_value(U32 entityIndex, const char* propertyName, SINGLE& value)
{
	unused(entityIndex);
	unused(propertyName);
	unused(value);

	return GR_GENERIC;
}

GENRESULT ScriptEngine::set_entity_user_value(U32 entityIndex, const char* propertyName, SINGLE value)
{
	unused(entityIndex);
	unused(propertyName);
	unused(value);

	return GR_GENERIC;
}

U32 ScriptEngine::get_entity_user_string_count(U32 entityIndex)
{
	ScriptEntity* entity = find_entity(entityIndex);

	return entity ? (U32)entity->user_strings.size() : 0;
}

const char* ScriptEngine::get_entity_user_string_name(U32 entityIndex, U32 propertyIndex)
{
	ScriptEntity* entity = find_entity(entityIndex);

	if (entity && propertyIndex < entity->user_strings.size())
	{
		return std::next(entity->user_strings.begin(), propertyIndex)->first.c_str();
	}

	return NULL;
}

GENRESULT ScriptEngine::get_entity_user_string(U32 index, const char* propertyName, const char*& string)
{
	ScriptEntity* entity = find_entity(index);

	if (entity && propertyName)
	{
		const auto found = entity->user_strings.find(propertyName);

		if (found != entity->user_strings.end())
		{
			string = found->second.c_str();
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

GENRESULT ScriptEngine::set_entity_user_string(U32 index, const char* propertyName, const char* string)
{
	ScriptEntity* entity = find_entity(index);

	if (entity && propertyName && string)
	{
		const auto found = entity->user_strings.find(propertyName);

		if (found != entity->user_strings.end())
		{
			found->second = string;
		}
		else
		{
			entity->user_strings.emplace(propertyName, string);
		}

		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT ScriptEngine::bind_entity(U32 index, IDAComponent* entityInterface)
{
	ScriptEntity* entity = find_entity(index);

	if (entity && entityInterface)
	{
		return entity->bind(entityInterface);
	}

	return GR_GENERIC;
}

GENRESULT ScriptEngine::release_entity(U32 index)
{
	ScriptEntity* entity = find_entity(index);

	if (entity)
	{
		entity->release();
		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT ScriptEngine::add_entity(ThornEntity& entity, S32& entity_id)
{
	ScriptEntity* script_entity;

	entity_id = K_ENTITY_INVALID_INDEX;

	switch (entity.m_entityType)
	{
	case K_ENTITY_COMPOUND:
	case K_ENTITY_DEFORMABLE:
		script_entity = new CompoundEntity(entity);
		updated_entities.push_back(script_entity);
		break;

	case K_ENTITY_CAMERA:
	case K_ENTITY_MONITOR:
		script_entity = new CameraEntity(entity);
		break;

	case K_ENTITY_LIGHT:
		script_entity = new LightEntity(entity);
		break;

	case K_ENTITY_SOUND:
		script_entity = new SoundEntity(entity);
		break;

	case K_ENTITY_MARKER:
	case K_ENTITY_HARDPOINT:
		script_entity = new MarkerEntity(entity);
		break;

	case K_ENTITY_MOTION_PATH:
		script_entity = new MotionPathEntity(entity);
		break;

	case K_ENTITY_SCENE:
		{
			// the scene says which way is up
			SceneEntity* scene_entity = new SceneEntity(entity);

			front = scene_entity->data.props.front;
			up = scene_entity->data.props.up;
			script_entity = scene_entity;
		}
		break;

	case K_ENTITY_SUB_SCENE:
		script_entity = new SceneEntity(entity);
		updated_entities.push_back(script_entity);
		break;

	case K_ENTITY_PSYS:
		script_entity = new PSysEntity(entity);
		updated_entities.push_back(script_entity);
		break;

	default:
		return GR_GENERIC;
	}

	script_entity->scene = &scene;
	script_entity->scene_up = &up;
	script_entity->scene_front = &front;

	entities.emplace((S32)entity_count, script_entity);
	entity_id = entity_count;
	entity_count++;

	if (state == K_THORN_INVALID)
	{
		state = K_THORN_READY;
	}

	return GR_OK;
}

GENRESULT ScriptEngine::remove_entity(S32 entity_id)
{
	ScriptEntity* script_entity = find_entity(entity_id);

	if (script_entity == NULL)
	{
		return GR_GENERIC;
	}

	// the events of the entity go with it
	EventList::iterator event = events.begin();

	while (event != events.end())
	{
		if ((*event)->entity1 == entity_id || (*event)->entity2 == entity_id)
		{
			event = remove_event(event);
		}
		else
		{
			++event;
		}
	}

	updated_entities.remove(script_entity);

	script_entity->release();
	delete script_entity;

	entities.erase(entity_id);

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Events
//--------------------------------------------------------------------------//

U32 ScriptEngine::get_event_count(void)
{
	return (U32)events.size();
}

const ThornEvent* ScriptEngine::get_event_data(S32 event_id)
{
	for (ScriptEvent* event : events)
	{
		if (event->id == event_id)
		{
			return event->get_data();
		}
	}

	return NULL;
}

const ThornEvent* ScriptEngine::get_event_data_by_index(U32 index)
{
	if (index < events.size())
	{
		return events[index]->get_data();
	}

	return NULL;
}

// As shipped: an event of a type there is none of is not added, but the call
// does not fail either.
GENRESULT ScriptEngine::add_event(ThornEvent& event, S32& event_id)
{
	event_id = K_EVENT_INVALID_INDEX;

	if (event.entity_index1 < 0 || !find_entity(event.entity_index1))
	{
		return GR_GENERIC;
	}

	if (event.entity_index2 >= 0)
	{
		if (!find_entity(event.entity_index2))
		{
			return GR_GENERIC;
		}
	}
	else
	{
		// some need a second entity
		switch (event.event_type)
		{
		case K_EVENT_SET_CAMERA:
		case K_EVENT_START_PATH_ANIMATION:
		case K_EVENT_ATTACH_ENTITY:
		case K_EVENT_CONNECT_HARDPOINTS:
		case K_EVENT_START_IK:
			return GR_GENERIC;

		default:
			break;
		}
	}

	ScriptEvent* script_event = create_script_event(event.event_type, event);

	if (script_event)
	{
		script_event->scene = &scene;
		script_event->scene_up = &up;
		script_event->scene_front = &front;

		// the events are kept in the order of their times
		EventList::iterator where;

		for (where = events.begin(); where != events.end(); ++where)
		{
			if ((*where)->time > script_event->time)
			{
				break;
			}
		}

		events.insert(where, script_event);
		event_id = script_event->id;
	}

	return GR_OK;
}

EventList::iterator ScriptEngine::remove_event(EventList::iterator event)
{
	ScriptEvent* script_event = *event;

	event = events.erase(event);

	EventList::iterator running = running_events.begin();

	while (running != running_events.end())
	{
		if (*running == script_event)
		{
			(*running)->stop(entities);
			running = running_events.erase(running);
		}
		else
		{
			++running;
		}
	}

	for (EventList::iterator pending = pending_events.begin(); pending != pending_events.end(); ++pending)
	{
		if (*pending == script_event)
		{
			pending_events.erase(pending);
			break;
		}
	}

	delete script_event;

	return event;
}

GENRESULT ScriptEngine::remove_event(S32 event_id)
{
	for (EventList::iterator event = events.begin(); event != events.end(); ++event)
	{
		if ((*event)->id == event_id)
		{
			remove_event(event);
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

//--------------------------------------------------------------------------//
// Playing
//--------------------------------------------------------------------------//

U32 ScriptEngine::get_duration(void)
{
	return duration;
}

GENRESULT ScriptEngine::set_duration(U32 newDuration)
{
	duration = newDuration;

	return GR_OK;
}

U32 ScriptEngine::get_current_time(void)
{
	return current_time;
}

GENRESULT ScriptEngine::set_looping(bool _looping)
{
	looping = _looping;

	return GR_OK;
}

ThornState ScriptEngine::get_current_state(void)
{
	return state;
}

GENRESULT ScriptEngine::resume(U32 resumeTime)
{
	return start(resumeTime);
}

GENRESULT ScriptEngine::start(U32 startTime)
{
	switch (state)
	{
	case K_THORN_READY:
	case K_THORN_STOPPED:
	case K_THORN_COMPLETE:
		current_time = 0;
		[[fallthrough]];

	case K_THORN_LOOPING:
		pending_events = events;
		break;

	case K_THORN_PAUSED:
		state = K_THORN_PLAYING;
		update(startTime);
		return GR_OK;

	default:
		break;
	}

	if (looping)
	{
		state = K_THORN_LOOPING;
		update(startTime - loop_time);
	}
	else
	{
		state = K_THORN_PLAYING;
		update(startTime);
	}

	return GR_OK;
}

GENRESULT ScriptEngine::stop(void)
{
	current_time = 0;
	pending_events = events;

	if (state == K_THORN_LOOPING)
	{
		loop_time = 0;
	}

	stop_events();

	state = K_THORN_STOPPED;

	return GR_OK;
}

GENRESULT ScriptEngine::pause(void)
{
	if (state >= K_THORN_PLAYING && state <= K_THORN_LOOPING)
	{
		state = K_THORN_PAUSED;
		return GR_OK;
	}

	return GR_GENERIC;
}

// As shipped: a paused script is updated like one that plays.
GENRESULT ScriptEngine::update(S32 deltaTime)
{
	S32 time = current_time + deltaTime;

	if (deltaTime < 0)
	{
		// going back: start over and play up to the new time
		if (time < 0)
		{
			time = 0;
		}

		stop_events();

		current_time = 0;
		pending_events = events;
	}

	update_time = time;

	if ((U32)time >= current_time && state >= K_THORN_PAUSED && state <= K_THORN_LOOPING)
	{
		start_events(current_time, time);

		// the events that end before the new time get their last update at the time they end
		std::list<SINGLE>::iterator end_time = end_times.begin();

		while (end_time != end_times.end() && *end_time < (SINGLE)time)
		{
			update_events((U32)(S64)*end_time);
			end_time = end_times.erase(end_time);
		}

		update_events(time);

		if (current_time > 0)
		{
			update_entities(current_time);
		}

		if ((U32)time > duration)
		{
			if (looping)
			{
				stop();
				loop_time = current_time;
				start(loop_time);

				return GR_OK;
			}

			stop_events();

			state = K_THORN_COMPLETE;
		}
	}

	return GR_OK;
}

void ScriptEngine::start_events(U32 from, U32 to)
{
	EventList::iterator first = pending_events.begin();

	while (first != pending_events.end() && (*first)->time < from)
	{
		++first;
	}

	if (first != pending_events.end() && (*first)->time <= to)
	{
		EventList::iterator last = first;

		while (last != pending_events.end() && (*last)->time <= to)
		{
			++last;
		}

		start_events(first, last);

		pending_events.erase(first, last);
	}
}

// Puts the events of a group on the list - behind the events of the entities
// they refer to, which have to be updated first.
void ScriptEngine::add_group(EventGroupMap& groups, EventGroup& group, EventList& list)
{
	if (group.visited)
	{
		return;
	}

	group.visited = true;

	sort_events(group.events, event_type_less);

	for (ScriptEvent* script_event : group.events)
	{
		if (script_event->entity2 != K_ENTITY_INVALID_INDEX)
		{
			const auto other = groups.find(script_event->entity2);

			if (other != groups.end())
			{
				add_group(groups, other->second, list);
			}
		}

		list.push_back(script_event);
	}
}

void ScriptEngine::order_running_events(void)
{
	EventGroupMap groups;

	for (ScriptEvent* script_event : running_events)
	{
		groups[script_event->entity1].events.push_back(script_event);
	}

	running_events.clear();

	for (auto& group : groups)
	{
		add_group(groups, group.second, running_events);
	}
}

GENRESULT ScriptEngine::start_events(EventList::iterator first, EventList::iterator last)
{
	GENRESULT result = GR_OK;
	std::set<U32> updated;

	for (EventList::iterator event = first; event != last; ++event)
	{
		ScriptEvent* script_event = *event;

		if (find_entity(script_event->entity1) == NULL)
		{
			continue;
		}

		// the events that end before this one starts get their last update first
		std::list<SINGLE>::iterator end_time = end_times.begin();

		while (end_time != end_times.end() && *end_time < (DOUBLE)script_event->time)
		{
			const U32 time = (U32)(S64)*end_time;

			update_events(time);
			updated.insert(time);

			end_time = end_times.erase(end_time);
		}

		if (updated.insert(script_event->time).second)
		{
			update_events(script_event->time);
		}

		if (script_event->type > K_EVENT_UNDEFINED && script_event->type < K_LAST_EVENT)
		{
			if (script_event->start(entities, update_time))
			{
				running_events.push_back(script_event);

				if (script_event->end_time >= 0)
				{
					const SINGLE end = (SINGLE)script_event->end_time;

					end_times.remove(end);
					end_times.push_back(end);
					end_times.sort();
				}
			}
		}
		else
		{
			GENERAL_WARNING(TEMPSTR("Start attempted on event with unknown event type %d.\n", script_event->type));
			result = GR_GENERIC;
		}

		order_running_events();
	}

	return result;
}

void ScriptEngine::update_entities(U32 time)
{
	for (ScriptEntity* entity : updated_entities)
	{
		switch (entity->get_type())
		{
		case K_ENTITY_COMPOUND:
		case K_ENTITY_DEFORMABLE:
			if (CompoundEntity* compound = dynamic_cast<CompoundEntity*>(entity))
			{
				if (compound->compound_control)
				{
					compound->compound_control->update(time - current_time);
				}
			}
			break;

		case K_ENTITY_SUB_SCENE:
			if (SceneEntity* sub_scene = dynamic_cast<SceneEntity*>(entity))
			{
				if (sub_scene->script_control)
				{
					sub_scene->script_control->update_script(time - current_time);
				}
			}
			break;

		case K_ENTITY_PSYS:
			if (PSysEntity* psys = dynamic_cast<PSysEntity*>(entity))
			{
				if (psys->psys_control)
				{
					psys->psys_control->update_psys(time - current_time);
				}
			}
			break;

		default:
			break;
		}
	}

	current_time = time;
}

void ScriptEngine::update_events(U32 time)
{
	update_entities(time);

	EventList::iterator event = running_events.begin();

	while (event != running_events.end())
	{
		if (!(*event)->update(time, entities))
		{
			(*event)->stop(entities);
			event = running_events.erase(event);
		}
		else
		{
			++event;
		}
	}
}

void ScriptEngine::stop_events(void)
{
	end_times.clear();

	EventList::iterator event = running_events.begin();

	while (event != running_events.end())
	{
		(*event)->stop(entities);
		event = running_events.erase(event);
	}
}

//--------------------------------------------------------------------------//
// IGeoTransformControl: where the scene is
//--------------------------------------------------------------------------//

// The scene moves: the entities stay where they are in the scene.
GENRESULT ScriptEngine::set_position(const Vector& position)
{
	const Transform old_inverse = scene_inverse;

	scene.translation = position;
	scene_inverse = scene.get_inverse();

	for (const auto& entry : entities)
	{
		ScriptEntity* script_entity = entry.second;

		if (script_entity && script_entity->geo_control)
		{
			Vector entity_position(0, 0, 0);

			script_entity->geo_control->get_position(entity_position);

			entity_position = old_inverse * entity_position;
			script_entity->set_position(entity_position);
		}
	}

	return GR_OK;
}

GENRESULT ScriptEngine::set_orientation(const Matrix& orientation)
{
	const Transform old_inverse = scene_inverse;

	scene = orientation;
	scene_inverse = scene.get_inverse();

	for (const auto& entry : entities)
	{
		ScriptEntity* script_entity = entry.second;

		if (script_entity && script_entity->geo_control)
		{
			Vector entity_position(0, 0, 0);
			Matrix entity_orientation;

			entity_orientation.set_identity();

			script_entity->geo_control->get_position(entity_position);
			script_entity->geo_control->get_orientation(entity_orientation);

			entity_position = old_inverse * entity_position;
			script_entity->set_position(entity_position);
			script_entity->set_orientation(old_inverse.get_orientation() * entity_orientation);
		}
	}

	return GR_OK;
}

GENRESULT ScriptEngine::get_position(Vector& position)
{
	position = scene.translation;

	return GR_OK;
}

GENRESULT ScriptEngine::get_orientation(Matrix& orientation)
{
	orientation = scene;

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (THORN/DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_scriptEngineFactory = nullptr;

extern "C"
{
	/*
	 * Registers the script engine component factory with the component
	 * manager and makes the Lua state the scripts are read with.
	 */
	void Register_ScriptEngine()
	{
		g_scriptEngineFactory = RegisterComponentFactory<DAComponentAggregate<ScriptEngine>>(DACOM_LIBRARY_NAME, CLSID_ScriptEngine, DACOM_LOW_PRIORITY);

		init_scripting();
	}

	/*
	 * Closes the Lua state and unregisters the script engine component
	 * factory.
	 */
	void Shutdown_ScriptEngine()
	{
		shutdown_scripting();

		UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_scriptEngineFactory, CLSID_ScriptEngine);
		g_scriptEngineFactory = nullptr;
	}
}
