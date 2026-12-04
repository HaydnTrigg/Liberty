#include <list>
#include <string>

#include <Common/Archetype.h>
#include <Common/Common.h>
#include <Common/CSolar.h>
#include <Common/INI_Reader.h>
#include <Common/ObjectType.h>
#include <DACOM/DACOM.h>
#include <EngBase/IHardpoint.h>
#include <RP9/RenderPipeline.h>

#include "Config.h"
#include "space/ClientHandlers.h"
#include "space/CreateEffect.h"
#include "space/EffectTypes.h"
#include "space/GateTunnel.h"
#include "space/JumpEffect.h"
#include "space/JumpGateEffect.h"
#include "space/Solar.h"
#include "space/Space.h"

/*
 * space/JumpEffect.cpp
 *
 * The effects of the jumps. The jump effect ini file (clientConfig.
 * jump_effect) gives the gates' [JumpGateEffect]s, kept by nickname - the
 * glow rings of an open gate, the times of a jump through it, its tunnel and
 * colours - and one [JumpShipEffect], the effects of the jumping ship: out,
 * in, done. A gate or hole that opens keeps a JumpGateEffect (its glow rings
 * made one after the other); a jumping ship keeps a JumpEffect through the
 * jump's states. The jump's own effects come from a factory whose particles
 * are always shown.
 */

// A glow ring of a [JumpGateEffect].
struct JumpGateGlowDesc
{
	ID_String effect;				// glow_ring_effect
	std::string hp;					// glow_ring_hp
	float time = 0.0f;				// glow_create_time
};

// A [JumpGateEffect] of the jump effect ini file.
struct JumpGateEffectDesc
{
	ID_String nickname;
	JumpGateGlowDesc glows[5];
	int count = 0;					// the glow rings (the fewest of the three keys' values)
	float jumpOutTime = 0.0f;		// jump_out_time
	float jumpOutTunnelTime = 0.0f;	// jump_out_tunnel_time
	float jumpInTunnelTime = 0.0f;	// jump_in_tunnel_time
	float jumpInTime = 0.0f;		// jump_in_time
	float killTimeBeforeDone = 0.0f;	// kill_time_before_done
	ID_String jumpTunnelEffect;		// jump_tunnel_effect
	ID_String jumpTunnel;			// jump_tunnel
	RGB jumpAmbient = {};			// jump_ambient
	RGB jumpBackgroundColor = {};	// jump_background_color
};

// The [JumpShipEffect] of the jump effect ini file.
struct JumpShipEffectDesc
{
	ID_String jumpOutEffect;			// jump_out_effect
	ID_String jumpInEffect;				// jump_in_effect
	ID_String jumpDoneEffectPlayer;		// jump_done_effect_player
	ID_String jumpDoneEffectNonplayer;	// jump_done_effect_nonplayer
};

static std::list<JumpGateEffectDesc> jumpGateEffects;
static JumpShipEffectDesc* jumpShipEffect;

// The jump effects' particles: shown everywhere.
struct JumpParticles : public ParticleEffect
{
	JumpParticles() : ParticleEffect(EFT_JUMP_EFFECTS)
	{
	}

	bool update_visibility(float seconds, ICamera* camera) override
	{
		shown = true;
		return shown;
	}
};

// The jump effects' factory.
struct jump_effect_factory_factory : public CreateEffectFactory
{
	Effect* create_effect() override
	{
		return new JumpParticles;
	}

	Sound::Source* create_sound() override
	{
		return new Sound::Source3D;
	}

	GameLight* create_light() override
	{
		return new GameLight;
	}
};

static jump_effect_factory_factory jumpEffectFactory;

// Up to five values of the key, each that is not empty set by 'set'; 'last'
// becomes the number of the last one set.
template <class Set>
static void ReadGlowValues(INI_Reader& ini, int& last, Set set)
{
	for (int i = 0; i < 5; i++)
	{
		if (!ini.is_value_empty(i))
		{
			last = i + 1;
			set(i);
		}
	}
}

