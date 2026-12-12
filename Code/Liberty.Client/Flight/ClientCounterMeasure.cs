namespace Liberty.Client.Flight;

public class ClientCounterMeasure : ClientProjectile
{
    public ClientCounterMeasure() : base((uint)ObjectKind.Countermeasure)
    {
    }

    public override void HitByMunition(CollisionContact collision, ushort subObject, ClientGameObject? munition)
    {
    }

    public override void MakeCommonObject(Archetype.Root? archetype)
    {
        CreateCommonObject(GameObject.Class.Countermeasure, archetype);
        CounterMeasure.Cast(((ICommonObjectLink)this).GetCommonObject())!.Open(archetype);
    }

    public override bool FindCommonObject(uint id)
    {
        ((ICommonObjectLink)this).SetCommonObject(GameObject.Find(id, GameObject.Class.Countermeasure));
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
}
