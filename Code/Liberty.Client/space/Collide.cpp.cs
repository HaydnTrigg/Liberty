
namespace Liberty.Client;
using static Liberty.Client.Collide_cpp;

public static partial class Globals
{
    public static void Collide_Update()
    {
        for (GameObject? @object = ObjDB_First((int)OBJDB_BEAM); @object != null; @object = @object.next)
        {
            if (CBeam.cast(@object).is_alive() && !@object.is_vanished())
            {
                PhySys.GenerateCollisions(CBeam.cast(@object));
            }
        }

        global::System.ReadOnlySpan<PhySys.CollisionEvent> events;
        PhySys.GetCollisions(StarSys_GetSystem(), out events);

        for (int e = 0; e != events.Length; ++e)
        {
            PhySys.CollisionEvent @event = events[e];
            GameObject? a = null;
            ushort subA = 0;
            FindObject(@event.objA, @event.partA, ref a, ref subA);
            if (a == null)
            {
                continue;
            }

            GameObject? b = null;
            ushort subB = 0;
            FindObject(@event.objB, @event.partB, ref b, ref subB);
            if (b == null)
            {
                continue;
            }

            CollisionInfo info = new();
            info.position = @event.position;
            info.normal = -@event.normal;
            info.impulse = -@event.impulse;
            a.collide(info, subA, b, subB);
            info.normal = @event.normal;
            info.impulse = @event.impulse;
            b.collide(info, subB, a, subA);
        }
    }
}

internal static partial class Collide_cpp
{
    internal static void FindObject(CObject? cobject, uint part, ref GameObject? @object, ref ushort subObj)
    {
        subObj = SUBOBJ_ID_NONE;
        @object = ObjDB_Find(GetRoot(cobject));
        if (@object == null)
        {
            return;
        }

        CEqObj? eqobj = CEqObj.cast(@object);
        if (eqobj == null)
        {
            subObj = SUBOBJ_ID_ROOT;
            return;
        }

        int instance = cobject.part_to_inst(part);
        if (instance == -1)
        {
            instance = cobject.get_index();
        }
        subObj = eqobj.inst_to_subobj_id(instance);
        if (!SubObjectID.IsShieldEquipID(subObj))
        {
            CEShield? shield = CEShield.cast(eqobj.equipManager.FindFirst(CEquip.SHIELD_TYPE));
            if (shield != null && shield.IsFunctioning())
            {
                subObj = shield.GetID();
            }
        }
    }
}
