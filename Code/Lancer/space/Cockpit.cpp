#include <math.h>
#include <string.h>

#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/HardpointSummary.h>
#include <Common/IBehaviorManager.h>
#include <Common/INI_Reader.h>
#include <Common/TString.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>
#include <RP9/RenderPipeline.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "Interface/KeyMap.h"
#include "PerfOptions.h"
#include "cmn/EngineLight.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"
#include "cmn/Timing.h"
#include "nn/NeuroNet.h"
#include "space/ClientHandlers.h"
#include "space/Cockpit.h"
#include "space/Effect.h"
#include "space/GameObject.h"
#include "space/HUD.h"
#include "space/JumpEffect.h"
#include "space/Space.h"
#include "space/StarSys.h"

/*
 * space/Cockpit.cpp
 *
 * The player's views of space (space/space.cpp holds one of each): from the
 * cockpit, from behind the ship, from the gun turret and behind the ship.
 * Each is placed from the ship it looks at every frame, shaken with the hits
 * on the ship (HUDCamera), and draws the scene, then the HUD over it. The
 * cockpit's view also draws the cockpit's model around the camera, lit as
 * the ship is, and sways and rolls with the ship's acceleration and turn.
 */

namespace
{
	// The cockpit's view: how far it sways with the ship's acceleration, at
	// most; the height of the point it sways and rolls about; its roll for
	// the ship's turn rate and the most of it.
	const float cockpitSway = 0.3f;
	const float cockpitPivot = 1.5f;
	const float cockpitRoll = -4.0f;
	const float cockpitRollMax = 4.0f;

	// The third person's view turns sideways more while it turns down: the
	// gain of the pitch on the yaw.
	const float pitchYawGain = 0.8f;

	// The aspect of the views the cockpit files are made for (4:3).
	const double cockpitAspect = 1.333;

	// The orientation turned upright about its own z axis: its x axis made
	// level (square to the up axis; kept when the z axis is nearly along it),
	// its y axis from the two.
	Matrix Upright(const Matrix& orientation, const Vector& up)
	{
		Vector k = orientation.get_k();
		Vector i;
		if (fabs(dot_product(up, k)) < 0.999)
		{
			i = cross_product(up, k);
			i.normalize();
		}
		else
		{
			i = orientation.get_i();
		}
		Vector j = cross_product(k, i);
		Matrix result;
		result.set_i(i);
		result.set_j(j);
		result.set_k(k);
		return result;
	}

	// An orientation looking along the direction, its x axis square to the
	// direction and the up axis (the orientation given when they are nearly
	// parallel).
	Matrix Facing(const Vector& up, const Vector& direction, const Matrix& orientation)
	{
		if (fabs(dot_product(up, direction)) >= 0.9999)
		{
			return orientation;
		}
		Vector side = cross_product(direction, up);
		side.normalize();
		Vector top = cross_product(side, direction);
		top.normalize();
		Matrix result;
		result.set_i(side);
		result.set_j(top);
		result.set_k(-direction);
		return result;
	}

	// (CompoundInstanceAnalyze, each part of the cockpit's model) the part
	// whose name has "cam" in it.
	void FindCamera(INSTANCE_INDEX part, void* found)
	{
		const char* name = DALib::Engine->get_instance_part_name(part).name;
		if (name == nullptr)
		{
			name = "";
		}
		if (strstr(name, "cam") != nullptr)
		{
			*static_cast<INSTANCE_INDEX*>(found) = part;
		}
	}

	// The ship's HpCockpit (0, 0, -4 without one).
	void FindCockpit(IObjRW* ship, Vector& position, Matrix& orientation)
	{
		INSTANCE_INDEX part;
		HardpointInfo hardpoint;
		if (FindHardpoint_PS(ship->get_index(), "HpCockpit", part, hardpoint))
		{
			position = hardpoint.point;
			orientation = hardpoint.orientation;
		}
		else
		{
			position = Vector(0.0f, 0.0f, -4.0f);
			orientation.set_identity();
		}
	}

