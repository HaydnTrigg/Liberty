#include <string.h>

#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>

#include "Archetype.h"
#include "CAttachmentObj.h"
#include "CEShield.h"
#include "CEShieldGenerator.h"
#include "CEqObj.h"
#include "PhyArch.h"
#include "PhySys.h"
#include "ShieldEquipConsts.h"
#include "Timing.h"
#include "WeaponModDB.h"

/*
 * CEShield.cpp
 *
 * A ship's shield and the generators that feed it.
 */

// The shield's intruder checker: a phantom over the shield that counts the
// objects inside it (a shield does not come up while something is inside).
// Nothing makes one: CEShield::intruderChecker stays null.
class CEShieldIntruderChecker : public PhySys::CObjectCB
{
public:
	virtual ~CEShieldIntruderChecker()
	{
		if (phantom != nullptr)
		{
			PhySys::DestroyPhantom(phantom);
		}
	}

	void attach(CEShield* shield);

	void detach()
	{
		intruders = -1;
		PhySys::DestroyPhantom(phantom);
		phantom = nullptr;
	}

	virtual void enter(const CObject*)
	{
		intruders++;
	}

	virtual void leave(const CObject*)
	{
		intruders--;
	}

	void* phantom;
	int intruders;							// -1 while there is no phantom
};

// A phantom of the shield's surface part in the owner's physics, where the
// shield is mounted.
void CEShieldIntruderChecker::attach(CEShield* shield)
{
	if (phantom != nullptr)
	{
		detach();
	}
	if (shield == nullptr)
	{
		return;
	}
	CObject* const owner = shield->GetPhysicsOwner();
	if (owner == nullptr)
	{
		return;
	}
	PhySys::PhantomParms parms;
	strcpy(parms.collisionGroup, PhySys::GetCollisionGroup(owner));
	parms.system = owner->system;
	shield->GetConnectionPosition(&parms.position, &parms.orientation);
	parms.callback = this;
	parms.fullCollision = true;

	const PartName name = DALib::Engine->get_instance_part_name(shield->GetRootIndex());
	const PhyArch::Part* const part = shield->AttachedEquipArch()->get_phy_part(name.crc);
	if (part != nullptr)
	{
		PhySys::CreatePhantom(parms, *part, phantom);
		PhySys::AttachPhantom(owner, phantom);
		intruders = 0;
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Couldn't find shield geometry for shield intruder-checker: %s.",
			__FILE__, __LINE__, owner->get_archetype()->archID.get_string());
	}
}

float ShieldEquipConsts::HULL_DAMAGE_FACTOR = 1.0f;

// A shield disappears when it is destroyed; it starts active.
CEShield::CEShield(CEqObj* owner, unsigned short id, const Archetype::Shield* archetype, bool temporary) :
	CAttachedEquip(SHIELD_TYPE, owner, id, archetype, temporary), online(false), hitPoints(0.0f), rebuildTime(0.0),
	shieldGenArch(nullptr), offlineThreshold(0.0f), offlineRebuildTime(0.0f), maxHitPoints(0.0f), intruderChecker(nullptr)
{
	fate = DamageEntry::SOF_DISAPPEAR;
	Activate(true);
}

CEShield::~CEShield()
{
	Destroy();
}

const Archetype::Shield* CEShield::ShieldArch() const
{
	return static_cast<const Archetype::Shield*>(archetype);
}

CEShield* CEShield::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == SHIELD_TYPE)
	{
		return static_cast<CEShield*>(equip);
	}
	return nullptr;
}

const CEShield* CEShield::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

// A shield's fate is fixed.
void CEShield::SetFate(DamageEntry::SubObjFate)
{
}

// Functioning while the shield is up.
bool CEShield::IsFunctioning() const
{
	return CEquip::IsFunctioning() && online;
}

// A shield that is down comes back up once it can.
bool CEShield::Update(float delta, unsigned int flags)
{
	if (!IsFunctioning() && IsActive() && CanActivate())
	{
		Notify(INotify::UPDATE_SHIELD_HEALTH, nullptr);
		Activate_Internal(true);
	}
	return CAttachedEquip::Update(delta, flags);
}

// The generators no longer feed this shield, and the intruder checker goes.
void CEShield::Destroy()
{
	for (CEShieldGenerator* generator : generators)
	{
		generator->shield = nullptr;
	}
	generators.clear();
	delete intruderChecker;
	CAttachedEquip::Destroy();
}

