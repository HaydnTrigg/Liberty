using System;
using Liberty.Client.Common;
using Liberty.Engine.Scene;

namespace Liberty.Client.Flight;

public class ClientTradeLaneEquip : ClientEquip
{
    public class RingAnimation : AnimationDatabase.ManualChannel
    {
        public override EngineInstance? GetInstance() => Instance;

        public EngineInstance? Instance;

        public ClientTradeLaneEquip? Ring;

        public override void Update(float delta)
        {
            float angle = Require(Ring).Angle * MathConstants.DegreesToRadians;
            Instance?.SetJointState(new ReadOnlySpan<float>(in angle));
        }
    }

    public readonly ClientTradeLaneEquip.RingAnimation Left = new();

    public readonly ClientTradeLaneEquip.RingAnimation Right = new();

    public float Angle;

    public float Speed;

    public int DisableCount;

    private ArchetypeClient.TradeLane LaneArchetype =>
        TradeLane.GetLaneArchetype(RequiredEquipment);

    public ClientTradeLaneEquip(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
        Angle = 0.0f;
        Speed = 0.0f;
        Left.Instance = null;
        Right.Instance = null;
        Speed = LaneArchetype.SpinMax;
        FindRings();
        CreateEffects();
        LaneArchetype.LoadEffects();
    }

    public override void Delete()
    {
        LaneArchetype.UnloadEffects();
        base.Delete();
    }

    public void FindRings()
    {
        if (RequiredEquipment.GetOwner().Instance is not EngineInstance root)
        {
            return;
        }
        foreach (EngineInstance child in root.Descendants)
        {
            string name = child.PartName.Name ?? "";

            ClientTradeLaneEquip.RingAnimation? ring;
            ClientTradeLaneEquip.RingAnimation? other;
            if (string.CompareOrdinal(name, "TLR_Right") == 0)
            {
                ring = Right;
                other = Left;
            }
            else if (string.CompareOrdinal(name, "TLR_Left") == 0)
            {
                ring = Left;
                other = Right;
            }
            else
            {
                continue;
            }

            ring.Instance = child;
            ring.Ring = this;
            if (other.Instance != null)
            {
                break;
            }
        }
    }

    public void CreateEffects()
    {
        ClientGameObject? @object = Owner;
        EngineInstance? instance = @object.GetInstance();
        ArchetypeClient.TradeLane archetype = LaneArchetype;

        EngineInstance? part = null;
        HardpointInfo hardpoint = default;
        EffectArchetype? effect = EffectArchetype.Find(archetype.RingTube.Id);
        if (effect != null)
        {
            if (Hierarchy.FindHardpointInParentSpace(instance, TradeLane.s_rightLaneHardpoint, ref part, ref hardpoint))
            {
                Transform transform = new Transform(hardpoint.Orientation, hardpoint.Point);
                CreateEffectFactory.Basic.Create(effect, @object, instance, transform, null);
            }
            if (Hierarchy.FindHardpointInParentSpace(instance, TradeLane.s_leftLaneHardpoint, ref part, ref hardpoint))
            {
                Transform transform = new Transform(hardpoint.Orientation, hardpoint.Point);
                CreateEffectFactory.Basic.Create(effect, @object, instance, transform, null);
            }
        }

        effect = EffectArchetype.Find(archetype.RingShield.Id);
        if (effect != null && Hierarchy.FindHardpointInParentSpace(instance, "HpShield01", ref part, ref hardpoint))
        {
            Transform transform = new Transform(hardpoint.Orientation, hardpoint.Point);
            CreateEffectFactory.Basic.Create(effect, @object, instance, transform, null);
        }
    }

    public override bool Update(float delta)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.TradeLanes))
        {
            return true;
        }

        ArchetypeClient.TradeLane archetype = LaneArchetype;
        if (DisableCount == 0)
        {
            Speed += delta * archetype.SpinAcceleration;
            if (Speed > archetype.SpinMax)
            {
                Speed = archetype.SpinMax;
            }
        }
        else
        {
            Speed -= delta * archetype.SpinAcceleration;
            if (Speed < 0.0f)
            {
                Speed = 0.0f;
            }
        }

        Angle += delta * Speed;
        while (Angle > 360.0f)
        {
            Angle -= 360.0f;
        }

        if (Left.Instance != null)
        {
            AnimationDatabase.Add(Left);
        }
        if (Right.Instance != null)
        {
            AnimationDatabase.Add(Right);
        }
        return true;
    }
}
