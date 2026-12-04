#pragma once

#ifndef LANCER_GF_THORNCOMPONENT_H
#define LANCER_GF_THORNCOMPONENT_H

#include <Common/Csys.h>
#include <DACOM/DACOM.h>
#include <DACOM/TComponent.h>
#include <EngBase/IEngine.h>
#include <THORN/ThornInterface.h>

/*
 * gf/ThornComponent.h
 *
 * The client's side of the Thorn cut-scene engine (thorn.dll): the entity
 * classes a script of the rooms binds to the engine (gf/Script.h's
 * ThornScript makes one for each entity of the script).
 *
 * Base_Thorn_Entity_Controls implements every control interface of
 * <THORN/ThornInterface.h> with a default; Thorn_Component (gf/ScriptBase.cpp)
 * is the base of the entity classes of gf/Script*.h, which override what
 * their kind of entity does. The engine queries a component for the controls
 * that fit the type of its entity and calls them, so the interfaces, their
 * order and the slots are THORN's.
 *
 * The defaults return GR_NOT_IMPLEMENTED, except ICompoundControl's
 * set_floor_height and update (GR_OK) and get_floor_height (0, GR_OK).
 */

struct ThornScript;
struct Thorn_Scene;
class CharacterObject;
struct ICamera;

struct Base_Thorn_Entity_Controls : ICompoundControl, ISoundControl, IIKControl, IGeoTransformControl, ICameraControl,
	ID3DLightControl, IPSysControl, IFogControl, IReverbControl
{
	BEGIN_DACOM_MAP_INBOUND(Base_Thorn_Entity_Controls)
	DACOM_INTERFACE_ENTRY2(IID_ICompoundControl, ICompoundControl)
	DACOM_INTERFACE_ENTRY2(IID_ISoundControl, ISoundControl)
	DACOM_INTERFACE_ENTRY2(IID_IIKControl, IIKControl)
	DACOM_INTERFACE_ENTRY2(IID_IGeoTransformControl, IGeoTransformControl)
	DACOM_INTERFACE_ENTRY2(IID_ICameraControl, ICameraControl)
	DACOM_INTERFACE_ENTRY2(IID_ID3DLightControl, ID3DLightControl)
	DACOM_INTERFACE_ENTRY2(IID_IPSysControl, IPSysControl)
	DACOM_INTERFACE_ENTRY2(IID_IFogControl, IFogControl)
	DACOM_INTERFACE_ENTRY2(IID_IReverbControl, IReverbControl)
	END_DACOM_MAP()

	// ICompoundControl
	DEFMETHOD(start_motion)(const ThornMotionEvent& event) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(stop_motion)(const ThornMotionEvent& event) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_floor_height)(SINGLE height) override
	{
		return GR_OK;
	}

	DEFMETHOD(update)(U32 deltaTime) override
	{
		return GR_OK;
	}

	DEFMETHOD(connect_hardpoints)(const ThornConnectHardpointsEvent& event) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(disconnect_hardpoints)(const ThornConnectHardpointsEvent& event) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_part_transform)(U32 target_type, const char* target_part, Transform& transform) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_floor_height)(SINGLE& height) override
	{
		height = 0;
		return GR_OK;
	}

	DEFMETHOD(set_transform)(const Transform& transform) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_transform)(Transform& transform) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	// ISoundControl
	DEFMETHOD(start_sound)(const ThornSoundEvent& event, U32 time) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(stop_sound)(const ThornSoundEvent& event) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_attenuation)(SINGLE attenuation) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_pan)(SINGLE pan) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_attenuation)(SINGLE& attenuation) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_pan)(SINGLE& pan) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_properties)(const ThornAudioProperties& props, U32 property_mask) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_properties)(ThornAudioProperties& props, U32 property_mask) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	// IIKControl
	DEFMETHOD(start_ik)(const ThornIKEvent& event, const Vector& ik_pos, const Matrix& ik_orient) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(stop_ik)(const ThornIKEvent& event) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(update_ik)(const ThornIKEvent& event, const Vector& ik_pos, const Matrix& ik_orient) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	// IGeoTransformControl
	DEFMETHOD(set_position)(const Vector& position) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_orientation)(const Matrix& orientation) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_position)(Vector& position) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_orientation)(Matrix& orientation) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	// ICameraControl
	DEFMETHOD(set_h_fov)(SINGLE fov) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_v_fov)(SINGLE fov) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_v_to_h_aspect_ratio)(SINGLE aspectRatio) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_near_plane_distance)(SINGLE nearDist) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_far_plane_distance)(SINGLE farDist) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_h_fov)(SINGLE& fov) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_v_fov)(SINGLE& fov) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_v_to_h_aspect_ratio)(SINGLE& aspectRatio) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_near_plane_distance)(SINGLE& nearDist) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_far_plane_distance)(SINGLE& farDist) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	// ID3DLightControl
	DEFMETHOD(set_on)(BOOL32 on) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_light)(const D3DLIGHT8& light) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_direction)(const Vector& direction) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_on)(BOOL32& on) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_light)(D3DLIGHT8& light) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_direction)(Vector& direction) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	// IPSysControl
	DEFMETHOD(start_psys)() override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(stop_psys)() override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(update_psys)(U32 deltaTime) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_sparam)(SINGLE sparam) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_sparam)(SINGLE& sparam) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	// IFogControl
	DEFMETHOD(set_fog_on)(bool on) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_fog_on)(bool& on) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_fog_color)(const LightRGB& color) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_fog_color)(LightRGB& color) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_fog_range)(SINGLE start, SINGLE end, SINGLE density) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_fog_range)(SINGLE& start, SINGLE& end, SINGLE& density) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_fog_mode)(bool table, U32 mode) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_fog_mode)(bool& table, U32& mode) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(set_fog_properties)(const ThornFogProperties& props) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_fog_properties)(ThornFogProperties& props) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	// IReverbControl
	DEFMETHOD(set_reverb)(U32 env, SINGLE vol, SINGLE decay, SINGLE damping) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	DEFMETHOD(get_reverb)(U32& env, SINGLE& vol, SINGLE& decay, SINGLE& damping) override
	{
		return GR_NOT_IMPLEMENTED;
	}

	S32 entity_index = -1;				// the entity's index in its script once it is bound
};

