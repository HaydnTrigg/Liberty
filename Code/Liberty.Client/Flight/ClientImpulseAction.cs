using Liberty.Engine.Scene;

namespace Liberty.Client.Flight;

public class ClientImpulseAction : ClientFuseAction
{
    public ClientImpulseAction()
    {
        Force = 0.0f;
        Radius = 0.0f;
        PositionOffset = new Vector(0.0f, 0.0f, 0.0f);
    }

    public override FuseAction Clone()
    {
        ClientImpulseAction action = new ClientImpulseAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    protected CacheString Hardpoint = new();
    protected float Force;
    protected float Radius;
    protected Vector PositionOffset;

    public override bool Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }
            if (ini.IsValue("hardpoint"))
            {
                Hardpoint = new CacheString(ini.GetValueString());
            }
            else if (ini.IsValue("force"))
            {
                Force = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("radius"))
            {
                Radius = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("pos_offset"))
            {
                PositionOffset = ReadVector(ini);
            }
        }
        return true;
    }

    protected virtual void CopyArchetypeProperties(ClientImpulseAction source)
    {
        base.CopyArchetypeProperties(source);
        Hardpoint = source.Hardpoint;
        Force = source.Force;
        Radius = source.Radius;
        PositionOffset = source.PositionOffset;
    }

    public override void Trigger(ObjectId id, ushort subObject)
    {
        if (!IsTriggered())
        {
            EngineInstance? parent = null;
            HardpointInfo placement = default;
            if (Hierarchy.FindHardpointInParentSpace(Owner.GetInstance(), Hardpoint, ref parent, ref placement))
            {
                Hierarchy.HardpointToWorld(Owner.GetInstance(), ref placement);
                Vector point = Matrix3.TransposeMultiply(placement.Orientation, PositionOffset) + placement.Point;

                if (Radius > 0.0001 && Force > 0.0001)
                {
                    for (ClientGameObject? gameObject = ObjectDatabase.First(ObjectKind.Object); gameObject != null; gameObject = gameObject.Next)
                    {
                        GameObject commonObject = gameObject.RequiredCommonObject;
                        Vector impulse = commonObject.GetPosition() - point;
                        float distance = impulse.Magnitude();
                        if (Force > 0.0f && distance < Radius)
                        {
                            if (distance < 0.0001)
                            {
                                impulse = new Vector(0.0f, Force, 0.0f);
                            }
                            else
                            {
                                impulse *= (float)((1.0 - distance / Radius) * Force / distance);
                            }
                            commonObject.AddImpulse(impulse);
                        }
                    }
                }
            }
        }
        base.Trigger(id, subObject);
    }
}
