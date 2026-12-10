
namespace Liberty.Client;
using static Liberty.Client.JumpEffect_cpp;

public partial class JumpGateGlowDesc
{
    public ID_String effect = new();
    public string hp = "";
    public float time = 0.0f;
}

public partial class JumpGateEffectDesc
{
    public ID_String nickname = new();
    public JumpGateGlowDesc[] glows = Arrays.New<JumpGateGlowDesc>(5);
    public int count = 0;
    public float jumpOutTime = 0.0f;
    public float jumpOutTunnelTime = 0.0f;
    public float jumpInTunnelTime = 0.0f;
    public float jumpInTime = 0.0f;
    public float killTimeBeforeDone = 0.0f;
    public ID_String jumpTunnelEffect = new();
    public ID_String jumpTunnel = new();
    public global::Liberty.Client.RGB jumpAmbient;
    public global::Liberty.Client.RGB jumpBackgroundColor;
}

public partial class JumpShipEffectDesc
{
    public ID_String jumpOutEffect = new();
    public ID_String jumpInEffect = new();
    public ID_String jumpDoneEffectPlayer = new();
    public ID_String jumpDoneEffectNonplayer = new();
}

public partial class JumpParticles : ParticleEffect
{
    public JumpParticles() : base(EFT_JUMP_EFFECTS)
    {
    }

    public override bool update_visibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        shown = true;
        return shown;
    }
}

public partial class jump_effect_factory_factory : CreateEffectFactory
{
    public override Effect? create_effect()
    {
        return new JumpParticles();
    }

    public override Sound.Source? create_sound()
    {
        return new Sound.Source3D();
    }

    public override GameLight? create_light()
    {
        return new GameLight();
    }
}

public partial class JumpGateEffect
{
    public JumpGateEffect(Solar? gate)
    {
        solar = gate;
        desc = null;
        time = 0.0f;
        closed = false;
        position = new Vector(0.0f, 0.0f, 0.0f);
        if (solar == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/space/JumpEffect.cpp", 283, "null solar passed to JumpGateEffect constructor");
            return;
        }

        ID_String name = solar.jumpEffect;
        if (name.IsEmpty())
        {
            name.id = CreateID("jump_effect_default");
        }
        foreach (JumpGateEffectDesc it in jumpGateEffects)
        {
            if (name.id == it.nickname.id)
            {
                desc = it;
                break;
            }
        }
        if (desc == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Missing jump effect: %s\n", "Lancer/space/JumpEffect.cpp", 302, name.get_string());
            return;
        }

        int index = 0;
        global::Liberty.Engine.Scene.HardpointInfo info = default;
        Archetype.Solar arch = (Archetype.Solar)CSolar.cast(solar)!.archetype!;
        if (FindHardpoint_PS(solar.get_index(), arch.jumpOutHp.value, ref index, ref info))
        {
            position = info.Point;
        }
        for (int i = 0; i < desc.count; i++)
        {
            if (FindHardpoint_PS(solar.get_index(), desc.glows[i].hp, ref index, ref info))
            {
                glows[i].position = info.Point;
            }
            glows[i].time = desc.glows[i].time;
        }
    }

    protected virtual void Destruct()
    {
        if (desc != null)
        {
            for (int i = 0; i < desc.count; i++)
            {
                solar!.effects.remove(glows[i].effect);
            }
        }
        for (int i = glows.Length - 1; i >= 0; i--)
        {
            glows[i].Delete();
        }
        effect.Delete();
    }

    public void Delete() => Destruct();

    public void update(float dt)
    {
        if (!closed)
        {
            time += dt;
        }

        for (int i = 0; desc != null && i < desc.count; i++)
        {
            if (!glows[i].created && time > glows[i].time)
            {
                glows[i].created = true;
                if (!basicEffectFactory.create(desc.glows[i].effect, solar, solar!.get_index(), new Transform(glows[i].position), glows[i].effect))
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: jump gate effect number (%d) named (%s) did not create.",
                        "Lancer/space/JumpEffect.cpp", 351, i, desc.glows[i].effect.get_string());
                }
            }
        }
    }

    public void close()
    {
        closed = true;
    }
}

public partial class JumpEffect
{

    public void init(Ship? owner)
    {
        shipDesc = GetJumpShipEffect();
        if (shipDesc == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/space/JumpEffect.cpp", 369, "no JumpShipEffect descriptor found");
        }
        tunnel = null;
        unknown6C = false;
        tunnelEffectStopped = false;
        time = 0.0f;
        jumpingIn = false;
        jumpOutTime = 0.0f;
        jumpOutTunnelTime = 5.0f;
        jumpInTunnelTime = 5.0f;
        jumpInTime = 0.0f;
        killTime = 0.5f;
        ambient = null;
        backgroundColor = null;
        ship = owner;
    }