	// A warning when the camera's aspect is not the cockpit's 4:3.
	void CheckAspect(EngineCamera* camera)
	{
		float aspect = tanf(camera->get_fovx() * MUL_DEG_TO_RAD) / tanf(camera->get_fovy() * MUL_DEG_TO_RAD);
		if (fabs(aspect - cockpitAspect) >= 0.05)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: cockpit aspect (%f) is not PC-compatible?\n", __FILE__,
				__LINE__, aspect);
		}
	}

	// The target as a ship (its CShip; null: none, or no ship).
	CShip* TargetShip(IObjRW* target)
	{
		return target != nullptr ? CShip::cast(static_cast<GameObject*>(target)) : nullptr;
	}

	// The ship is in the jump tunnel.
	bool InJumpTunnel(const Ship* ship)
	{
		return ship->jumpState == 2 || ship->jumpState == 3;
	}
}

// ---- FirstPersonCamera -----------------------------------------------------

FirstPersonCamera::FirstPersonCamera()
{
	cockpitPosition = Vector(0.0f, 0.0f, 0.0f);
	cockpitOrientation.set_identity();
	cameraPosition = Vector(0.0f, 0.0f, 0.0f);
	cameraOrientation.set_identity();
	eyePosition = Vector(0.0f, 0.0f, 0.0f);
	unknown16C.set_identity();
	unknownFC = false;
	unknownFD = false;
	setCameraMode = true;
}

// The ship's cockpit file: [Cockpit] its model (mesh, material_library),
// whose "cam" part places the view. head_turn is not used; [Camera] is no
// longer supported.
void FirstPersonCamera::load(const char* file)
{
	INI_Reader ini;
	TString<260> mesh;
	TString<260> materials;
	if (!ini.open(file, false))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: cockpit file not found '%s'\n", __FILE__, __LINE__, file);
	}
	while (ini.read_header())
	{
		if (ini.is_header("Cockpit"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("mesh"))
				{
					mesh = ini.get_value_string();
				}
				else if (ini.is_value("material_library"))
				{
					materials = ini.get_value_string();
				}
			}
		}
		else if (ini.is_header("Camera"))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING),
				"%s(%d) : *** WARNING: header [Camera] is no longer supported, found in file (%s)", __FILE__, __LINE__, file);
		}
	}
	if (mesh.len != 0)
	{
		cockpit.load(mesh, materials);
	}
	cockpit.set_position(Vector(0.0f, 0.0f, 0.0f));
	cockpit.update();

	INSTANCE_INDEX camera = -1;
	CompoundInstanceAnalyze(cockpit.instance, FindCamera, &camera);
	if (camera != -1)
	{
		cameraOrientation = DALib::Engine->get_orientation(camera);
		cameraPosition = DALib::Engine->get_position(camera);
	}

	CheckAspect(this);
}

// The view placed at the cockpit model's camera on the ship's HpCockpit.
void FirstPersonCamera::set_target(IObjRW* object)
{
	HUDCamera::set_target(object);
	IObjRW* ship = target.get();
	if (ship != nullptr)
	{
		set_transform(ship->get_transform());
		FindCockpit(ship, cockpitPosition, cockpitOrientation);

		Matrix orientation = transform.get_orientation() * cockpitOrientation;
		Vector position = ship->get_position();
		position += transform.get_orientation() * cockpitPosition;
		position += orientation * cameraPosition;
		eyePosition = position;
		set_transform(Transform(orientation, position));
	}
	setCameraMode = true;
}

bool FirstPersonCamera::activate(const ViewRect* pane)
{
	return HUDCamera::activate(pane);
}

void FirstPersonCamera::deactivate()
{
	remove_all();
	HUDCamera::deactivate();
}

