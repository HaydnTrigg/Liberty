namespace Liberty.Client.Flight;

public class ClientMine : ClientProjectile
{
    public ClientMine() : base((uint)ObjectKind.Mine)
    {
    }

    public override void MakeCommonObject(Archetype.Root? archetype)
    {
        CreateCommonObject(GameObject.Class.Mine, archetype);
        Mine.Cast(((ICommonObjectLink)this).GetCommonObject())!.Open(archetype);
    }

    public override bool FindCommonObject(uint id)
    {
        ((ICommonObjectLink)this).SetCommonObject(GameObject.Find(id, GameObject.Class.Mine));
        return ((ICommonObjectLink)this).GetCommonObject() != null;
    }

    public override void Update(float deltaTime)
    {
        base.Update(deltaTime);
        UpdateCommonObject(deltaTime);
    }

    public override void UpdateZone(float deltaTime)
    {
        FindZoneOnce();
    }

    public override void HitByMunition(CollisionContact collision, ushort subObject, ClientGameObject? munition)
    {
        if (munition != null && Beam.Cast(munition) != null)
        {
            base.HitByMunition(collision, subObject, munition);
        }
    }

    public override Vector GetVelocity()
    {
        if (Fused)
        {
            return new Vector(0.0f, 0.0f, 0.0f);
        }
        return base.GetVelocity();
    }
}
