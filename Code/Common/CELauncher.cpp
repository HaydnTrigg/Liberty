#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>

#include "Archetype.h"
#include "CECargo.h"
#include "CECounterMeasureDropper.h"
#include "CELauncher.h"
#include "CEMineDropper.h"
#include "CEScanner.h"
#include "CEqObj.h"
#include "CEquipManager.h"
#include "CEquipTraverser.h"
#include "CShip.h"
#include "Common.h"
#include "IObjRW.h"
#include "ProjLaunchInfo.h"
#include "ScanList.h"
#include "ObjectType.h"

#include <string>
#include <format>

/*
 * CELauncher.cpp
 *
 * The launchers: the base of the guns and droppers (the barrels on the
 * HpFire hardpoints, the refire timer, the power and ammunition a shot needs,
 * where the projectiles go), the mine dropper and the countermeasure dropper
 * (whose Update fires at a missile homing on its owner).
 */

// The projectile is the archetype's projectile_archetype, loaded here.
CELauncher::CELauncher(unsigned int type, CEqObj* owner, unsigned short id, const Archetype::Launcher* archetype,
	bool temporary) : CAttachedEquip(type, owner, id, archetype, temporary), projectileArch(nullptr), timeSinceFire(0.0f)
{
	projectileArch = static_cast<Archetype::Projectile*>(Archetype::GetEquipment(LauncherArch()->projectileArchID.id));
	if (projectileArch == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Failed to find projectile archetype for gun.  Archetype is \"%s\"",
			__FILE__, __LINE__, LauncherArch()->projectileArchID.get_string());
	}
	else
	{
		projectileArch->load();
	}
}

CELauncher::~CELauncher()
{
	Destroy();
	if (projectileArch != nullptr)
	{
		projectileArch->Release();
	}
}

const Archetype::Launcher* CELauncher::LauncherArch() const
{
	return static_cast<const Archetype::Launcher*>(archetype);
}

CELauncher* CELauncher::cast(CEquip* equip)
{
	if (equip != nullptr && (equip->GetType() == GUN_TYPE || equip->GetType() == MINE_DROPPER_TYPE ||
		equip->GetType() == COUNTERMEASURE_DROPPER_TYPE))
	{
		return static_cast<CELauncher*>(equip);
	}
	return nullptr;
}

const CELauncher* CELauncher::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

bool CELauncher::Update(float delta, unsigned int flags)
{
	if (timeSinceFire < 10000.0f)
	{
		timeSinceFire += delta;
	}
	return CAttachedEquip::Update(delta, flags);
}

// CEquip's flags, and for a launcher that is neither destroyed nor disabled:
// 4 without ammunition, else 8 when the power suffices and 2 when the
// refire delay has passed.
void CELauncher::GetStatus(EquipStatus& status) const
{
	CEquip::GetStatus(status);
	if (!status.destroyed && !status.disabled)
	{
		if (GetAmmoCount() == 0)
		{
			status.flags |= 4;
		}
		else
		{
			if (PowerNeedsMet())
			{
				status.flags |= 8;
			}
			if (RefireDelayElapsed())
			{
				status.flags |= 2;
			}
		}
	}
}

// Disabled without health while the owner's dead hull comes back
// (CEqObj::recovers).
bool CELauncher::IsDisabled() const
{
	if (owner->recovers)
	{
		return GetRelativeHealth() <= 0.0f;
	}
	return false;
}

// The barrels are the hardpoints HpFire**, e.g. HpFire01 of the launcher's model
bool CELauncher::Connect(const char* hardpoint)
{
	if (!CAttachedEquip::Connect(hardpoint))
	{
		return false;
	}

	// Iterate over 99 barrels, or until we fail to find one
	for (unsigned int i = 1; i < 100; i++)
	{
		INSTANCE_INDEX fire_hardpoint;
		HardpointInfo info;

		std::string barrelName = std::format("HPFire{:02d}", i);
		if (!FindHardpoint_OS(GetRootIndex(), barrelName.c_str(), fire_hardpoint, info))
		{
			if (i == 0)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s has no HpFire01 hardpoint.", __FILE__, __LINE__,
					archetype->archName.value);
				return false;
			}
			break;
		}

		barrels.emplace_back(fire_hardpoint, info.orientation, info.point);
	}

	return true;
}

void CELauncher::Disconnect()
{
	barrels.clear();
	CAttachedEquip::Disconnect();
}

// The power one shot of all barrels draws.
float CELauncher::GetPowerDrawPerFire() const
{
	return GetProjectilesPerFire() * LauncherArch()->powerUsage;
}

// The timer restarts unless the refire delay was what held the launcher
// back.
FireResult CELauncher::Fire(const Vector& target)
{
	const FireResult result = CanFire(target);
	if (result != FIRE_REFIRE_DELAY)
	{
		timeSinceFire = 0.0f;
	}
	return result;
}

void CELauncher::ConsumeFireResources()
{
	const unsigned int count = GetProjectilesPerFire();
	DrawAmmoFromCargo(count);
	DrawPower(count);
}

