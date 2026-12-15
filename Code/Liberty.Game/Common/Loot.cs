using System;

namespace Liberty.Game.Common;

public class Loot : SimpleObject
{
    public new class CreateParameters : SimpleObject.CreateParameters
    {
        public ObjectId Owner;
        public StringId IdsName;
        public Archetype.Equipment? Contents;
        public uint Units;
        public float ContentsHitPoints;
        public bool CanAiTractor;
        public bool Temporary;
    }

    public Archetype.Equipment? ContentsArchetype()
    {
        return Contents;
    }

    public Archetype.Equipment RequiredContents => Contents ?? throw new InvalidOperationException("The loot has no contents.");

    public uint GetUnits()
    {
        return Units;
    }

    public void SetUnits(uint count)
    {
        Units = count;
    }

    public float GetContentsHitPoints()
    {
        return ContentsHitPoints;
    }

    public void SetContentsHitPoints(float hitPoints)
    {
        ContentsHitPoints = hitPoints;
    }

    public bool CanAiTractor()
    {
        return TractorableByAi;
    }

    public new static Loot? Cast(GameObject? @object)
    {
        return @object as Loot;
    }

    public new static Loot? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public ObjectId Owner;
    public StringId IdsName;
    public Archetype.Equipment? Contents;
    public uint Units;
    public float ContentsHitPoints;
    public float OwnerSafeTime;
    public bool TractorableByAi;
    public bool Temporary;

    public Loot(GameObject.Class objectClass = GameObject.Class.Loot) : base(objectClass)
    {
        Owner = ObjectId.None;
        IdsName = StringId.None;
        Contents = null;
        Units = 0;
        ContentsHitPoints = 0.0f;
        OwnerSafeTime = 0.0f;
        TractorableByAi = true;
        Temporary = false;
        Type = ObjectType.Loot;
    }

    public virtual void Initialize(Loot.CreateParameters parms)
    {
        Owner = parms.Owner;
        if (Owner != ObjectId.None)
        {
            OwnerSafeTime = GameConstants.LootOwnerSafeTime;
        }
        IdsName = parms.IdsName;
        Contents = parms.Contents;
        Units = parms.Units;
        ContentsHitPoints = parms.ContentsHitPoints;
        TractorableByAi = parms.CanAiTractor;
        Temporary = parms.Temporary;
        base.Initialize(parms);
    }

    public override void InitializePhysics(in Vector velocity, in Vector angularVelocity)
    {
        PhysicsSystem.CreateParameters parms = new();
        parms.Unmovable = false;
        parms.Mass = GetArchetype().Mass;
        parms.System = RequiredObjectDatabase.RequiredSystem.GetId();
        parms.CollisionGroup = PhysicsSystem.CollisionGroupOf(Owner != ObjectId.None ? Owner : Id);
        parms.AnimTechnique = GameObject.AnimAttached;
        PhysicsSystem.MakePhysical(this, parms);
        if (Physical != null)
        {
            PhysicsSystem.AddToVelocity(this, velocity);
            PhysicsSystem.AddToLocalAngularVelocity(this, GetOrientation().Transpose() * angularVelocity);
        }
        else
        {
            GameLog.Error($"Loot.InitializePhysics failed for {GetArchetype().Nickname.GetString()} (containing {RequiredContents.Nickname.GetString()}). Verify its 'DA_archetype' data! NOT ignorable.");
        }
    }

    public override int Update(float delta, UpdateLevel level)
    {
        UpdateZones();
        if (OwnerSafeTime > 0.0f)
        {
            OwnerSafeTime -= delta;
            if (OwnerSafeTime <= 0.0f)
            {
                string group = PhysicsSystem.CollisionGroupOf(Id);
                PhysicsSystem.SetCollisionGroup(this, group);
            }
        }
        return base.Update(delta, level);
    }

    public override void SetHitPoints(float hitPoints)
    {
        if (RequiredContents.Nickname.Id == GetArchetype().Nickname.Id)
        {
            ContentsHitPoints = hitPoints;
        }
        base.SetHitPoints(hitPoints);
    }

    public override StringId GetName()
    {
        if (IdsName != StringId.None)
        {
            return IdsName;
        }
        return RequiredContents.IdsName;
    }
}