// The cockpit's model at the ship's HpCockpit; the view at its "cam" part,
// swaying with the ship's acceleration along its z axis (a little each
// frame, by at most cockpitSway) and - with the cockpit shown - rolling with
// its turn rate about a point cockpitPivot above; shaken.
void FirstPersonCamera::update(float dt)
{
	if (TargetShip(target.get()) != nullptr)
	{
		IObjRW* ship = target.get();
		const Matrix& orientation = ship->get_orientation();
		Matrix frame = orientation * cockpitOrientation;
		Vector position = ship->get_position();
		IBehaviorManager* behavior = GetBehaviorManager(ship);
		if (setCameraMode && behavior != nullptr)
		{
			behavior->set_camera_mode(IBehaviorManager::CAMERA_FIRST_PERSON);
		}
		position += orientation * cockpitPosition;
		eyePosition = position;
		cockpit.set_position(position);
		cockpit.set_orientation(frame);
		cockpit.update();

		// The sway follows the forward acceleration, at most dt * 3 a frame.
		static float lastSpeed = 0.0f;
		static float sway = 0.0f;
		Vector velocity = ship->get_velocity() * orientation;
		float acceleration = 0.0f;
		if (dt > 0.0)
		{
			acceleration = (velocity.z - lastSpeed) / dt;
		}
		float targetSway = static_cast<float>((1.0 - 1.0 / (fabs(acceleration) + 1.0)) * cockpitSway);
		if (acceleration < 0.0f)
		{
			targetSway = -targetSway;
		}
		lastSpeed = velocity.z;
		float step = static_cast<float>((targetSway - sway) * 0.01);
		float limit = static_cast<float>(dt * 3.0);
		if (step < -limit)
		{
			step = -limit;
		}
		else if (step > limit)
		{
			step = limit;
		}
		sway += step;

		frame = cockpit.get_orientation();
		position = cockpit.get_position() + frame * cameraPosition;

		// The roll follows the turn rate about the ship's y axis.
		Vector turn = ship->get_angular_velocity() * orientation;
		float angle = turn.y * cockpitRoll;
		if (angle < -cockpitRollMax)
		{
			angle = -cockpitRollMax;
		}
		else if (angle > cockpitRollMax)
		{
			angle = cockpitRollMax;
		}
		Matrix roll = RotateMatrix(Vector(0.0f, 0.0f, angle));

		Vector pivot(0.0f, cockpitPivot, 0.0f);
		Vector offset = cameraPosition - cameraOrientation * pivot;
		Vector eye = roll * (pivot + Vector(0.0f, 0.0f, -sway)) + offset;
		eyePosition = frame * eye + cockpit.get_position();

		if (PerfOptions::FindCallback("cockpit")->applied < 0.999)
		{
			eyePosition = position;
			frame = frame * cameraOrientation * unknown16C;
		}
		else
		{
			frame = frame * cameraOrientation * unknown16C * roll;
		}
		shake(frame);
		set_transform(Transform(frame, eyePosition));
	}
	HUDCamera::update(dt);
	setCameraMode = false;
}

// HUDCamera's keys, none while the neural net cannot be used.
bool FirstPersonCamera::handle(int event)
{
	if (NeuroNet_IsUnavailable())
	{
		return false;
	}
	return HUDCamera::handle(event);
}

void FirstPersonCamera::release_cockpit()
{
	cockpit.release();
}

int FirstPersonCamera::filter_key_command(ShipKeyCommand* command)
{
	return HUDCamera::filter_key_command(command);
}

// The scene and the stars' first pass; then the cockpit's model (shown with
// PerfOptions' "cockpit" above 0.999) at the cockpit's clip planes, lit as the
// player's ship (in the jump tunnel by the jump alone), in front of the scene
// (the depth range's back quarter is the cockpit's); then the HUD and the
// stars' second pass.
void FirstPersonCamera::render(unsigned int flags, unsigned int unknown)
{
	if (target.get() == nullptr)
	{
		return;
	}

	GameCamera::render(flags, unknown);
	float shown = PerfOptions::FindCallback("cockpit")->applied;
	if (shown > 0.999 || GetConfigOption(CONFIG_HUD))
	{
		glClear(GL_DEPTH_BUFFER_BIT);
	}
	draw_stars_first();
	if (shown > 0.999)
	{
		float znear = get_znear();
		float zfar = get_zfar();
		set_clip(cockpitZNear, cockpitZFar);
		glCamera(this);
		Ship* player = static_cast<Ship*>(Space_GetPlayer());
		if (player != nullptr && InJumpTunnel(player))
		{
			EngineLight::disable_all();
			if (player->jumpEffect != nullptr)
			{
				const RGB* ambient = player->jumpEffect->get_ambient();
				if (ambient != nullptr)
				{
					EngineLight::set_ambient(*ambient);
				}
			}
		}
		else
		{
			Vector center;
			float radius = cockpit.get_bounding_sphere(center);
			bool all = Effect_GetPerfOption() >= 0.999;
			float immersion = 0.0f;
			INebula* zone = player != nullptr ? player->get_zone(&immersion) : nullptr;
			StarSys_LightObject(center, radius, this, zone, immersion, all);
		}
		DALib::Pipeline->set_depth_range(0.75f, 1.0f);
		if (cockpit.is_valid())
		{
			cockpit.draw(this, 0x100);
		}
		DALib::Pipeline->set_depth_range(0.0f, 0.75f);
		set_clip(znear, zfar);
	}
	HUDCamera::render(flags, unknown);
	draw_stars_second();
}