// The shield follows the equipment's activation (raised only when it can
// be).
bool CEShield::Activate(bool on)
{
	CEquip::Activate(on);
	if (!IsActive())
	{
		Activate_Internal(false);
		return false;
	}
	if (CanActivate())
	{
		Activate_Internal(true);
	}
	return true;
}

// The hit points, capped. A shield worn down to its offline threshold drops
// until its rebuild time has passed; one that is down comes back up once it
// can.
void CEShield::SetHitPoints(float hit_pts)
{
	if (hit_pts > maxHitPoints)
	{
		hit_pts = maxHitPoints;
	}
	hitPoints = hit_pts;
	if (IsFunctioning())
	{
		if (GetOfflineThreshold() >= GetRelativeHealth())
		{
			Notify(INotify::SHIELD_OFFLINE, nullptr);
			rebuildTime = GetOfflineRebuildTime() + Timing::GetGlobalTime();
			Activate_Internal(false);
		}
	}
	else if (IsActive() && CanActivate())
	{
		Notify(INotify::UPDATE_SHIELD_HEALTH, nullptr);
		Activate_Internal(true);
	}
}

// The shield's part of the owner is flagged as a shield, the model collides
// while the shield is up, and the shield's instance gets the bounding sphere
// of the owner's physics (in the instance's frame).
bool CEShield::Connect(const char* hardpoint)
{
	const bool result = CAttachedEquip::Connect(hardpoint);
	if (result)
	{
		CObject* const object = attachment->GetPhysicsOwner();
		object->flag_part_as_shield(object->inst_to_part(attachment->GetRootIndex()));
		attachment->EnableCollisions(online);
		AttachIntruderChecker();

		const INSTANCE_INDEX root = attachment->GetRootIndex();
		Vector center;
		const float radius = attachment->GetPhysicsOwner()->get_physical_radius_r(center);
		center = DALib::Engine->get_transform(root).inverse_rotate_translate(center);
		DALib::Engine->set_instance_bounding_sphere(root, EN_DONT_RECURSE, radius, center);
	}
	return result;
}

void CEShield::Disconnect()
{
	DestroyIntruderChecker();
	CAttachedEquip::Disconnect();
}

// A generator feeds the shield: the toughest generator's archetype is the
// shield's, the offline threshold is the generators' mean, the rebuild time
// their longest, and the generator's capacity is added to the shield's (and
// to its hit points).
void CEShield::AddGen(CEShieldGenerator* generator)
{
	const Archetype::ShieldGenerator* const arch = generator->ShieldGenArch();
	if (shieldGenArch == nullptr || shieldGenArch->toughness < arch->toughness)
	{
		shieldGenArch = arch;
	}
	const int count = static_cast<int>(generators.size());
	offlineThreshold = (count * offlineThreshold + arch->offlineThreshold) / (count + 1);
	if (arch->offlineRebuildTime > offlineRebuildTime)
	{
		offlineRebuildTime = arch->offlineRebuildTime;
	}
	const float capacity = arch->maxCapacity;
	maxHitPoints += capacity;
	SetHitPoints(GetHitPoints() + capacity);
	generators.push_back(generator);
	Update(0.0f, 0);
}

// The generator no longer feeds the shield: the generators left decide the
// shield's values again (announced when the archetype changes); without any
// capacity the shield is empty.
void CEShield::RemGen(CEShieldGenerator* generator)
{
	const Archetype::ShieldGenerator* const old_arch = shieldGenArch;
	shieldGenArch = nullptr;
	offlineThreshold = 0.0f;
	offlineRebuildTime = 0.0f;
	maxHitPoints = 0.0f;

	std::vector<CEShieldGenerator*>::iterator it = generators.begin();
	while (it != generators.end())
	{
		if (*it == generator)
		{
			it = generators.erase(it);
		}
		else
		{
			const Archetype::ShieldGenerator* const arch = (*it)->ShieldGenArch();
			if (shieldGenArch == nullptr || shieldGenArch->toughness < arch->toughness)
			{
				shieldGenArch = arch;
			}
			offlineThreshold += arch->offlineThreshold;
			if (arch->offlineRebuildTime > offlineRebuildTime)
			{
				offlineRebuildTime = arch->offlineRebuildTime;
			}
			maxHitPoints += arch->maxCapacity;
			++it;
		}
	}

	if (shieldGenArch != nullptr && shieldGenArch->get_id() != old_arch->get_id())
	{
		Notify(INotify::REMOVE_SHIELD_GENERATOR, nullptr);
	}
	if (generators.size() != 0)
	{
		offlineThreshold /= generators.size();
	}
	if (maxHitPoints == 0.0f)
	{
		SetHitPoints(0.0f);
	}
	Update(0.0f, 0);
}

