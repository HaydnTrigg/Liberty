#pragma once

#ifndef THORNENTITY_H
#define THORNENTITY_H

#include <TSmartPointer.h>

#include "ThornInterface.h"
#include "SplinePath.h"		// IMotionPath, IPersistString

#include <list>
#include <map>
#include <string>

/*
 * ThornEntity.h
 *
 * The entity classes of thorn.dll. Private to the library.
 *
 * The script engine creates one object per entity of a script
 * (IScriptEngine::add_entity), keeps them in a ScriptEntityMap by entity id
 * and hands that map to the events (ThornEvents.h) when they start, update
 * and stop.
 *
 * An entity object keeps the data of its entity in the struct of
 * ThornInterface.h for its type (the member "data": what get_entity_data
 * returns, what the script said), the control interfaces the application
 * bound to the entity, and the current value of the properties that events
 * animate.
 *
 *	K_ENTITY_COMPOUND, K_ENTITY_DEFORMABLE	CompoundEntity
 *	K_ENTITY_CAMERA, K_ENTITY_MONITOR		CameraEntity
 *	K_ENTITY_LIGHT							LightEntity
 *	K_ENTITY_MARKER, K_ENTITY_HARDPOINT		MarkerEntity
 *	K_ENTITY_SOUND							SoundEntity
 *	K_ENTITY_MOTION_PATH					MotionPathEntity
 *	K_ENTITY_SCENE, K_ENTITY_SUB_SCENE		SceneEntity
 *	K_ENTITY_PSYS							PSysEntity
 */

//
// What all entity classes have in common.
//
// set_position / set_orientation keep a value in the public data of the
// entity and pass it on to the IGeoTransformControl of the entity,
// get_position / get_orientation ask the control for it; both convert between
// the space of the scene (see "scene") and the one of the application.
//
class ScriptEntity
{
public:

	explicit ScriptEntity(const ThornEntity& entity);
	virtual ~ScriptEntity(void) = default;

	// The public data: the struct of ThornInterface.h for the type of the entity.
	virtual ThornEntity*	get_data(void) = 0;

	// Takes over the data of an entity (of any type; what the struct has
	// behind ThornEntity is only taken if the type is the own one and the
	// entity is no reference to an entity of another script).
	virtual void			set_data(const ThornEntity& entity) = 0;

	virtual void			set_position(const Vector& position);
	virtual void			set_orientation(const Matrix& orientation);

	// Asks the component for the control interfaces of the entity type;
	// GR_OK if it has at least one of them.
	virtual GENRESULT		bind(IDAComponent* component) = 0;
	virtual void			release(void) = 0;

	ThornEntityType			get_type(void);
	const Vector&			get_position(void);
	const Matrix&			get_orientation(void);

	const char*				get_label(void) const;
	const char*				get_template_name(void) const;

	// the next three are set by the engine when it adds the entity
	const Transform*	scene;				// where the scene is in the space of the application (0: nowhere else)
	Axis*				scene_up;			// the "up" of the scene
	Axis*				scene_front;		// the "front" of the scene

	COMPTR<IGeoTransformControl>	geo_control;
	COMPTR<IUserEventControl>		user_event_control;

	Vector				initial_position;		// position and orientation the script gave the entity,
	Matrix				initial_orientation;	// in the space of the scene
	ThornState			state;					// K_THORN_READY once something was bound
	bool				bound;					// the bound component had at least one control interface

	// The names do not care about case.
	struct NoCaseLess
	{
		bool operator()(const std::string& a, const std::string& b) const;
	};

	typedef std::map<std::string, std::string, NoCaseLess> UserStrings;

	UserStrings			user_strings;			// IScriptEngine::get/set_entity_user_string

protected:

	// The part of set_data all types share: everything of ThornEntity.
	void				set_common_data(const ThornEntity& entity);

	// The end of bind: 'result' is GR_OK if the component had one of the
	// control interfaces.
	GENRESULT			finish_bind(GENRESULT result);

	// Asks a component for one control interface.
	template <class Control>
	static void query(IDAComponent* component, const char* interface_name, COMPTR<Control>& control, GENRESULT& result)
	{
		if (component->QueryInterface(interface_name, control) >= GR_OK)
		{
			result = GR_OK;
		}
	}

	std::string			label;					// m_label of the data points into this
	std::string			template_name;			// m_templateName of the data points into this
};

// what the engine keeps its entities in (by entity id) and hands to the events
typedef std::map<S32, ScriptEntity*> ScriptEntityMap;

//
// K_ENTITY_COMPOUND, K_ENTITY_DEFORMABLE
//
class CompoundEntity : public ScriptEntity
{
public:

	explicit CompoundEntity(const ThornEntity& entity);

	ThornEntity*	get_data(void) override { return &data; }
	void			set_data(const ThornEntity& entity) override;
	GENRESULT		bind(IDAComponent* component) override;
	void			release(void) override;

	void			set_floor_height(SINGLE height);

	ThornCompoundEntity				data;
	COMPTR<ICompoundControl>		compound_control;
	COMPTR<IIKControl>				ik_control;
	COMPTR<ISubtitleControl>		subtitle_control;
	SINGLE							floor_height;		// the current one
};

//
// K_ENTITY_SOUND
//
class SoundEntity : public ScriptEntity
{
public:

	explicit SoundEntity(const ThornEntity& entity);