// ---- ThirdPersonCamera -----------------------------------------------------

ThirdPersonCamera::ThirdPersonCamera()
{
	cockpitPosition = Vector(0.0f, 0.0f, 0.0f);
	cockpitOrientation.set_identity();
	offset = Vector(0.0f, 7.0f, 60.0f);
	extraOffset.set(0.0f, 0.0f, 0.0f);
	unknownFC = false;
	unknownFD = false;
	lastSpeed = 0.0f;
	laggedSpeed = 0.0f;
	lag = 0.0f;
	levelCamera = true;
	distancePerSpeed = 0.05f;
	catchUpRate = 40.0f;
	lastView.set_identity();
	horizontalTurnAngle = 0.2f;
	verticalTurnUpAngle = 0.1f;
	verticalTurnDownAngle = 0.2f;
	turnLookAheadSlerpAmount = 0.5f;
	up.set(0.0f, 1.0f, 0.0f);
	unknown210 = 0.0f;
	levelRate = 2.0f;
	viewDirection.set(0.0f, 0.0f, -1.0f);
	angularSpeed = 0.0f;
	viewKept = false;
	angularSlerpMultiplier = 2.0f;
	angularAcceleration = PI / 64;
}

const char* ThirdPersonCamera::get_name()
{
	return "ThirdPerson";
}

// The ship's third person cockpit file: nothing is read from it any more
// ([ThirdPerson] is obsolete).
void ThirdPersonCamera::load(const char* file)
{
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: third person cockpit file not found '%s'\n", __FILE__,
			__LINE__, file);
	}
	while (ini.read_header())
	{
		if (ini.is_header("ThirdPerson"))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: [ThirdPerson] is obsolete in file %s\n", __FILE__,
				__LINE__, file);
		}
	}

	CheckAspect(this);
}

bool ThirdPersonCamera::activate(const ViewRect* pane)
{
	add(USER_TOGGLE_LEVEL_CAMERA);
	return HUDCamera::activate(pane);
}

// A ship's camera values (its client archetype's), its orientation and up
// axis, its HpCockpit; then the view placed from the start and kept this
// frame.
void ThirdPersonCamera::set_target(IObjRW* object)
{
	HUDCamera::set_target(object);
	extraOffset.set(0.0f, 0.0f, 0.0f);
	IObjRW* ship = target.get();
	if (ship != nullptr)
	{
		CShip* cship = TargetShip(ship);
		if (cship != nullptr)
		{
			const Archetype::CliShip* cli = static_cast<const Archetype::CliShip*>(cship->get_archetype()->cliObj);
			if (cli != nullptr)
			{
				angularSlerpMultiplier = cli->cameraAngularSlerpMultiplier;
				angularAcceleration = cli->cameraAngularAcceleration;
				horizontalTurnAngle = cli->cameraHorizontalTurnAngle;
				verticalTurnUpAngle = cli->cameraVerticalTurnUpAngle;
				verticalTurnDownAngle = cli->cameraVerticalTurnDownAngle;
				turnLookAheadSlerpAmount = cli->cameraTurnLookAheadSlerpAmount;
				offset.set(0.0f, cli->cameraOffsetX, cli->cameraOffsetY);
			}
		}

		targetOrientation = ship->get_orientation();
		unknown17C = ship->get_orientation();
		up = targetOrientation.get_j();
		set_transform(ship->get_transform());
		FindCockpit(ship, cockpitPosition, cockpitOrientation);

		Transform view;
		compute_view(view, 0.0f, true);
		eyePosition = view.translation;
		set_transform(view);
	}
	else
	{
		GENERAL_ERROR("no object linked to third person camera");
	}
	viewKept = true;
}