void JumpEffect_Load()
{
	INI_Reader ini;
	char path[MAX_PATH];

	GetFileSysPath(path, clientConfig.jump_effect, nullptr);
	const bool opened = ini.open(path, false);
	delete jumpShipEffect;
	jumpShipEffect = nullptr;
	if (!opened)
	{
		return;
	}

	while (ini.read_header())
	{
		if (ini.is_header("JumpGateEffect"))
		{
			JumpGateEffectDesc desc;
			int effects = 0;
			int hps = 0;
			int times = 0;
			while (ini.read_value())
			{
				if (ini.is_value("nickname"))
				{
					desc.nickname = ID_String(ini.get_value_string());
				}
				else if (ini.is_value("glow_ring_effect"))
				{
					ReadGlowValues(ini, effects, [&](int i) { desc.glows[i].effect = ID_String(ini.get_indexed_value(i)); });
				}
				else if (ini.is_value("glow_ring_hp"))
				{
					ReadGlowValues(ini, hps, [&](int i) { desc.glows[i].hp = ini.get_indexed_value(i); });
				}
				else if (ini.is_value("glow_create_time"))
				{
					ReadGlowValues(ini, times, [&](int i) { desc.glows[i].time = static_cast<float>(ini.value_num(i)); });
				}
				else if (ini.is_value("jump_out_time"))
				{
					desc.jumpOutTime = static_cast<float>(ini.value_num(0));
				}
				else if (ini.is_value("jump_out_tunnel_time"))
				{
					desc.jumpOutTunnelTime = static_cast<float>(ini.value_num(0));
				}
				else if (ini.is_value("jump_in_tunnel_time"))
				{
					desc.jumpInTunnelTime = static_cast<float>(ini.value_num(0));
				}
				else if (ini.is_value("jump_in_time"))
				{
					desc.jumpInTime = static_cast<float>(ini.value_num(0));
				}
				else if (ini.is_value("kill_time_before_done"))
				{
					desc.killTimeBeforeDone = static_cast<float>(ini.value_num(0));
				}
				else if (ini.is_value("jump_tunnel_effect"))
				{
					desc.jumpTunnelEffect = ID_String(ini.get_value_string());
				}
				else if (ini.is_value("jump_tunnel"))
				{
					desc.jumpTunnel = ID_String(ini.get_value_string());
				}
				else if (ini.is_value("jump_ambient"))
				{
					desc.jumpAmbient.r = static_cast<U8>(ini.value_num(0));
					desc.jumpAmbient.g = static_cast<U8>(ini.value_num(1));
					desc.jumpAmbient.b = static_cast<U8>(ini.value_num(2));
				}
				else if (ini.is_value("jump_background_color"))
				{
					desc.jumpBackgroundColor.r = static_cast<U8>(ini.value_num(0));
					desc.jumpBackgroundColor.g = static_cast<U8>(ini.value_num(1));
					desc.jumpBackgroundColor.b = static_cast<U8>(ini.value_num(2));
				}
				else
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__, "UNKNOWN jumpeffect parameter");
				}
			}

			int count = times < hps ? times : hps;
			if (effects < count)
			{
				count = effects;
			}
			desc.count = count;
			jumpGateEffects.push_back(desc);
		}
		else if (ini.is_header("JumpShipEffect"))
		{
			// The last one counts.
			delete jumpShipEffect;
			jumpShipEffect = new JumpShipEffectDesc;
			while (ini.read_value())
			{
				if (ini.is_value("jump_out_effect"))
				{
					jumpShipEffect->jumpOutEffect = ID_String(ini.get_value_string());
				}
				else if (ini.is_value("jump_in_effect"))
				{
					jumpShipEffect->jumpInEffect = ID_String(ini.get_value_string());
				}
				else if (ini.is_value("jump_done_effect_player"))
				{
					jumpShipEffect->jumpDoneEffectPlayer = ID_String(ini.get_value_string());
				}
				else if (ini.is_value("jump_done_effect_nonplayer"))
				{
					jumpShipEffect->jumpDoneEffectNonplayer = ID_String(ini.get_value_string());
				}
				else
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
						"UNKNOWN jump ship effect parameter");
				}
			}
		}
	}
}

void JumpEffect_Unload()
{
	jumpGateEffects.clear();
	delete jumpShipEffect;
	jumpShipEffect = nullptr;
}

// The [JumpShipEffect] (a default one - no effects - if the file had none).
static JumpShipEffectDesc* GetJumpShipEffect()
{
	if (!jumpShipEffect)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__,
			"no JumpShipEffectDesc was loaded, creating a default");
		jumpShipEffect = new JumpShipEffectDesc;
	}
	return jumpShipEffect;
}

// ---- JumpGateEffect ------------------------------------------------------

