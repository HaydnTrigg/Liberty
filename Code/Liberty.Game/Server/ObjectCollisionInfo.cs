namespace Liberty.Game.Server;

public struct ObjectCollisionInfo
{
    public ObjectId Attacker;
    public ObjectId Target;
    public ushort TargetSubObject;
    public float Damage;
}