void ThirdPersonCamera::update(float dt)
{
	if (!viewKept)
	{
		Transform view;
		if (compute_view(view, dt, false))
		{
			set_transform(view);
		}
		else
		{
			GENERAL_WARNING("third person camera unable to calculate viewer transform, missin linked Ship*");
		}
	}
	HUDCamera::update(dt);
	viewKept = false;
}

// The view behind the ship (false: the target is no ship). It hangs back
// along its offset by the speed and its lag. With the behaviour manager's
// level camera its up axis is slerped towards the manager's (the ship's up,
// level in the jump tunnel) or, while the user turns, towards its last one;
// otherwise the view turns with the axis throttle (up / down / sideways by
// the turn angles), is slerped towards the direction it looked in at an
// angular speed that accelerates by angularAcceleration and is held to
// angularSlerpMultiplier, and looks ahead by turnLookAheadSlerpAmount. Then
// the view shakes.
bool ThirdPersonCamera::compute_view(Transform& view, float dt, bool reset)
{
	if (TargetShip(target.get()) == nullptr)
	{
		return false;
	}

	GameObject* ship = static_cast<GameObject*>(target.get());
	const Matrix& orientation = ship->get_orientation();
	Matrix m = orientation;
	Vector position = ship->get_position();
	float speed = ship->get_velocity().magnitude();
	IBehaviorManager* behavior = GetBehaviorManager(ship);
	if (reset)
	{
		lastSpeed = speed;
		laggedSpeed = speed;
		lag = 0.0f;
		viewDirection.set(0.0f, 0.0f, -1.0f);
		lastView = ship->get_orientation();
		up = lastView.get_j();
		if (behavior != nullptr)
		{
			behavior->set_camera_mode(IBehaviorManager::CAMERA_THIRD_PERSON);
			behavior->submit_camera_up(lastView.get_j());
		}
	}

	// The distance grows with the speed and its lag: the lag grows with the
	// speed above the lagged speed, which catches up at a rate that grows
	// with the lag (at most a little above the speed) - unless the lag is
	// gone and the ship does not accelerate harder than that, when it is the
	// speed again.
	float distance = speed * distancePerSpeed;
	float acceleration = dt > 0.00001f ? (speed - lastSpeed) / dt : 0.0f;
	lag += (speed - laggedSpeed) * dt;
	if (lag < 0.0f)
	{
		lag = 0.0f;
	}
	float catchUp = (lag * lag * 0.02f + 1.0f) * catchUpRate;
	if (lag > 0.01 || acceleration > catchUp)
	{
		laggedSpeed += catchUp * dt;
		float most = lag * 0.04f;
		most = most * most * speed + speed;
		if (laggedSpeed > most)
		{
			laggedSpeed = most;
		}
	}
	else
	{
		laggedSpeed = speed;
	}
	distance += lag;
	Vector p = cockpitPosition;
	p += offset + extraOffset + Vector(0.0f, 0.0f, distance);

	if (levelCamera && behavior != nullptr && behavior->get_camera_level_status())
	{
		if (behavior->get_user_turning_input_state())
		{
			behavior->submit_camera_up(lastView.get_j());
			Quaternion from(Upright(m, up));
			Quaternion to(Upright(m, lastView.get_j()));
			Matrix turned(slerp(from, to, dt * levelRate));
			m = turned;
			up = turned.get_j();
		}
		else
		{
			Vector shipUp = behavior->get_ship_up_direction();
			Ship* jumping = static_cast<Ship*>(ship);
			if (InJumpTunnel(jumping) && (shipUp.x != 0.0f || shipUp.y != 1.0f || shipUp.z != 0.0f))
			{
				shipUp.set(0.0f, 1.0f, 0.0f);
				behavior->set_ship_up_direction(Vector(0.0f, 1.0f, 0.0f));
			}
			Matrix level = Upright(m, shipUp);
			float tilt = dot_product(shipUp, up);
			float agreement = dot_product(level.get_j(), orientation.get_j());
			if (tilt > -0.99f)
			{
				if (fabs(tilt) < 0.9999f)
				{
					Quaternion to(level);
					Quaternion from(Upright(m, up));
					if (tilt < 0.0f)
					{
						tilt = 0.0f;
					}
					level = Matrix(slerp(from, to, (tilt + 1.0f) * levelRate * dt * 0.5f));
					shipUp = level.get_j();
				}
				up = shipUp;
				m = level;
				behavior->submit_camera_up(level.get_j());
			}
			else if (agreement > 0.995)
			{
				up = shipUp;
			}
		}
	}

	if (reset)
	{
		lastView = m;
		position += mul(m, p);
	}
	else
	{
		Quaternion previous(m);
		Vector axis;
		ship->get_axis_throttle(axis);
		axis = transpose_mul(m, axis);
		Matrix turn;
		turn.set_identity();
		if (axis.x > 0.0f)
		{
			turn.x_rotate_right(-(axis.x * verticalTurnUpAngle));
			turn.y_rotate_right(-(axis.y * horizontalTurnAngle));
		}
		else
		{
			turn.x_rotate_right(-(axis.x * verticalTurnDownAngle));
			turn.y_rotate_right(static_cast<float>(-(axis.y * horizontalTurnAngle) * (fabs(axis.x) * pitchYawGain + 1.0)));
		}
		m = m * turn;

		Matrix aim = Facing(m.get_j(), mul(orientation, viewDirection), m);
		Quaternion aimed(aim);
		Quaternion turned(m);
		float cosine = dot_product(aim.get_k(), m.get_k());
		if (cosine < 0.0)
		{
			cosine = 0.0f;
		}
		else if (cosine > 1.0)
		{
			cosine = 1.0f;
		}
		float angle = static_cast<float>(acos(cosine));
		float spin = (1.0f / dt) * angle;
		if (spin - angularSpeed > angularAcceleration)
		{
			spin = angularAcceleration + angularSpeed;
		}
		float t = 1.0f;
		if (angle > 0.0001)
		{
			t = (dt / angle) * spin;
		}
		if (t > angularSlerpMultiplier)
		{
			t = angularSlerpMultiplier;
			spin = (1.0f / dt) * t * angle;
		}
		angularSpeed = spin;
		m = Matrix(slerp(aimed, turned, t));
		position += m * p;
		viewDirection = -transpose_mul(orientation, m.get_k());
		lastView = m;
		Quaternion now(m);
		m = Matrix(slerp(now, previous, turnLookAheadSlerpAmount));
	}

	eyePosition = position;
	lastSpeed = speed;
	shake(m);
	view.set_orientation(m);
	view.translation = eyePosition;
	return true;
}

