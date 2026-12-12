using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class ClientTradeLaneEquip : ClientEquip
{
    public class RingAnimation : AnimationDatabase.ManualChannel
    {
        public override int GetInstance()
        {
            return Instance;
        }

        public int Instance;

        public ClientTradeLaneEquip? Ring;

        public override void Update(float delta)
        {
            float angle = Ring.Angle * MathConstants.DegreesToRadians;
            EngineHost.Engine.SetJointState(GetInstance(), new global::System.ReadOnlySpan<float>(in angle));
        }
    }

    public ClientTradeLaneEquip.RingAnimation Left = new();

    public ClientTradeLaneEquip.RingAnimation Right = new();

    public float Angle;

    public float Speed;

    public int DisableCount;

    public ClientTradeLaneEquip(Equip? equipment, ClientGameObject? owner) : base(equipment, owner)
    {
        Angle = 0.0f;
        Speed = 0.0f;
        DisableCount = 0;
        Left.Instance = -1;
        Right.Instance = -1;
        Speed = TradeLane.GetLaneArchetype(this.Equipment).SpinMax;
        FindRings();
        CreateEffects();
        TradeLane.GetLaneArchetype(this.Equipment).LoadEffects();
    }

    protected override void Destruct()
    {
        TradeLane.GetLaneArchetype(Equipment).UnloadEffects();
        base.Destruct();
    }

    public void FindRings()
    {
        int root = Equipment.GetOwner().GetIndex();
        for (int child = EngineHost.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = EngineHost.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.None, child))
        {
            string? name = EngineHost.Engine.GetInstancePartName(child).Name;
            if (name == null)
            {
                name = "";
            }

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
            if (other.Instance != -1)
            {
                break;
            }
        }
    }

    public void CreateEffects()
    {
        ClientGameObject? @object = Owner;
        int index = @object.GetIndex();
        ArchetypeClient.TradeLane? archetype = TradeLane.GetLaneArchetype(Equipment);

        int part = 0;
        global::Liberty.Engine.Scene.HardpointInfo hardpoint = default;
        EffectArchetype? effect = EffectArchetype.Find(archetype.RingTube.Id);
        if (effect != null)
        {
            if (Hierarchy.FindHardpointInParentSpace(index, TradeLane.s_rightLaneHardpoint, ref part, ref hardpoint))
            {
                Transform transform = new Transform(hardpoint.Orientation, hardpoint.Point);
                CreateEffectFactory.Basic.Create(effect, @object, index, transform, null);
            }
            if (Hierarchy.FindHardpointInParentSpace(index, TradeLane.s_leftLaneHardpoint, ref part, ref hardpoint))
            {
                Transform transform = new Transform(hardpoint.Orientation, hardpoint.Point);
                CreateEffectFactory.Basic.Create(effect, @object, index, transform, null);
            }
        }

        effect = EffectArchetype.Find(archetype.RingShield.Id);
        if (effect != null && Hierarchy.FindHardpointInParentSpace(index, "HpShield01", ref part, ref hardpoint))
        {
            Transform transform = new Transform(hardpoint.Orientation, hardpoint.Point);
            CreateEffectFactory.Basic.Create(effect, @object, index, transform, null);
        }
    }

    public override bool Update(float delta)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.TradeLanes))
        {
            return true;
        }

        ArchetypeClient.TradeLane? archetype = TradeLane.GetLaneArchetype(Equipment);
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

        if (Left.Instance != -1)
        {
            AnimationDatabase.Add(Left);
        }
        if (Right.Instance != -1)
        {
            AnimationDatabase.Add(Right);
        }
        return true;
    }
}