    public JumpEffect(Ship? owner, Solar? gate)
    {
        init(owner);
        if (gate == null || owner == null)
        {
            return;
        }

        JumpGateEffect? gateEffect = gate.get_jump_gate_effect();
        JumpGateEffect? temporary = null;
        if (gateEffect == null)
        {
            gateEffect = temporary = new JumpGateEffect(gate);
        }

        JumpGateEffectDesc? desc = gateEffect.get_desc();
        if (desc != null)
        {
            uint type = 0;
            gate.get_type(ref type);
            jumpOutTime = (type & OBJ_JUMP_HOLE) != 0 ? 0.0f : desc.jumpOutTime;
            jumpOutTunnelTime = desc.jumpOutTunnelTime;
            jumpInTunnelTime = desc.jumpInTunnelTime;
            jumpInTime = desc.jumpInTime;
            killTime = desc.killTimeBeforeDone;
            tunnelEffectName = desc.jumpTunnelEffect;
            ambient = desc.jumpAmbient;
            backgroundColor = desc.jumpBackgroundColor;
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/space/JumpEffect.cpp", 420, "no jump descriptor in JumpGateEffect");
        }

        CSolar? solar = CSolar.cast(gate);
        int index = solar!.get_index();
        Archetype.Solar arch = (Archetype.Solar)solar.eqobjarch()!;
        int hp = 0;
        global::Liberty.Engine.Scene.HardpointInfo info = default;
        if (FindHardpoint_PS(index, arch.jumpOutHp.value, ref hp, ref info))
        {
            HardpointToWorld(index, ref info);
            transform = new Transform(info.Orientation, info.Point);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Hardpoint (%s) not found on jumpgate", "Lancer/space/JumpEffect.cpp", 436,
                arch.jumpOutHp.value);
            transform = Transform.Identity;
        }

        if (ship == Space_GetPlayer())
        {
            if (desc != null)
            {
                tunnel = GateTunnel_Get(desc.jumpTunnel);
                if (tunnel == null)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: gate tunnel '%s' not found.", "Lancer/space/JumpEffect.cpp", 449,
                        desc.jumpTunnel.get_string());
                }
            }
            if (tunnel != null)
            {
                tunnel.set_ship(ship);
                tunnel.transform = transform;
            }
            destSystem = solar.get_dest_system();
        }

        temporary?.Delete();
    }

    public JumpEffect(Ship? owner)
    {
        init(owner);
        jumpInTime = 0.5f;
    }

    protected virtual void Destruct()
    {
        outEffect.stop();
        inEffect.stop();
        ship!.effects.remove(doneEffect);
        tunnelEffect.stop();
        doneEffect.Delete();
        inEffect.Delete();
        tunnelEffect.Delete();
        outEffect.Delete();
    }

    public void Delete() => Destruct();

    public void update(float dt)
    {
        if ((ship!.jumpState == 2 || ship.jumpState == 3) && tunnel != null)
        {
            tunnel.update(dt);
        }

        if (ship.jumpState == 4)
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

    public float get_shake()
    {
        switch (ship!.jumpState)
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

    public void jump_out()
    {
        if (tunnel == null)
        {
            return;
        }

        tunnel.set_state(1);
        if (!jumpEffectFactory.create(tunnelEffectName, transform, new Vector(0.0f, 0.0f, 0.0f), tunnelEffect))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: jump out effect (%s) did not create.", "Lancer/space/JumpEffect.cpp", 528,
                tunnelEffectName.get_string());
        }
        tunnelEffectStopped = false;
    }

    public void tunnel_out()
    {
        if (tunnel != null)
        {
            tunnel.set_state(2);
        }

        tunnelEffect.attach(ship, ship!.get_index(), Transform.Identity);
        if (jumpEffectFactory.create(shipDesc!.jumpOutEffect, new Transform(ship.get_position()), new Vector(0.0f, 0.0f, 0.0f), outEffect))
        {
            outEffect.attach(ship, ship.get_index(), Transform.Identity);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: jump out effect (%s) did not create.", "Lancer/space/JumpEffect.cpp", 548,
                shipDesc.jumpOutEffect.get_string());
        }
    }

    public void tunnel_in()
    {
        if (tunnel != null)
        {
            tunnel.set_state(3);
        }

        if (jumpEffectFactory.create(shipDesc!.jumpInEffect, new Transform(ship!.get_position()), new Vector(0.0f, 0.0f, 0.0f), inEffect))
        {
            inEffect.attach(ship, ship.get_index(), Transform.Identity);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: jump in effect (%s) did not create.", "Lancer/space/JumpEffect.cpp", 566,
                shipDesc.jumpInEffect.get_string());
        }
        jumpingIn = true;
    }

    public void in_tunnel()
    {
    }

    public void jump_done()
    {
        if (tunnel != null)
        {
            tunnel.set_state(0);
        }

        Transform at = new Transform(new Vector(0.0f, 0.0f, 0.0f));
        if (ship != Space_GetPlayer())
        {
            ref readonly ID_String effect = ref shipDesc!.jumpDoneEffectNonplayer;
            if (!effect.IsEmpty() && !basicEffectFactory.create(effect, ship, ship!.get_index(), at, doneEffect))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: non-player jump done effect (%s) did not create.",
                    "Lancer/space/JumpEffect.cpp", 590, effect.get_string());
            }
        }
        else
        {
            ref readonly ID_String effect = ref shipDesc!.jumpDoneEffectPlayer;
            if (!effect.IsEmpty() && !basicEffectFactory.create(effect, ship, ship!.get_index(), at, doneEffect))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: player jump done effect (%s) did not create.",
                    "Lancer/space/JumpEffect.cpp", 599, effect.get_string());
            }
        }
    }

    public global::Liberty.Client.RGB? get_ambient()
    {
        return ambient;
    }

    public global::Liberty.Client.RGB? get_color()
    {
        return backgroundColor;
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (tunnel != null)
        {
            tunnel.draw(camera);
        }
    }
}