// HUDCamera's keys (none while the neural net cannot be used), then the
// level camera on / off (the ship's behaviour told).
bool ThirdPersonCamera::handle(int event)
{
	if (NeuroNet_IsUnavailable())
	{
		return false;
	}
	if (HUDCamera::handle(event))
	{
		return true;
	}

	if (event != USER_TOGGLE_LEVEL_CAMERA)
	{
		return false;
	}
	levelCamera = !levelCamera;
	IBehaviorManager* behavior = GetBehaviorManager(target.get());
	if (behavior != nullptr)
	{
		behavior->update_level_camera(levelCamera);
	}
	return true;
}

void ThirdPersonCamera::deactivate()
{
	remove_all();
	HUDCamera::deactivate();
}

int ThirdPersonCamera::filter_key_command(ShipKeyCommand* command)
{
	return HUDCamera::filter_key_command(command);
}

void ThirdPersonCamera::render(unsigned int flags, unsigned int unknown)
{
	if (target.get() != nullptr)
	{
		GameCamera::render(flags, unknown);
		if (GetConfigOption(CONFIG_HUD))
		{
			glClear(GL_DEPTH_BUFFER_BIT);
		}
		HUDCamera::render(flags, unknown);
	}
}

void ThirdPersonCamera::release_cockpit()
{
}

// ---- TurretCamera ----------------------------------------------------------

TurretCamera::TurretCamera()
	: offset(0.0f, 5.0f, 25.0f), viewYaw(0.0f), yaw(0.0f), viewPitch(0.0f), pitch(0.0f), yawKey(0.0f), pitchKey(0.0f),
	keySpeed(0.75f), yawRotateSpeed(2.0f), pitchRotateSpeed(1.5f), accelSpeed(5.0f), buttonHeld(0.0f)
{
}

const char* TurretCamera::get_name()
{
	return "Turret";
}