JumpGateEffect::JumpGateEffect(Solar* gate)
{
	// A null solar or a missing [JumpGateEffect] leaves the effect without
	// glow rings (desc null).
	solar = gate;
	desc = nullptr;
	time = 0.0f;
	closed = false;
	position = Vector(0.0f, 0.0f, 0.0f);
	if (!solar)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, "null solar passed to JumpGateEffect constructor");
		return;
	}

	ID_String name = solar->jumpEffect;
	if (name.IsEmpty())
	{
		name.id = CreateID("jump_effect_default");
	}
	for (JumpGateEffectDesc& it : jumpGateEffects)
	{
		if (name.id == it.nickname.id)
		{
			desc = &it;
			break;
		}
	}
	if (!desc)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Missing jump effect: %s\n", __FILE__, __LINE__, name.get_string());
		return;
	}

	// A missing hardpoint leaves its position at the solar's origin.
	INSTANCE_INDEX index;
	HardpointInfo info;
	const Archetype::Solar* arch = static_cast<const Archetype::Solar*>(CSolar::cast(solar)->archetype);
	if (FindHardpoint_PS(solar->get_index(), arch->jumpOutHp.value, index, info))
	{
		position = info.point;
	}
	for (int i = 0; i < desc->count; i++)
	{
		if (FindHardpoint_PS(solar->get_index(), desc->glows[i].hp.c_str(), index, info))
		{
			glows[i].position = info.point;
		}
		glows[i].time = desc->glows[i].time;
	}
}

JumpGateEffect::~JumpGateEffect()
{
	if (desc)
	{
		for (int i = 0; i < desc->count; i++)
		{
			solar->effects.remove(glows[i].effect);
		}
	}
}

void JumpGateEffect::update(float dt)
{
	// The time stops while the gate closes.
	if (!closed)
	{
		time += dt;
	}

	for (int i = 0; desc && i < desc->count; i++)
	{
		if (!glows[i].created && time > glows[i].time)
		{
			glows[i].created = true;
			if (!basicEffectFactory.create(desc->glows[i].effect, solar, solar->get_index(), Transform(glows[i].position), &glows[i].effect))
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: jump gate effect number (%d) named (%s) did not create.",
					__FILE__, __LINE__, i, desc->glows[i].effect.get_string());
			}
		}
	}
}

void JumpGateEffect::close()
{
	closed = true;
}

// ---- JumpEffect ----------------------------------------------------------

void JumpEffect::init(Ship* owner)
{
	shipDesc = GetJumpShipEffect();
	if (!shipDesc)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, "no JumpShipEffect descriptor found");
	}
	tunnel = nullptr;
	unknown6C = false;
	tunnelEffectStopped = false;
	time = 0.0f;
	jumpingIn = false;
	jumpOutTime = 0.0f;
	jumpOutTunnelTime = 5.0f;
	jumpInTunnelTime = 5.0f;
	jumpInTime = 0.0f;
	killTime = 0.5f;
	ambient = nullptr;
	backgroundColor = nullptr;
	ship = owner;
}

JumpEffect::JumpEffect(Ship* owner, Solar* gate)
{
	// Without a gate or a ship only the defaults are set.
	init(owner);
	if (!gate || !owner)
	{
		return;
	}

	// The gate's times, colours and tunnel effect from its [JumpGateEffect]
	// (a temporary JumpGateEffect if the gate has none open).
	JumpGateEffect* gateEffect = gate->get_jump_gate_effect();
	JumpGateEffect* temporary = nullptr;
	if (!gateEffect)
	{
		gateEffect = temporary = new JumpGateEffect(gate);
	}

	JumpGateEffectDesc* desc = gateEffect->get_desc();
	if (desc)
	{
		unsigned int type = 0;
		gate->get_type(type);
		jumpOutTime = (type & OBJ_JUMP_HOLE) ? 0.0f : desc->jumpOutTime;
		jumpOutTunnelTime = desc->jumpOutTunnelTime;
		jumpInTunnelTime = desc->jumpInTunnelTime;
		jumpInTime = desc->jumpInTime;
		killTime = desc->killTimeBeforeDone;
		tunnelEffectName = desc->jumpTunnelEffect;
		ambient = &desc->jumpAmbient;
		backgroundColor = &desc->jumpBackgroundColor;
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, "no jump descriptor in JumpGateEffect");
	}

	// The gate's jump_out_hp in the world.
	CSolar* solar = CSolar::cast(gate);
	const INSTANCE_INDEX index = solar->get_index();
	const Archetype::Solar* arch = static_cast<const Archetype::Solar*>(solar->eqobjarch());
	INSTANCE_INDEX hp;
	HardpointInfo info;
	if (FindHardpoint_PS(index, arch->jumpOutHp.value, hp, info))
	{
		HardpointToWorld(index, info);
		transform = Transform(info.orientation, info.point);
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Hardpoint (%s) not found on jumpgate", __FILE__, __LINE__,
			arch->jumpOutHp.value);
		transform.set_identity();
	}

	// The player's ship gets the gate's tunnel.
	if (ship == Space_GetPlayer())
	{
		if (desc)
		{
			tunnel = GateTunnel_Get(desc->jumpTunnel);
			if (!tunnel)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: gate tunnel '%s' not found.", __FILE__, __LINE__,
					desc->jumpTunnel.get_string());
			}
		}
		if (tunnel)
		{
			tunnel->set_ship(ship);
			tunnel->transform = transform;
		}
		destSystem = solar->get_dest_system();
	}

	delete temporary;
}

