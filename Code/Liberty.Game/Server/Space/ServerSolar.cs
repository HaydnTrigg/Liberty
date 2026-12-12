using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server.Space;

public class ServerSolar : ServerEquippedObject
{
    public ServerSolar()
    {
    }

    protected override void Destruct()
    {
        base.Kill();
        base.Destruct();
    }

    public void AttachCommonObject(Solar? solar)
    {
        Link.CommonObject = solar;
        solar.AddReference();
    }

    public override void CreateCommonObject(Archetype.Root? archetype)
    {
        Link.CommonObject = GameObject.Alloc(GameObject.Class.Solar);
        archetype.CreateInstance(Link.CommonObject);
        EngineHost.Engine.UpdateInstance(Link.CommonObject.Index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        Link.CommonObject.Open(archetype);
    }

    public override void LinkCommonObject(uint id)
    {
    }

    public override bool Update(float delta)
    {
        if (!base.Update(delta))
        {
            return false;
        }

        ObjectCast.To<Solar>(Link.CommonObject).Update(delta, UpdateFlags.Default);
        return true;
    }

    public override bool ObjectDestroyed(DestroyType type, uint killer)
    {
        if (!base.ObjectDestroyed(type, killer))
        {
            return false;
        }
        StarSystem.RemoveSolar(this);
        return true;
    }

    public override void ProcessDamageHit(in DamageHit hit, DamageList damage)
    {
        if (IsDestructible(this) || hit.SubObject != SubObjectIds.Root)
        {
            base.ProcessDamageHit(hit, damage);
        }
    }

    public override void ProcessMunitionImpact(MunitionImpact impact, DamageList damage)
    {
        if (IsDestructible(this) || impact.SubObject != SubObjectIds.Root)
        {
            base.ProcessMunitionImpact(impact, damage);
            return;
        }

        ReportHit(this, damage);
        DamageEnergy(impact.Munition.EnergyDamage, damage);
    }

    public override void ProcessExplosionDamageHull(ExplosionDamageEvent explosion, DamageList damage)
    {
        if (IsDestructible(this))
        {
            base.ProcessExplosionDamageHull(explosion, damage);
            return;
        }
        ReportHit(this, damage);
    }

    public void GetArrivalPoint(ref Vector position, ref Matrix3 orientation)
    {
        ObjectType type = GetObjectType();
        if ((type & ObjectType.JumpGate) != 0 || (type & ObjectType.JumpHole) != 0)
        {
            ref readonly Transform transform = ref GetTransform();
            float angle = (float)(GameRandom.NextSingle() * (2.0 * MathConstants.Pi));
            Vector offset = new Vector((float)(global::System.Math.Cos(angle) * 500.0), (float)(global::System.Math.Sin(angle) * 500.0), -350.0f);
            position = transform * offset;
            orientation = transform.Orientation;
        }
        else if ((type & ObjectType.AirlockGate) != 0)
        {
            position = GetPosition();
            orientation = GetOrientation();
            orientation.YRotateLeft(MathConstants.Pi);
        }
        else
        {
            GameLog.Error("Invalid type in ServerSolar.GetArrivalPoint");
            position = new Vector(35000.0f, 0.0f, 35000.0f);
            orientation = Matrix3.Identity;
        }
    }

    internal static void ReportHit(ServerSolar? solar, DamageList damage)
    {
        DamageMessage message = new DamageMessage();
        message.System = solar.StarSystem.GetId();
        message.Inflictor = damage.GetInflictorId();
        message.Object = solar.GetId();
        message.Cause = (uint)damage.GetCause();
        message.RelativeHealth = 1.0f;
        Controllers.SendToAll((int)ControllerMessage.Damage, message);

        BehaviorManager? behavior = solar.CommonEquippedObject().GetBehaviorInterface();
        if (behavior != null)
        {
            DamageEvent notice = new DamageEvent();
            notice.Ship = message.Object;
            notice.Cause = (int)message.Cause;

            BehaviorEvent hit = new BehaviorEvent();
            hit.Type = 0;
            hit.Data = notice;
            behavior.Receive(hit);
        }
    }

    internal static bool IsDestructible(ServerSolar? solar)
    {
        return ObjectCast.To<Solar>(solar.Link.CommonObject).Destructible;
    }
}