// The turret camera file: [TurretCamera] tether, yaw_rotate_speed,
// pitch_rotate_speed, accel_speed ([Turret] is obsolete).
void TurretCamera::load(const char* file)
{
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: turret camera file not found '%s'\n", __FILE__, __LINE__,
			file);
	}
	while (ini.read_header())
	{
		if (ini.is_header("Turret"))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: [Turret] is obsolete in file %s\n", __FILE__, __LINE__,
				file);
		}
		else if (ini.is_header("TurretCamera"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("tether"))
				{
					offset.set(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
				}
				else if (ini.is_value("yaw_rotate_speed"))
				{
					yawRotateSpeed = ini.get_value_float(0);
				}
				else if (ini.is_value("pitch_rotate_speed"))
				{
					pitchRotateSpeed = ini.get_value_float(0);
				}
				else if (ini.is_value("accel_speed"))
				{
					accelSpeed = ini.get_value_float(0);
				}
			}
		}
	}
}

bool TurretCamera::activate(const ViewRect* pane)
{
	add(USER_LOOK_ROTATE_CAMERA_LEFT);
	add(USER_LOOK_ROTATE_CAMERA_RIGHT);
	add(USER_LOOK_ROTATE_CAMERA_UP);
	add(USER_LOOK_ROTATE_CAMERA_DOWN);
	add(USER_LOOK_ROTATE_CAMERA_RESET);
	return HUDCamera::activate(pane);
}

// The turret straight ahead; the view placed.
void TurretCamera::set_target(IObjRW* object)
{
	viewYaw = 0.0f;
	viewPitch = 0.0f;
	yaw = 0.0f;
	pitch = 0.0f;
	HUDCamera::set_target(object);
	Transform view;
	compute_view(view, 0.0f, true);
	set_transform(view);
}

void TurretCamera::deactivate()
{
	remove_all();
	HUDCamera::deactivate();
}

void TurretCamera::update(float dt)
{
	Transform view;
	compute_view(view, dt, false);
	set_transform(view);
	HUDCamera::update(dt);
}

// The view of a ship's turret (true without a ship: none). The turret turns
// by the keys, or by the mouse's place from the screen's centre once the left
// button has been held for a quarter of a second (or while the HUD is
// hidden); its yaw is kept within a turn, its pitch within pi / 3 up or down,
// and the view follows them at accel_speed. The view is the ship's
// orientation turned by them, shaken, at the tether from the ship.
// As shipped: the turned orientation is not made upright (the result of the
// upright orientation was not used).
bool TurretCamera::compute_view(Transform& view, float dt, bool reset)
{
	IObjRW* ship = target.get();
	if (TargetShip(ship) == nullptr)
	{
		return true;
	}

	const Matrix& frame = ship->get_orientation();
	float yawStep = 0.0f;
	float pitchStep = 0.0f;
	if ((mouseButtons & 1) == 1 || HUD_IsHidden())
	{
		buttonHeld += static_cast<float>(Timing_GetDelta());
		if (buttonHeld >= 0.25f)
		{
			float centerX = screenWidth * 0.5f;
			float centerY = screenHeight * 0.5f;
			yawStep = (MousePosition.x - centerX) / centerX * yawRotateSpeed * dt;
			pitchStep = (MousePosition.y - centerY) / centerY * pitchRotateSpeed * dt;
		}
	}
	else
	{
		buttonHeld = 0.0f;
		if (yawKey != 0.0f)
		{
			yawStep = yawRotateSpeed * yawKey * dt;
		}
		if (pitchKey != 0.0f)
		{
			pitchStep = pitchRotateSpeed * pitchKey * dt;
		}
	}

	if (yawStep != 0.0f || pitchStep != 0.0f)
	{
		yaw += yawStep;
		if (yaw > 2 * PI)
		{
			yaw -= 2 * PI;
			viewYaw -= 2 * PI;
		}
		else if (yaw < 0.0f)
		{
			yaw += 2 * PI;
			viewYaw += 2 * PI;
		}

		pitch += pitchStep;
		if (pitch > PI / 3)
		{
			pitch = PI / 3;
		}
		else if (pitch < -PI / 3)
		{
			pitch = -PI / 3;
		}
	}

	float rate = dt * accelSpeed;
	if (rate > 1.0f)
	{
		viewYaw = yaw;
		viewPitch = pitch;
	}
	else
	{
		viewYaw += (yaw - viewYaw) * rate;
		viewPitch += (pitch - viewPitch) * rate;
	}

	Matrix orientation = frame;
	orientation.y_rotate_right(-viewYaw);
	orientation.x_rotate_right(-viewPitch);
	shake(orientation);
	Vector place = orientation * offset;
	place += ship->get_position();
	view = Transform(orientation, place);
	return false;
}

