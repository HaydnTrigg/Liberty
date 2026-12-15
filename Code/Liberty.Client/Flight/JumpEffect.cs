using System.Collections.Generic;

using System.Diagnostics.CodeAnalysis;

namespace Liberty.Client.Flight;

public class JumpEffect
{
    public float GetJumpOutTime()
    {
        return JumpOutTime;
    }

    public JumpShipEffectDescriptor ShipEffect;
    public float JumpOutTime;
    public float JumpOutTunnelTime;
    public float JumpInTunnelTime;
    public float JumpInTime;
    public float KillTime;
    public IdString TunnelEffectName = new();
    public global::Liberty.Client.Common.Rgb? Ambient;
    public global::Liberty.Client.Common.Rgb? BackgroundColor;
    public GateTunnel? Tunnel;
    public EffectInstance OutEffect = new();
    public EffectInstance TunnelEffect = new();
    public EffectInstance InEffect = new();
    public EffectInstance DoneEffect = new();
    public ClientShip Ship;
    public bool TunnelEffectStopped;
    public float TimeInState;
    public Vector ArrivalPosition;
    public Matrix3 ArrivalOrientation;
    public SystemId DestinationSystem;
    public Transform JumpOutTransform = Transform.Identity;
    public bool JumpingIn;

    public static void Load()
    {
        IniFileReader ini = new();
        string path = "";

        GamePaths.GetFileSystemPath(ref path, ClientConfig.Current.JumpEffect, null);
        bool opened = ini.Open(path);
        JumpEffect.s_shipEffect = null;
        if (!opened)
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("JumpGateEffect"))
            {
                JumpGateEffectDescriptor descriptor = new();
                int effectCount = 0;
                int hardpointCount = 0;
                int timeCount = 0;
                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        descriptor.Nickname = new IdString(ini.GetValueString());
                    }
                    else if (ini.IsValue("glow_ring_effect"))
                    {
                        JumpEffect.ReadGlowValues(ini, ref effectCount, (int glowIndex) => { descriptor.Glows[glowIndex].Effect = new IdString(ini.GetIndexedValue((uint)glowIndex)); });
                    }
                    else if (ini.IsValue("glow_ring_hp"))
                    {
                        JumpEffect.ReadGlowValues(ini, ref hardpointCount, (int glowIndex) => { descriptor.Glows[glowIndex].Hardpoint = ini.GetIndexedValue((uint)glowIndex); });
                    }
                    else if (ini.IsValue("glow_create_time"))
                    {
                        JumpEffect.ReadGlowValues(ini, ref timeCount, (int glowIndex) => { descriptor.Glows[glowIndex].CreateTime = (float)ini.GetValueNumber((uint)glowIndex); });
                    }
                    else if (ini.IsValue("jump_out_time"))
                    {
                        descriptor.JumpOutTime = (float)ini.GetValueNumber(0);
                    }
                    else if (ini.IsValue("jump_out_tunnel_time"))
                    {
                        descriptor.JumpOutTunnelTime = (float)ini.GetValueNumber(0);
                    }
                    else if (ini.IsValue("jump_in_tunnel_time"))
                    {
                        descriptor.JumpInTunnelTime = (float)ini.GetValueNumber(0);
                    }
                    else if (ini.IsValue("jump_in_time"))
                    {
                        descriptor.JumpInTime = (float)ini.GetValueNumber(0);
                    }
                    else if (ini.IsValue("kill_time_before_done"))
                    {
                        descriptor.KillTimeBeforeDone = (float)ini.GetValueNumber(0);
                    }
                    else if (ini.IsValue("jump_tunnel_effect"))
                    {
                        descriptor.JumpTunnelEffect = new IdString(ini.GetValueString());
                    }
                    else if (ini.IsValue("jump_tunnel"))
                    {
                        descriptor.JumpTunnel = new IdString(ini.GetValueString());
                    }
                    else if (ini.IsValue("jump_ambient"))
                    {
                        descriptor.JumpAmbient.R = (byte)DoubleToInt(ini.GetValueNumber(0));
                        descriptor.JumpAmbient.G = (byte)DoubleToInt(ini.GetValueNumber(1));
                        descriptor.JumpAmbient.B = (byte)DoubleToInt(ini.GetValueNumber(2));
                    }
                    else if (ini.IsValue("jump_background_color"))
                    {
                        descriptor.JumpBackgroundColor.R = (byte)DoubleToInt(ini.GetValueNumber(0));
                        descriptor.JumpBackgroundColor.G = (byte)DoubleToInt(ini.GetValueNumber(1));
                        descriptor.JumpBackgroundColor.B = (byte)DoubleToInt(ini.GetValueNumber(2));
                    }
                    else
                    {
                        GameLog.Warning("UNKNOWN jumpeffect parameter");
                    }
                }

                int count = timeCount < hardpointCount ? timeCount : hardpointCount;
                if (effectCount < count)
                {
                    count = effectCount;
                }
                descriptor.GlowCount = count;
                JumpEffect.s_gateEffects.Add(descriptor);
            }
            else if (ini.IsHeader("JumpShipEffect"))
            {
                JumpEffect.s_shipEffect = new JumpShipEffectDescriptor();
                while (ini.ReadValue())
                {
                    if (ini.IsValue("jump_out_effect"))
                    {
                        JumpEffect.s_shipEffect.JumpOutEffect = new IdString(ini.GetValueString());
                    }
                    else if (ini.IsValue("jump_in_effect"))
                    {
                        JumpEffect.s_shipEffect.JumpInEffect = new IdString(ini.GetValueString());
                    }
                    else if (ini.IsValue("jump_done_effect_player"))
                    {
                        JumpEffect.s_shipEffect.JumpDoneEffectPlayer = new IdString(ini.GetValueString());
                    }
                    else if (ini.IsValue("jump_done_effect_nonplayer"))
                    {
                        JumpEffect.s_shipEffect.JumpDoneEffectNonplayer = new IdString(ini.GetValueString());
                    }
                    else
                    {
                        GameLog.Warning("UNKNOWN jump ship effect parameter");
                    }
                }
            }
        }
    }

    public static void Unload()
    {
        JumpEffect.s_gateEffects.Clear();
        JumpEffect.s_shipEffect = null;
    }

    public static void WriteCensus(CensusWriter census)
    {
        bool load = JumpEffect.s_gateEffects.Count == 0 && JumpEffect.s_shipEffect == null;
        if (load)
        {
            Load();
        }

        census.Section("client.jump_effect");
        int index = 0;
        foreach (JumpGateEffectDescriptor descriptor in JumpEffect.s_gateEffects)
        {
            using CensusScope scope = new(census, $"jump_gate_effect[{index++}]");
            census.Hex("nickname", descriptor.Nickname.Id);
            census.Integer("glow.count", descriptor.GlowCount);
            for (int glowIndex = 0; glowIndex < JumpGateEffectDescriptor.MaxGlows; glowIndex++)
            {
                using CensusScope glow = new(census, $"glow[{glowIndex}]");
                census.Hex("effect", descriptor.Glows[glowIndex].Effect.Id);
                census.Text("hp", descriptor.Glows[glowIndex].Hardpoint);
                census.Real("time", descriptor.Glows[glowIndex].CreateTime);
            }
            census.Real("jump_out_time", descriptor.JumpOutTime);
            census.Real("jump_out_tunnel_time", descriptor.JumpOutTunnelTime);
            census.Real("jump_in_tunnel_time", descriptor.JumpInTunnelTime);
            census.Real("jump_in_time", descriptor.JumpInTime);
            census.Real("kill_time_before_done", descriptor.KillTimeBeforeDone);
            census.Hex("jump_tunnel_effect", descriptor.JumpTunnelEffect.Id);
            census.Hex("jump_tunnel", descriptor.JumpTunnel.Id);
            census.Integer("jump_ambient.r", descriptor.JumpAmbient.R);
            census.Integer("jump_ambient.g", descriptor.JumpAmbient.G);
            census.Integer("jump_ambient.b", descriptor.JumpAmbient.B);
            census.Integer("jump_background_color.r", descriptor.JumpBackgroundColor.R);
            census.Integer("jump_background_color.g", descriptor.JumpBackgroundColor.G);
            census.Integer("jump_background_color.b", descriptor.JumpBackgroundColor.B);
        }
        {
            using CensusScope scope = new(census, "jump_gate_effect");
            census.Integer("count", index);
        }
        census.Flag("jump_ship_effect", JumpEffect.s_shipEffect != null);
        if (JumpEffect.s_shipEffect != null)
        {
            using CensusScope scope = new(census, "jump_ship_effect");
            census.Hex("jump_out_effect", JumpEffect.s_shipEffect.JumpOutEffect.Id);
            census.Hex("jump_in_effect", JumpEffect.s_shipEffect.JumpInEffect.Id);
            census.Hex("jump_done_effect_player", JumpEffect.s_shipEffect.JumpDoneEffectPlayer.Id);
            census.Hex("jump_done_effect_nonplayer", JumpEffect.s_shipEffect.JumpDoneEffectNonplayer.Id);
        }

        if (load)
        {
            Unload();
        }
    }

    internal static List<JumpGateEffectDescriptor> s_gateEffects = [];
    internal static JumpShipEffectDescriptor? s_shipEffect;
    internal static JumpEffectFactory s_factory = new();

    internal static void ReadGlowValues(IniFileReader ini, ref int valueCount, global::System.Action<int> setValue)
    {
        for (int valueIndex = 0; valueIndex < JumpGateEffectDescriptor.MaxGlows; valueIndex++)
        {
            if (!ini.IsValueEmpty((uint)valueIndex))
            {
                valueCount = valueIndex + 1;
                setValue(valueIndex);
            }
        }
    }

    internal static JumpShipEffectDescriptor GetShipEffect()
    {
        if (s_shipEffect == null)
        {
            GameLog.Warning("no JumpShipEffectDesc was loaded, creating a default");
            s_shipEffect = new JumpShipEffectDescriptor();
        }
        return s_shipEffect;
    }

    [MemberNotNull(nameof(Ship), nameof(ShipEffect))]
    public void Init(ClientShip owner)
    {
        ShipEffect = GetShipEffect();
        Tunnel = null;
        TunnelEffectStopped = false;
        TimeInState = 0.0f;
        JumpingIn = false;
        JumpOutTime = 0.0f;
        JumpOutTunnelTime = 5.0f;
        JumpInTunnelTime = 5.0f;
        JumpInTime = 0.0f;
        KillTime = 0.5f;
        Ambient = null;
        BackgroundColor = null;
        Ship = owner;
    }

    public JumpEffect(ClientShip owner, ClientSolar? gate)
    {
        Init(owner);
        if (gate == null)
        {
            return;
        }

        JumpGateEffect? gateEffect = gate.GetJumpGateEffect();
        JumpGateEffect? temporary = null;
        if (gateEffect == null)
        {
            gateEffect = temporary = new JumpGateEffect(gate);
        }

        JumpGateEffectDescriptor? descriptor = gateEffect.GetDescriptor();
        if (descriptor != null)
        {
            ObjectType type = ObjectType.None;
            gate.QueryObjectType(ref type);
            JumpOutTime = type == ObjectType.JumpHole ? 0.0f : descriptor.JumpOutTime;
            JumpOutTunnelTime = descriptor.JumpOutTunnelTime;
            JumpInTunnelTime = descriptor.JumpInTunnelTime;
            JumpInTime = descriptor.JumpInTime;
            KillTime = descriptor.KillTimeBeforeDone;
            TunnelEffectName = descriptor.JumpTunnelEffect;
            Ambient = descriptor.JumpAmbient;
            BackgroundColor = descriptor.JumpBackgroundColor;
        }
        else
        {
            GameLog.Error("no jump descriptor in JumpGateEffect");
        }

        Solar solar = gate.CommonSolar();
        int index = solar.GetIndex();
        Archetype.Solar archetype = (Archetype.Solar)solar.EquippedArchetype();
        int hardpointIndex = 0;
        global::Liberty.Engine.Scene.HardpointInfo hardpoint = default;
        if (Hierarchy.FindHardpointInParentSpace(index, archetype.JumpOutHardpoint.Value, ref hardpointIndex, ref hardpoint))
        {
            Hierarchy.HardpointToWorld(index, ref hardpoint);
            JumpOutTransform = new Transform(hardpoint.Orientation, hardpoint.Point);
        }
        else
        {
            GameLog.Error($"Hardpoint ({archetype.JumpOutHardpoint.Value}) not found on jumpgate");
            JumpOutTransform = Transform.Identity;
        }

        if (Ship == Space.GetPlayer())
        {
            if (descriptor != null)
            {
                Tunnel = GateTunnel.Find(descriptor.JumpTunnel);
                if (Tunnel == null)
                {
                    GameLog.Error($"gate tunnel '{descriptor.JumpTunnel.GetString()}' not found.");
                }
            }
            if (Tunnel != null)
            {
                Tunnel.SetShip(Ship);
                Tunnel.Transform = JumpOutTransform;
            }
            DestinationSystem = solar.GetDestinationSystem();
        }

        temporary?.Delete();
    }

    public JumpEffect(ClientShip owner)
    {
        Init(owner);
        JumpInTime = 0.5f;
    }

    protected virtual void Destruct()
    {
        OutEffect.Stop();
        InEffect.Stop();
        Ship.Effects.Remove(DoneEffect);
        TunnelEffect.Stop();
        DoneEffect.Delete();
        InEffect.Delete();
        TunnelEffect.Delete();
        OutEffect.Delete();
    }

    public void Delete() => Destruct();

    public void Update(float seconds)
    {
        if ((Ship.JumpState == JumpState.OutTunnel || Ship.JumpState == JumpState.InTunnel) && Tunnel != null)
        {
            Tunnel.Update(seconds);
        }

        if (Ship.JumpState == JumpState.JumpIn)
        {
            if (!JumpingIn && !TunnelEffectStopped && JumpInTime - KillTime < TimeInState)
            {
                TunnelEffect.Stop();
                TunnelEffectStopped = true;
            }
            if (JumpingIn)
            {
                JumpingIn = false;
            }
        }
    }

    public float GetShake()
    {
        switch (Ship.JumpState)
        {
            case JumpState.JumpOut:
                return JumpOutTime > 0.0f ? 0.015f / JumpOutTime * TimeInState : 0.015f;

            case JumpState.OutTunnel:
            case JumpState.InTunnel:
                return 0.015f;

            case JumpState.JumpIn:
                return JumpInTime > 0.0f ? (1.0f - TimeInState / JumpInTime) * 0.015f : 0.0f;
        }
        return 0.0f;
    }

    public void JumpOut()
    {
        if (Tunnel == null)
        {
            return;
        }

        Tunnel.SetState(GateTunnelState.JumpOut);
        if (!s_factory.Create(TunnelEffectName, JumpOutTransform, new Vector(0.0f, 0.0f, 0.0f), TunnelEffect))
        {
            GameLog.Warning($"jump out effect ({TunnelEffectName.GetString()}) did not create.");
        }
        TunnelEffectStopped = false;
    }

    public void TunnelOut()
    {
        if (Tunnel != null)
        {
            Tunnel.SetState(GateTunnelState.TunnelOut);
        }

        TunnelEffect.Attach(Ship, Ship.GetIndex(), Transform.Identity);
        if (s_factory.Create(ShipEffect.JumpOutEffect, new Transform(Ship.GetPosition()), new Vector(0.0f, 0.0f, 0.0f), OutEffect))
        {
            OutEffect.Attach(Ship, Ship.GetIndex(), Transform.Identity);
        }
        else
        {
            GameLog.Warning($"jump out effect ({ShipEffect.JumpOutEffect.GetString()}) did not create.");
        }
    }

    public void TunnelIn()
    {
        if (Tunnel != null)
        {
            Tunnel.SetState(GateTunnelState.TunnelIn);
        }

        if (s_factory.Create(ShipEffect.JumpInEffect, new Transform(Ship.GetPosition()), new Vector(0.0f, 0.0f, 0.0f), InEffect))
        {
            InEffect.Attach(Ship, Ship.GetIndex(), Transform.Identity);
        }
        else
        {
            GameLog.Warning($"jump in effect ({ShipEffect.JumpInEffect.GetString()}) did not create.");
        }
        JumpingIn = true;
    }

    public void JumpDone()
    {
        if (Tunnel != null)
        {
            Tunnel.SetState(GateTunnelState.JumpDone);
        }

        Transform origin = new Transform(new Vector(0.0f, 0.0f, 0.0f));
        if (Ship != Space.GetPlayer())
        {
            ref readonly IdString effect = ref ShipEffect.JumpDoneEffectNonplayer;
            if (!effect.IsEmpty() && !CreateEffectFactory.Basic.Create(effect, Ship, Ship.GetIndex(), origin, DoneEffect))
            {
                GameLog.Warning($"non-player jump done effect ({effect.GetString()}) did not create.");
            }
        }
        else
        {
            ref readonly IdString effect = ref ShipEffect.JumpDoneEffectPlayer;
            if (!effect.IsEmpty() && !CreateEffectFactory.Basic.Create(effect, Ship, Ship.GetIndex(), origin, DoneEffect))
            {
                GameLog.Warning($"player jump done effect ({effect.GetString()}) did not create.");
            }
        }
    }

    public global::Liberty.Client.Common.Rgb? GetAmbient()
    {
        return Ambient;
    }

    public global::Liberty.Client.Common.Rgb? GetBackgroundColor()
    {
        return BackgroundColor;
    }

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (Tunnel != null)
        {
            Tunnel.Draw(camera);
        }
    }
}