// The phantom collides only while the shield is down.
void CEShield::AttachIntruderChecker()
{
	if (intruderChecker != nullptr)
	{
		intruderChecker->attach(this);
		PhySys::SetCollisionStatePhantom(intruderChecker->phantom, !online);
	}
}

void CEShield::DestroyIntruderChecker()
{
	if (intruderChecker != nullptr)
	{
		intruderChecker->detach();
	}
}

// The mean of the generators' modifiers for that weapon type against their
// shield types (1 without generators).
float CEShield::GetWeaponModifier(const ID_String& weapon_type) const
{
	float sum = 0.0f;
	for (const CEShieldGenerator* generator : generators)
	{
		sum += WeaponModDB_get_modifier(weapon_type, generator->ShieldGenArch()->shieldType);
	}
	const float count = static_cast<float>(generators.size());
	if (count != 0.0f)
	{
		return sum / count;
	}
	return 1.0f;
}

// The rebuild time has passed, the shield is healthy enough and nothing is
// inside it.
bool CEShield::CanActivate() const
{
	return Timing::GetGlobalTime() >= rebuildTime && GetOfflineThreshold() < GetRelativeHealth() &&
		(intruderChecker == nullptr || intruderChecker->intruders == 0);
}

// Nothing for a shield without hit points.
void CEShield::ShieldBatteryBoost(float amount)
{
	if (maxHitPoints > 0.0f)
	{
		rebuildTime = 0.0;
		SetHitPoints(amount);
	}
}

// The shield is raised or dropped: the model's collisions and the phantom's
// follow, and the change is announced.
bool CEShield::Activate_Internal(bool on)
{
	if (online != on)
	{
		if (attachment != nullptr)
		{
			attachment->EnableCollisions(on);
			if (intruderChecker != nullptr)
			{
				PhySys::SetCollisionStatePhantom(intruderChecker->phantom, !on);
			}
			online = on;
			Notify(INotify::SET_SHIELD_INTERNAL, &online);
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
				"Tried to change change activation state on non-connected shield.");
		}
	}
	return online;
}

CEShieldGenerator::CEShieldGenerator(CEqObj* owner, unsigned short id, const Archetype::ShieldGenerator* archetype,
	bool temporary) : CAttachedEquip(SHIELD_GENERATOR_TYPE, owner, id, archetype, temporary), shield(nullptr), unknown50(0)
{
	lastUpdate = Timing::GetGlobalTime();
	Activate(true);
}

CEShieldGenerator::~CEShieldGenerator()
{
	Destroy();
}

const Archetype::ShieldGenerator* CEShieldGenerator::ShieldGenArch() const
{
	return static_cast<const Archetype::ShieldGenerator*>(archetype);
}

CEShieldGenerator* CEShieldGenerator::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == SHIELD_GENERATOR_TYPE)
	{
		return static_cast<CEShieldGenerator*>(equip);
	}
	return nullptr;
}

const CEShieldGenerator* CEShieldGenerator::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

// Functioning while it feeds a shield.
bool CEShieldGenerator::IsFunctioning() const
{
	return CEquip::IsFunctioning() && IsLinked();
}

// The generator draws its constant power from the owner, and while the
// shield is not full the rebuild power too, with which it recharges the
// shield; without the power it does neither. The time step is the clock's
// since the last update, not the one given.
bool CEShieldGenerator::Update(float delta, unsigned int flags)
{
	delta = static_cast<float>(Timing::GetGlobalTime() - lastUpdate);
	lastUpdate = Timing::GetGlobalTime();
	if (IsFunctioning())
	{
		const bool charging = shield->GetRelativeHealth() < 1.0f;
		float power = delta * ShieldGenArch()->constantPowerDraw;
		if (charging)
		{
			power += delta * ShieldGenArch()->rebuildPowerDraw;
		}
		const float available = owner->get_power();
		if (power <= available)
		{
			owner->set_power(available - power);
			if (charging)
			{
				shield->SetHitPoints(shield->GetHitPoints() + delta * ShieldGenArch()->regenerationRate);
			}
		}
	}
	return CAttachedEquip::Update(delta, flags);
}

void CEShieldGenerator::Destroy()
{
	UnLinkShield();
	CAttachedEquip::Destroy();
}

void CEShieldGenerator::LinkShield(CEShield* linked)
{
	shield = linked;
	linked->AddGen(this);
}

void CEShieldGenerator::UnLinkShield()
{
	if (shield != nullptr)
	{
		shield->RemGen(this);
		shield = nullptr;
	}
}