// One projectile per barrel.
void CELauncher::ComputeLaunchInfo(std::vector<ProjLaunchInfo>& launches, const Vector& target) const
{
	const unsigned int count = GetProjectilesPerFire();
	for (unsigned int i = 0; i < count; i++)
	{
		launches.push_back(ProjLaunchInfo());
		ComputeLaunchInfo_OneBarrel(launches.back(), i, target);
	}
}

// From the barrel towards the target at the muzzle velocity, plus the
// owner's velocity; the projectile looks along its own velocity.
void CELauncher::ComputeLaunchInfo_OneBarrel(ProjLaunchInfo& launch, int barrel, const Vector& target) const
{
	const Vector owner_velocity = owner->get_velocity();
	Vector velocity;
	ComputeProjectilePosAndVelocity_OneBarrel(launch.position, velocity, barrel, target);
	launch.velocity = owner_velocity + velocity;
	launch.orientation = LookMatrix(velocity);
}

void CELauncher::ComputeProjectilePosAndVelocity_OneBarrel(Vector& position, Vector& velocity, int barrel,
	const Vector& target) const
{
	const Vector barrel_position = GetBarrelPosWS(barrel);
	Vector direction = target - barrel_position;
	direction.resize(LauncherArch()->muzzleVelocity);
	position = barrel_position;
	velocity = direction;
}

// The count of the cargo that holds the projectile (0: none aboard, or no
// projectile archetype); -1 for a projectile that needs no ammunition.
int CELauncher::GetAmmoCount() const
{
	if (projectileArch == nullptr)
	{
		return 0;
	}
	if (!projectileArch->requiresAmmo)
	{
		return -1;
	}
	CEquipTraverser traverser(CARGO_TYPE);
	for (CEquip* equip = owner->equipManager.Traverse(traverser); equip != nullptr; equip = owner->equipManager.Traverse(traverser))
	{
		if (equip->EquipArch()->archID.id == projectileArch->archID.id)
		{
			return static_cast<CECargo*>(equip)->GetCount();
		}
	}
	return 0;
}

// A negative count (no ammunition needed) always suffices.
bool CELauncher::AmmoNeedsMet() const
{
	const int count = GetAmmoCount();
	return count < 0 || static_cast<unsigned int>(count) >= GetProjectilesPerFire();
}

void CELauncher::DrawAmmoFromCargo(int count)
{
	if (projectileArch == nullptr || !projectileArch->requiresAmmo)
	{
		return;
	}
	CEquipTraverser traverser(CARGO_TYPE);
	for (CEquip* equip = owner->equipManager.Traverse(traverser); equip != nullptr; equip = owner->equipManager.Traverse(traverser))
	{
		if (equip->EquipArch()->archID.id == projectileArch->archID.id)
		{
			static_cast<CECargo*>(equip)->RemoveFromStack(count);
			return;
		}
	}
	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: CELauncher::DrawAmmoFromCargo(%d).  Ammo pack not found!",
		__FILE__, __LINE__, count);
}

bool CELauncher::PowerNeedsMet() const
{
	return owner->get_power() - GetPowerDrawPerFire() >= 0.0f;
}

// Not below 0.
void CELauncher::DrawPower(int count)
{
	const float draw = count * LauncherArch()->powerUsage;
	if (draw > 0.0f)
	{
		float power = owner->get_power() - draw;
		if (power < 0.0f)
		{
			power = 0.0f;
		}
		owner->set_power(power);
	}
}

bool CELauncher::RefireDelayElapsed() const
{
	return timeSinceFire >= LauncherArch()->refireDelay;
}

const CELauncher::Barrel* CELauncher::GetBarrelInfo(unsigned int barrel) const
{
	if (IsDestroyed())
	{
		return nullptr;
	}

	if (barrel >= barrels.size())
	{
		return nullptr;
	}

	return &barrels[barrel];
}

Vector CELauncher::GetBarrelPosWS(unsigned int barrel) const
{
	if (IsDestroyed() || barrel >= barrels.size())
	{
		return Vector(0.0f, 0.0f, 0.0f);
	}

	const Transform transform = DALib::Engine->get_transform(barrels[barrel].hardpoint);
	return transform.rotate_translate(barrels[barrel].position);
}

// The barrel points along -k of its world orientation.
Vector CELauncher::GetBarrelDirWS(unsigned int barrel) const
{
	if (IsDestroyed() || barrel >= barrels.size())
	{
		return Vector(0.0f, 0.0f, 0.0f);
	}

	const Matrix orientation = DALib::Engine->get_orientation(barrels[barrel].hardpoint) * barrels[barrel].orientation;
	return -orientation.get_k();
}

Vector CELauncher::GetAvgBarrelPosWS() const
{
	Vector sum(0.0f, 0.0f, 0.0f);
	const int count = GetProjectilesPerFire();
	for (int i = 0; i < count; i++)
	{
		sum += GetBarrelPosWS(i);
	}
	sum /= count;
	return sum;
}