// HUDCamera's keys (none while the neural net cannot be used), then the
// turret's: left / right turn it while held, up / down tilt it, reset
// stops it straight ahead.
bool TurretCamera::handle(int event)
{
	if (NeuroNet_IsUnavailable())
	{
		return false;
	}
	if (HUDCamera::handle(event))
	{
		return true;
	}

	bool down = KeyMap_GetState()->down;
	switch (event)
	{
	case USER_LOOK_ROTATE_CAMERA_LEFT:
		yawKey = down ? -keySpeed : 0.0f;
		break;

	case USER_LOOK_ROTATE_CAMERA_RIGHT:
		yawKey = down ? keySpeed : 0.0f;
		break;

	case USER_LOOK_ROTATE_CAMERA_UP:
		pitchKey = down ? -keySpeed : 0.0f;
		break;

	case USER_LOOK_ROTATE_CAMERA_DOWN:
		pitchKey = down ? keySpeed : 0.0f;
		break;

	case USER_LOOK_ROTATE_CAMERA_RESET:
		viewYaw = 0.0f;
		viewPitch = 0.0f;
		yaw = 0.0f;
		pitch = 0.0f;
		break;

	default:
		return false;
	}
	return true;
}

int TurretCamera::filter_key_command(ShipKeyCommand* command)
{
	return HUDCamera::filter_key_command(command);
}

void TurretCamera::render(unsigned int flags, unsigned int unknown)
{
	if (target.get() != nullptr)
	{
		GameCamera::render(flags, unknown);
		if (GetConfigOption(CONFIG_HUD))
		{
			glClear(GL_DEPTH_BUFFER_BIT);
		}
		HUDCamera::render(flags, unknown);
	}
}

void TurretCamera::release_cockpit()
{
}

// ---- RearViewCamera --------------------------------------------------------

RearViewCamera::RearViewCamera() : offset(0.0f, 5.0f, 20.0f)
{
}

const char* RearViewCamera::get_name()
{
	return "RearView";
}

// The rear view camera file: [RearViewCamera] view_position ([RearView] is
// obsolete).
void RearViewCamera::load(const char* file)
{
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: rearview camera file not found '%s'\n", __FILE__, __LINE__,
			file);
	}
	while (ini.read_header())
	{
		if (ini.is_header("RearView"))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: [RearView] is obsolete in file %s\n", __FILE__, __LINE__,
				file);
		}
		else if (ini.is_header("RearViewCamera"))
		{
			while (ini.read_value())
			{
				if (ini.is_value("view_position"))
				{
					offset.set(ini.get_value_float(0), ini.get_value_float(1), ini.get_value_float(2));
				}
			}
		}
	}
}

bool RearViewCamera::activate(const ViewRect* pane)
{
	return HUDCamera::activate(pane);
}

void RearViewCamera::deactivate()
{
	remove_all();
	HUDCamera::deactivate();
}

int RearViewCamera::filter_key_command(ShipKeyCommand* command)
{
	return HUDCamera::filter_key_command(command);
}

// Behind a ship: its orientation turned about (shaken), at the offset turned
// with it from its position.
void RearViewCamera::update(float dt)
{
	if (TargetShip(target.get()) != nullptr)
	{
		Matrix orientation = target.get()->get_orientation();
		orientation.y_rotate_right(PI);
		shake(orientation);
		Vector place = orientation * offset;
		place += target.get()->get_position();
		set_transform(Transform(orientation, place));
	}
	HUDCamera::update(dt);
}

void RearViewCamera::render(unsigned int flags, unsigned int unknown)
{
	if (target.get() != nullptr)
	{
		GameCamera::render(flags, unknown);
		if (GetConfigOption(CONFIG_HUD))
		{
			glClear(GL_DEPTH_BUFFER_BIT);
		}
		HUDCamera::render(flags, unknown);
	}
}

void RearViewCamera::release_cockpit()
{
}
