using System;

namespace Liberty.Client.Flight;

public class JumpGateEffect
{
    public JumpGateEffectDescriptor? GetDescriptor()
    {
        return Descriptor;
    }

    public JumpGateEffectDescriptor? Descriptor;
    public ClientSolar? Solar;
    public float TimeOpen;
    public bool Closed;
    public JumpGateGlow[] Glows = Arrays.New<JumpGateGlow>(JumpGateEffectDescriptor.MaxGlows);

    public JumpGateEffect(ClientSolar? gate)
    {
        Solar = gate;
        Descriptor = null;
        TimeOpen = 0.0f;
        Closed = false;
        if (Solar == null)
        {
            GameLog.Error("null solar passed to JumpGateEffect constructor");
            return;
        }

        IdString name = Solar.JumpEffect;
        if (name.IsEmpty())
        {
            name.Id = NicknameId.Create("jump_effect_default");
        }
        foreach (JumpGateEffectDescriptor candidate in JumpEffect.s_gateEffects)
        {
            if (name.Id == candidate.Nickname.Id)
            {
                Descriptor = candidate;
                break;
            }
        }
        if (Descriptor == null)
        {
            GameLog.Error($"Missing jump effect: {name.GetString()}");
            return;
        }

        int index = 0;
        global::Liberty.Engine.Scene.HardpointInfo hardpoint = default;
        for (int glowIndex = 0; glowIndex < Descriptor.GlowCount; glowIndex++)
        {
            if (Hierarchy.FindHardpointInParentSpace(Solar.GetIndex(), Descriptor.Glows[glowIndex].Hardpoint, ref index, ref hardpoint))
            {
                Glows[glowIndex].Position = hardpoint.Point;
            }
            Glows[glowIndex].CreateTime = Descriptor.Glows[glowIndex].CreateTime;
        }
    }

    protected virtual void Destruct()
    {
        if (Descriptor != null)
        {
            for (int glowIndex = 0; glowIndex < Descriptor.GlowCount; glowIndex++)
            {
                Require(Solar).Effects.Remove(Glows[glowIndex].Effect);
            }
        }
        for (int glowIndex = Glows.Length - 1; glowIndex >= 0; glowIndex--)
        {
            Glows[glowIndex].Delete();
        }
    }

    public void Delete() => Destruct();

    public void Update(float seconds)
    {
        if (!Closed)
        {
            TimeOpen += seconds;
        }

        for (int glowIndex = 0; Descriptor != null && glowIndex < Descriptor.GlowCount; glowIndex++)
        {
            if (!Glows[glowIndex].Created && TimeOpen > Glows[glowIndex].CreateTime)
            {
                Glows[glowIndex].Created = true;
                if (!CreateEffectFactory.Basic.Create(Descriptor.Glows[glowIndex].Effect, Solar, Require(Solar).GetIndex(), new Transform(Glows[glowIndex].Position), Glows[glowIndex].Effect))
                {
                    GameLog.Warning($"jump gate effect number ({glowIndex}) named ({Descriptor.Glows[glowIndex].Effect.GetString()}) did not create.");
                }
            }
        }
    }

    public void Close()
    {
        Closed = true;
    }
}