	ThornEntity*	get_data(void) override { return &data; }
	void			set_data(const ThornEntity& entity) override;
	GENRESULT		bind(IDAComponent* component) override;
	void			release(void) override;

	void			set_properties(const ThornAudioProperties& props);
	void			get_properties(ThornAudioProperties& props);

	ThornSoundEntity				data;
	COMPTR<ISoundControl>			sound_control;
	COMPTR<ISubtitleControl>		subtitle_control;
	ThornAudioProperties			props;				// the current ones
};

//
// K_ENTITY_CAMERA, K_ENTITY_MONITOR
//
// A monitor shows what a camera sees (K_EVENT_SET_CAMERA links the two): the
// camera keeps the monitors that are set to it in "links" and moves them
// along with itself; the monitor keeps its camera there.
//
class CameraEntity : public ScriptEntity
{
public:

	explicit CameraEntity(const ThornEntity& entity);

	ThornEntity*	get_data(void) override { return &data; }
	void			set_data(const ThornEntity& entity) override;
	void			set_position(const Vector& position) override;
	void			set_orientation(const Matrix& orientation) override;
	GENRESULT		bind(IDAComponent* component) override;
	void			release(void) override;

	void			set_properties(const ThornCameraProperties& props);

	bool			add_link(CameraEntity* entity);
	bool			remove_link(CameraEntity* entity);
	void			remove_links(void);

	std::list<CameraEntity*>		links;
	ThornCameraEntity				data;
	COMPTR<ICameraControl>			camera_control;
	COMPTR<ISubtitleControl>		subtitle_control;
	ThornCameraProperties			props;				// the current ones
};

//
// K_ENTITY_LIGHT
//
class LightEntity : public ScriptEntity
{
public:

	explicit LightEntity(const ThornEntity& entity);

	ThornEntity*	get_data(void) override { return &data; }
	void			set_data(const ThornEntity& entity) override;
	GENRESULT		bind(IDAComponent* component) override;
	void			release(void) override;

	// the current properties, as the bound light has them
	const ThornLightProperties& get_properties(void);
	void			set_properties(const ThornLightProperties& props);

	ThornLightEntity				data;
	COMPTR<ILightControl>			light_control;
	COMPTR<ID3DLightControl>		d3d_light_control;
	ThornLightProperties			props;				// the current ones
};

//
// K_ENTITY_MARKER, K_ENTITY_HARDPOINT
//
class MarkerEntity : public ScriptEntity
{
public:

	explicit MarkerEntity(const ThornEntity& entity);

	ThornEntity*	get_data(void) override { return &data; }
	void			set_data(const ThornEntity& entity) override;
	GENRESULT		bind(IDAComponent* component) override;
	void			release(void) override;

	ThornEntity						data;
};

//
// K_ENTITY_MOTION_PATH
//
class MotionPathEntity : public ScriptEntity
{
public:

	explicit MotionPathEntity(const ThornEntity& entity);
	~MotionPathEntity(void) override;

	ThornEntity*	get_data(void) override { return &data; }
	void			set_data(const ThornEntity& entity) override;
	GENRESULT		bind(IDAComponent* component) override;
	void			release(void) override;

	void			set_properties(const MotionPathProps& props);

	ThornMotionPathEntity			data;
	COMPTR<IMotionPath>				motion_path;		// the path the events move things along
	MotionPathProps					props;				// the current ones (the path is counted)

private:

	void			set_initial_properties(const MotionPathProps& props);

	std::string						initial_path_type;	// data.props.path_type points into this
	std::string						path_type;			// props.path_type points into this
};

//
// K_ENTITY_SCENE, K_ENTITY_SUB_SCENE
//
class SceneEntity : public ScriptEntity
{
public:

	explicit SceneEntity(const ThornEntity& entity);

	ThornEntity*	get_data(void) override { return &data; }
	void			set_data(const ThornEntity& entity) override;
	GENRESULT		bind(IDAComponent* component) override;
	void			release(void) override;

	// the current ambient light, as the bound scene has it
	const LightRGB&	get_ambient(void);

	// Takes over the properties; with 'ambient' the ambient light is passed
	// on to the bound scene. The fog is passed on by set_fog.
	void			set_properties(const SceneEntityProperties& props, bool ambient);

	// fog_mask: the bits of FogPropertyIndex
	void			set_fog(U32 fog_mask);

	ThornSceneEntity				data;
	COMPTR<ILightControl>			light_control;		// (the ambient light)
	COMPTR<IScriptControl>			script_control;		// (a sub-scene: the engine that plays it)
	COMPTR<IFogControl>				fog_control;
	COMPTR<IReverbControl>			reverb_control;
	COMPTR<ISubtitleControl>		subtitle_control;
	SceneEntityProperties			props;				// the current ones
};

//
// K_ENTITY_PSYS
//
class PSysEntity : public ScriptEntity
{
public:

	explicit PSysEntity(const ThornEntity& entity);

	ThornEntity*	get_data(void) override { return &data; }
	void			set_data(const ThornEntity& entity) override;
	GENRESULT		bind(IDAComponent* component) override;
	void			release(void) override;

	void			set_sparam(SINGLE sparam);

	ThornPSysEntity					data;
	COMPTR<IPSysControl>			psys_control;
	SINGLE							sparam;				// the current one
};

// Gives a light entity the properties of a light that says nothing about
// itself (white, on, range 1000, cutoff 180, pointing along z).
void init_light_entity(ThornLightEntity* entity);

#endif // THORNENTITY_H