JumpEffect::JumpEffect(Ship* owner)
{
	init(owner);
	jumpInTime = 0.5f;
}

JumpEffect::~JumpEffect()
{
	outEffect.stop();
	inEffect.stop();
	ship->effects.remove(doneEffect);
	tunnelEffect.stop();
}

void JumpEffect::update(float dt)
{
	if ((ship->jumpState == 2 || ship->jumpState == 3) && tunnel)
	{
		tunnel->update(dt);
	}

	// Arriving: the tunnel effect stopped kill_time_before_done before the
	// end of jump_in_time.
	if (ship->jumpState == 4)
	{
		if (!jumpingIn && !tunnelEffectStopped && jumpInTime - killTime < time)
		{
			tunnelEffect.stop();
			tunnelEffectStopped = true;
		}
		if (jumpingIn)
		{
			jumpingIn = false;
		}
	}
}

float JumpEffect::get_shake()
{
	switch (ship->jumpState)
	{
	case 1:
		return jumpOutTime > 0.0f ? 0.015f / jumpOutTime * time : 0.015f;

	case 2:
	case 3:
		return 0.015f;

	case 4:
		return jumpInTime > 0.0f ? (1.0f - time / jumpInTime) * 0.015f : 0.0f;
	}
	return 0.0f;
}

void JumpEffect::jump_out()
{
	if (!tunnel)
	{
		return;
	}

	tunnel->set_state(1);
	if (!jumpEffectFactory.create(tunnelEffectName, transform, Vector(0.0f, 0.0f, 0.0f), &tunnelEffect))
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: jump out effect (%s) did not create.", __FILE__, __LINE__,
			tunnelEffectName.get_string());
	}
	tunnelEffectStopped = false;
}

void JumpEffect::tunnel_out()
{
	if (tunnel)
	{
		tunnel->set_state(2);
	}

	tunnelEffect.attach(ship, ship->get_index(), Transform());
	if (jumpEffectFactory.create(shipDesc->jumpOutEffect, Transform(ship->get_position()), Vector(0.0f, 0.0f, 0.0f), &outEffect))
	{
		outEffect.attach(ship, ship->get_index(), Transform());
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: jump out effect (%s) did not create.", __FILE__, __LINE__,
			shipDesc->jumpOutEffect.get_string());
	}
}

void JumpEffect::tunnel_in()
{
	if (tunnel)
	{
		tunnel->set_state(3);
	}

	if (jumpEffectFactory.create(shipDesc->jumpInEffect, Transform(ship->get_position()), Vector(0.0f, 0.0f, 0.0f), &inEffect))
	{
		inEffect.attach(ship, ship->get_index(), Transform());
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: jump in effect (%s) did not create.", __FILE__, __LINE__,
			shipDesc->jumpInEffect.get_string());
	}
	jumpingIn = true;
}

void JumpEffect::in_tunnel()
{
}

void JumpEffect::jump_done()
{
	if (tunnel)
	{
		tunnel->set_state(0);
	}

	const Transform at(Vector(0.0f, 0.0f, 0.0f));
	if (ship != Space_GetPlayer())
	{
		const ID_String& effect = shipDesc->jumpDoneEffectNonplayer;
		if (!effect.IsEmpty() && !basicEffectFactory.create(effect, ship, ship->get_index(), at, &doneEffect))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: non-player jump done effect (%s) did not create.",
				__FILE__, __LINE__, effect.get_string());
		}
	}
	else
	{
		const ID_String& effect = shipDesc->jumpDoneEffectPlayer;
		if (!effect.IsEmpty() && !basicEffectFactory.create(effect, ship, ship->get_index(), at, &doneEffect))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: player jump done effect (%s) did not create.",
				__FILE__, __LINE__, effect.get_string());
		}
	}
}

const RGB* JumpEffect::get_ambient()
{
	return ambient;
}

const RGB* JumpEffect::get_color()
{
	return backgroundColor;
}

void JumpEffect::draw(ICamera* camera)
{
	if (tunnel)
	{
		tunnel->draw(camera);
	}
}
