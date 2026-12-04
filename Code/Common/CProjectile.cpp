#include "Archetype.h"
#include "CProjectile.h"

/*
 * CProjectile.cpp
 *
 * The lifetime and the owner's safe time of a projectile.
 */

// The lifetime is set by init.
CProjectile::CProjectile(CObject::Class object_class) : CSimple(object_class), owner(0), ownerSafeTime(0.0f)
{
}

// The owner from the parameters; the lifetime and the owner's safe time from
// the archetype.
void CProjectile::init(const CreateParms& parms)
{
	owner = parms.owner;
	CSimple::init(parms);
	lifetime = projarch()->lifeTime;
	ownerSafeTime = projarch()->ownerSafeTime;
}

// Counts the lifetime and the owner's safe time down; when the safe time runs
// out the projectile may hit its owner (expire_safe_time).
int CProjectile::update(float delta, unsigned int flags)
{
	CSimple::update(delta, flags);
	lifetime -= delta;
	if (ownerSafeTime > 0.0f)
	{
		ownerSafeTime -= delta;
		if (ownerSafeTime <= 0.0f)
		{
			ownerSafeTime = 0.0f;
			expire_safe_time();
		}
	}
	return 0;
}

// True while the safe time is not 0 (a negative one included).
bool CProjectile::is_owner_safe() const
{
	return ownerSafeTime < 0.0f || ownerSafeTime > 0.0f;
}