public static partial class Globals
{
    public static void JumpEffect_Load()
    {
        using INI_Reader ini = new();
        string path = "";

        GetFileSysPath(ref path, clientConfig.jump_effect, null);
        bool opened = ini.open(path, false);
        jumpShipEffect = null;
        if (!opened)
        {
            return;
        }

        while (ini.read_header())
        {
            if (ini.is_header("JumpGateEffect"))
            {
                JumpGateEffectDesc desc = new();
                int effects = 0;
                int hps = 0;
                int times = 0;
                while (ini.read_value())
                {
                    if (ini.is_value("nickname"))
                    {
                        desc.nickname = new ID_String(ini.get_value_string());
                    }
                    else if (ini.is_value("glow_ring_effect"))
                    {
                        ReadGlowValues(ini, ref effects, (int i) => { desc.glows[i].effect = new ID_String(ini.get_indexed_value((uint)i)); });
                    }
                    else if (ini.is_value("glow_ring_hp"))
                    {
                        ReadGlowValues(ini, ref hps, (int i) => { desc.glows[i].hp = ini.get_indexed_value((uint)i); });
                    }
                    else if (ini.is_value("glow_create_time"))
                    {
                        ReadGlowValues(ini, ref times, (int i) => { desc.glows[i].time = (float)ini.value_num((uint)i); });
                    }
                    else if (ini.is_value("jump_out_time"))
                    {
                        desc.jumpOutTime = (float)ini.value_num(0);
                    }
                    else if (ini.is_value("jump_out_tunnel_time"))
                    {
                        desc.jumpOutTunnelTime = (float)ini.value_num(0);
                    }
                    else if (ini.is_value("jump_in_tunnel_time"))
                    {
                        desc.jumpInTunnelTime = (float)ini.value_num(0);
                    }
                    else if (ini.is_value("jump_in_time"))
                    {
                        desc.jumpInTime = (float)ini.value_num(0);
                    }
                    else if (ini.is_value("kill_time_before_done"))
                    {
                        desc.killTimeBeforeDone = (float)ini.value_num(0);
                    }
                    else if (ini.is_value("jump_tunnel_effect"))
                    {
                        desc.jumpTunnelEffect = new ID_String(ini.get_value_string());
                    }
                    else if (ini.is_value("jump_tunnel"))
                    {
                        desc.jumpTunnel = new ID_String(ini.get_value_string());
                    }
                    else if (ini.is_value("jump_ambient"))
                    {
                        desc.jumpAmbient.r = (byte)DoubleToInt(ini.value_num(0));
                        desc.jumpAmbient.g = (byte)DoubleToInt(ini.value_num(1));
                        desc.jumpAmbient.b = (byte)DoubleToInt(ini.value_num(2));
                    }
                    else if (ini.is_value("jump_background_color"))
                    {
                        desc.jumpBackgroundColor.r = (byte)DoubleToInt(ini.value_num(0));
                        desc.jumpBackgroundColor.g = (byte)DoubleToInt(ini.value_num(1));
                        desc.jumpBackgroundColor.b = (byte)DoubleToInt(ini.value_num(2));
                    }
                    else
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Lancer/space/JumpEffect.cpp", 206, "UNKNOWN jumpeffect parameter");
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
                jumpShipEffect = new JumpShipEffectDesc();
                while (ini.read_value())
                {
                    if (ini.is_value("jump_out_effect"))
                    {
                        jumpShipEffect.jumpOutEffect = new ID_String(ini.get_value_string());
                    }
                    else if (ini.is_value("jump_in_effect"))
                    {
                        jumpShipEffect.jumpInEffect = new ID_String(ini.get_value_string());
                    }
                    else if (ini.is_value("jump_done_effect_player"))
                    {
                        jumpShipEffect.jumpDoneEffectPlayer = new ID_String(ini.get_value_string());
                    }
                    else if (ini.is_value("jump_done_effect_nonplayer"))
                    {
                        jumpShipEffect.jumpDoneEffectNonplayer = new ID_String(ini.get_value_string());
                    }
                    else
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Lancer/space/JumpEffect.cpp", 243,
                            "UNKNOWN jump ship effect parameter");
                    }
                }
            }
        }
    }

    public static void JumpEffect_Unload()
    {
        jumpGateEffects.clear();
        jumpShipEffect = null;
    }

    public static void CensusJumpEffect(CensusWriter census)
    {
        bool load = jumpGateEffects.empty() && jumpShipEffect == null;
        if (load)
        {
            JumpEffect_Load();
        }

        census.section("client.jump_effect");
        int index = 0;
        foreach (JumpGateEffectDesc desc in jumpGateEffects)
        {
            using CensusScope scope = new(census, "jump_gate_effect[%d]", index++);
            census.hex("nickname", desc.nickname.id);
            census.integer("glow.count", desc.count);
            for (int i = 0; i < 5; i++)
            {
                using CensusScope glow = new(census, "glow[%d]", i);
                census.hex("effect", desc.glows[i].effect.id);
                census.text("hp", desc.glows[i].hp);
                census.real("time", desc.glows[i].time);
            }
            census.real("jump_out_time", desc.jumpOutTime);
            census.real("jump_out_tunnel_time", desc.jumpOutTunnelTime);
            census.real("jump_in_tunnel_time", desc.jumpInTunnelTime);
            census.real("jump_in_time", desc.jumpInTime);
            census.real("kill_time_before_done", desc.killTimeBeforeDone);
            census.hex("jump_tunnel_effect", desc.jumpTunnelEffect.id);
            census.hex("jump_tunnel", desc.jumpTunnel.id);
            census.integer("jump_ambient.r", desc.jumpAmbient.r);
            census.integer("jump_ambient.g", desc.jumpAmbient.g);
            census.integer("jump_ambient.b", desc.jumpAmbient.b);
            census.integer("jump_background_color.r", desc.jumpBackgroundColor.r);
            census.integer("jump_background_color.g", desc.jumpBackgroundColor.g);
            census.integer("jump_background_color.b", desc.jumpBackgroundColor.b);
        }
        {
            using CensusScope scope = new(census, "jump_gate_effect");
            census.integer("count", index);
        }
        census.flag("jump_ship_effect", jumpShipEffect != null);
        if (jumpShipEffect != null)
        {
            using CensusScope scope = new(census, "jump_ship_effect");
            census.hex("jump_out_effect", jumpShipEffect.jumpOutEffect.id);
            census.hex("jump_in_effect", jumpShipEffect.jumpInEffect.id);
            census.hex("jump_done_effect_player", jumpShipEffect.jumpDoneEffectPlayer.id);
            census.hex("jump_done_effect_nonplayer", jumpShipEffect.jumpDoneEffectNonplayer.id);
        }

        if (load)
        {
            JumpEffect_Unload();
        }
    }
}

internal static partial class JumpEffect_cpp
{
    internal static StdList<JumpGateEffectDesc> jumpGateEffects = new(() => new JumpGateEffectDesc());
    internal static JumpShipEffectDesc? jumpShipEffect;
    internal static jump_effect_factory_factory jumpEffectFactory = new();

    internal static void ReadGlowValues(INI_Reader ini, ref int last, global::System.Action<int> set)
    {
        for (int i = 0; i < 5; i++)
        {
            if (!ini.is_value_empty((uint)i))
            {
                last = i + 1;
                set(i);
            }
        }
    }

    internal static JumpShipEffectDesc? GetJumpShipEffect()
    {
        if (jumpShipEffect == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Lancer/space/JumpEffect.cpp", 263,
                "no JumpShipEffectDesc was loaded, creating a default");
            jumpShipEffect = new JumpShipEffectDesc();
        }
        return jumpShipEffect;
    }
}
