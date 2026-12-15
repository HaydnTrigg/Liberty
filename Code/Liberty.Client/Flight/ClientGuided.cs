using System;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class ClientGuided : ClientMunition
{
    public ClientGuided() : base(ObjectKind.Guided)
    {
    }

    public override ObjectType GetObjectType()
    {
        return ObjectType.Guided;
    }

    public int EngineIndex()
    {
        return RequiredCommonObject.GetArchetype().EngineIndex;
    }

    public override void MakeCommonObject(Archetype.Root archetype)
    {
        CreateCommonObject(GameObject.Class.Guided, archetype);
        ((Guided)RequiredCommonObject).Open(archetype);
    }

    public override bool FindCommonObject(ObjectId id)
    {
        ((ICommonObjectLink)this).SetCommonObject(GameObject.Find(id, GameObject.Class.Guided));
        return ((ICommonObjectLink)this).GetCommonObject() != null;
    }

    public override void Update(float deltaTime)
    {
        base.Update(deltaTime);
        UpdateCommonObject(deltaTime);
    }

    public override void HitByMunition(CollisionContact collision, ushort subObject, ClientGameObject? munition)
    {
        if (munition != null && Beam.Cast(munition) != null)
        {
            base.HitByMunition(collision, subObject, munition);
        }
    }

    public override void HitObject(ClientGameObject other, ushort otherSubObject)
    {
        if (GameMode.IsSinglePlayer() || other.OwnerPlayer() == Player.ClientId)
        {
            ReportHit(((Projectile)RequiredCommonObject), other, otherSubObject);
        }
    }

    public override void Explode(Vector? position)
    {
        if (ConstantEffect.Effect != null)
        {
            ConstantEffect.Effect.Attach(null, -1, GetTransform());
        }
        base.Explode(position);
    }

    public override void UpdateZone(float deltaTime)
    {
        FindZoneOnce();
    }

    public override Transform GetConstantEffectTransform()
    {
        Transform transform = Transform.Identity;
        bool found = false;
        if (RequiredClientArchetype.HardpointTrailParent.Value.Length != 0)
        {
            int index = -1;
            global::Liberty.Engine.Scene.HardpointInfo placement = default;
            if (Hierarchy.FindHardpointInParentSpace(GetIndex(), RequiredClientArchetype.HardpointTrailParent, ref index, ref placement))
            {
                transform.Translation = placement.Point;
                transform.Orientation = placement.Orientation;
                found = true;
            }
            else
            {
                GameLog.Error($"{RequiredCommonObject.GetArchetype().Nickname.GetString()}: Missing HP_trail_parent({(string)RequiredClientArchetype.HardpointTrailParent}).");
            }
        }
        if (!found)
        {
            global::System.Span<float> box = stackalloc float[6];
            if (RenderHost.Renderer.GetBoundingBox(EngineIndex(), 1.0f, box))
            {
                Vector center;
                if (RenderHost.Renderer.GetCentroid(EngineIndex(), 1.0f, out center))
                {
                    transform.Translation = new Vector(center.X, center.Y, box[global::Liberty.Rendering.Meshes.RenderManager.BoxMaxZ]);
                }
            }
        }
        return transform;
    }

    public override void SetTarget(SpaceObject? target, ushort subObject, ClientId client)
    {
        Guided guided = (Guided)RequiredCommonObject;
        if (!guided.MunitionArchetype().IsGuided())
        {
            return;
        }

        if (guided.GetTarget() != target || guided.GetSubTarget() != subObject)
        {
            bool isOwnRequest = client == ClientId.Local || client == Space.GetClientId();
            if (!GameMode.IsSinglePlayer() || isOwnRequest)
            {
                guided.SetTarget(target);
                guided.SetSubTarget(subObject);
            }
            if (isOwnRequest)
            {
                SetTargetRequest packet = new SetTargetRequest();
                packet.Ship = GetId();
                packet.Slot = SubObjectIds.None;
                packet.Target = target != null ? target.GetId() : ObjectId.None;
                packet.SubObjectId = subObject;
                ClientMain.Server.SetTarget(Player.ClientId, packet);
            }
        }
    }

    public new ArchetypeClient.Munition RequiredClientArchetype => RequiredCommonObject.GetArchetype().RequireClientObject<ArchetypeClient.Munition>();
}