Vector CELauncher::GetAvgBarrelDirWS() const
{
	Vector sum(0.0f, 0.0f, 0.0f);
	const int count = GetProjectilesPerFire();
	for (int i = 0; i < count; i++)
	{
		sum += GetBarrelDirWS(i);
	}
	sum /= count;
	return sum;
}

// The barrels in use (the first free one ends them).
unsigned int CELauncher::GetProjectilesPerFire() const
{
	return barrels.size();
}

FireResult CELauncher::CanFire(const Vector&) const
{
	if (IsDestroyed())
	{
		return FIRE_OBJECT_DESTROYED;
	}

	if (IsDisabled())
	{
		return FIRE_OBJECT_DISABLED;
	}

	if (!RefireDelayElapsed())
	{
		return FIRE_REFIRE_DELAY;
	}

	if (!PowerNeedsMet())
	{
		return FIRE_POWER_REQUIREMENTS;
	}

	if (!AmmoNeedsMet())
	{
		return FIRE_AMMO_REQUIREMENTS;
	}

	if (owner->is_cloaked())
	{
		return FIRE_CLOAK_ACTIVE;
	}

	const CShip* const ship = CShip::cast(owner);
	if (ship != nullptr && ship->is_using_tradelane())
	{
		return FIRE_TRADELANE;
	}

	return FIRE_SUCCESS;
}

CEMineDropper::CEMineDropper(CEqObj* owner, unsigned short id, const Archetype::MineDropper* archetype, bool temporary) :
	CELauncher(MINE_DROPPER_TYPE, owner, id, archetype, temporary)
{
}

const Archetype::Mine* CEMineDropper::MineArch()
{
	return static_cast<const Archetype::Mine*>(projectileArch);
}

const Archetype::MineDropper* CEMineDropper::MineDropperArch()
{
	return static_cast<const Archetype::MineDropper*>(archetype);
}

CEMineDropper* CEMineDropper::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == MINE_DROPPER_TYPE)
	{
		return static_cast<CEMineDropper*>(equip);
	}
	return nullptr;
}

const CEMineDropper* CEMineDropper::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

// No mines in cruise.
FireResult CEMineDropper::CanFire(const Vector& target) const
{
	const FireResult result = CELauncher::CanFire(target);
	if (result != FIRE_SUCCESS)
	{
		return result;
	}
	const CShip* const ship = CShip::cast(owner);
	if (ship != nullptr && ship->is_cruise_active())
	{
		return FIRE_CRUISE_ACTIVE;
	}
	return FIRE_SUCCESS;
}

CECounterMeasureDropper::CECounterMeasureDropper(CEqObj* owner, unsigned short id,
	const Archetype::CounterMeasureDropper* archetype, bool temporary) :
	CELauncher(COUNTERMEASURE_DROPPER_TYPE, owner, id, archetype, temporary)
{
}

const Archetype::CounterMeasure* CECounterMeasureDropper::CounterMeasureArch()
{
	return static_cast<const Archetype::CounterMeasure*>(projectileArch);
}

const Archetype::CounterMeasureDropper* CECounterMeasureDropper::CounterMeasureDropperArch()
{
	return static_cast<const Archetype::CounterMeasureDropper*>(archetype);
}

CECounterMeasureDropper* CECounterMeasureDropper::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == COUNTERMEASURE_DROPPER_TYPE)
	{
		return static_cast<CECounterMeasureDropper*>(equip);
	}
	return nullptr;
}

const CECounterMeasureDropper* CECounterMeasureDropper::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

// The AI's countermeasure: a missile in the owner's scan list that targets
// the owner and is nearer than ai_range asks for a shot
// (COUNTERMEASURE_AUTOFIRE); an owner without a scanner sees none.
bool CECounterMeasureDropper::Update(float delta, unsigned int flags)
{
	if (IsFunctioning() && (flags & CObject::NO_COUNTERMEASURE_AI) == 0 && CounterMeasureDropperArch()->aiRangeSq > 0.0f)
	{
		const CEScanner* const scanner = static_cast<const CEScanner*>(owner->equipManager.FindFirst(SCANNER_TYPE));
		for (int i = 0; scanner != nullptr && i < scanner->scanList.count; i++)
		{
			IObjRW* const object = scanner->scanList.list[i].get();
			if (object == nullptr)
			{
				continue;
			}
			unsigned int type;
			object->get_type(type);
			if (type != OBJ_GUIDED)
			{
				continue;
			}
			IObjRW* target = nullptr;
			object->get_target(target);
			if (target != nullptr && target->get_id() == owner->get_id())
			{
				Vector center;
				GetCenterOfMass(center);
				if ((object->get_position() - center).magnitude_squared() < CounterMeasureDropperArch()->aiRangeSq)
				{
					Notify(INotify::COUNTERMEASURE_AUTOFIRE, nullptr);
					break;
				}
			}
		}
	}
	return CELauncher::Update(delta, flags);
}