// An entity of a script as the client implements it (gf/ScriptBase.cpp).
// Its script owns it and deletes it through the virtual destructor.
struct Thorn_Component : DAComponent<Base_Thorn_Entity_Controls>
{
	Thorn_Component(const Csys& csys, ThornScript* script, const ThornEntity& entity);
	virtual ~Thorn_Component();

	// The script stopped: lets go of what the entity holds.
	virtual void stop()
	{
	}

	// Every entity of the script is made: a sound finds its speaker among
	// them (the count of them).
	virtual void link(Thorn_Component** components, int count)
	{
	}

	// The voice and the character of the speaker of that name, if it is this
	// entity.
	virtual bool get_speaker(const char* name, U32* voice, CharacterObject** character)
	{
		return false;
	}

	// The engine instance of the entity (-1: none).
	virtual INSTANCE_INDEX get_instance() = 0;

	// Drawn with the room's camera.
	virtual void draw(ICamera* camera)
	{
	}

	// The scene entity of the script (nullptr: the script stopped).
	virtual void set_scene(Thorn_Scene* scene)
	{
	}

	// The lighting of the entity's object (the script's user values).
	virtual void set_lighting(bool lit_ambient, bool lit_dynamic, bool fog, bool running_lights)
	{
	}

	// A sound entity's volume, pan and position handed to its sound.
	virtual void update_sound()
	{
	}

	// A sound entity of the room's background ambience or music: the script
	// leaves its properties alone.
	virtual bool is_background()
	{
		return false;
	}

	// The child entity's hardpoint connected to (disconnected from) the
	// parent entity's; the entities by their index in the script.
	void connect(int child, const char* child_hardpoint, int parent, const char* parent_hardpoint);
	void disconnect(int child, const char* child_hardpoint, int parent, const char* parent_hardpoint);

	// The entity of that type and label, unless it is a reference.
	bool matches(ThornEntityType type, const char* name);

	Csys				csys;			// the frame of the script's scene in the room's space
	ThornScript*		script;
	ThornEntityType		type;
	char*				label;			// malloc_strcpy
	bool				reference;		// THORN_ENTITY_REFERENCE: made by another script
};

#endif // LANCER_GF_THORNCOMPONENT_H
