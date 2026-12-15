using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public class GcsPhantomHandler : GcsHandler
{
    public bool IsPending(ObjectId ship, Phantom.Listener? phantom)
    {
        foreach ((Phantom.Listener? pendingPhantom, ObjectId pendingShip) in Pending)
        {
            if ((pendingPhantom == phantom || pendingPhantom == null) && pendingShip == ship)
            {
                return true;
            }
        }
        return false;
    }

    public Dictionary<SystemId, Dictionary<Phantom.Listener, ObjectId>> Phantoms = new();

    public Queue<(Phantom.Listener? phantom, ObjectId ship)> Pending = new();

    public void AddPendingHail(ObjectId ship, Phantom.Listener? phantom, int seconds)
    {
        Pending.Enqueue((phantom, ship));

        GameApi.SetTimer(ContentModule.Current._spaceSupportId, new TimerExpiredMessage { Id = GcsHandlers.HailTimer }, (float)seconds);
    }

    public override void Handle(ControllerMessage message)
    {
        switch (message)
        {
            case TimerExpiredMessage expired:
                if (expired.Id == GcsHandlers.HailTimer)
                {
                    Pending.Dequeue();
                }
                break;

            case PhantomEnterMessage enter:
            {
                if (!Phantoms.TryGetValue(enter.System, out Dictionary<Phantom.Listener, ObjectId>? stations) ||
                    IsPending(enter.Object, enter.Phantom))
                {
                    break;
                }

                if (!stations.TryGetValue(enter.Phantom, out ObjectId station))
                {
                    break;
                }

                AddPendingHail(enter.Object, enter.Phantom, GcsHandlers.HailSeconds);

                GcsStationHailEvent @event = new(SystemInfo.Require(enter.System));
                NpcShip? npc = @event.RequiredSystem.FindNpcShip(enter.Object);
                if (npc != null && GcsSpeakers.IsFormationLeader(npc) && npc.IsSpacePop())
                {
                    @event.Sender = station;
                    @event.Receiver = enter.Object;
                    ContentModule.Current._gcsManager.Handle(@event);
                }
            }
            break;

            case SystemLoadedMessage loaded:
                CreatePhantoms(loaded.System);
                break;

            case SystemUnloadedMessage unloaded:
                RemovePhantoms(unloaded.System);
                break;
        }
    }

    public void CreatePhantoms(SystemId system)
    {
        ObjectTypeSet baseTypes = [ObjectType.Station, ObjectType.Capital];
        const int MaxObjects = 64;
        global::System.Span<ObjectId> objects = stackalloc ObjectId[MaxObjects];
        uint count = 0;
        StarSystems.ScanObjects(system, objects, MaxObjects, new Vector(0.0f, 0.0f, 0.0f), -1.0f, baseTypes, ref count);

        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            ObjectType type = ObjectType.None;
            SpaceObjects.GetType(objects[(int)objectIndex], ref type);
            if (!baseTypes.Contains(type))
            {
                continue;
            }

            BaseId @base = BaseId.None;
            SpaceObjects.GetDockingTarget(objects[(int)objectIndex], ref @base);
            BaseInfo? info = BaseInfo.Find(@base);
            if (info == null || !((ICommReferrable)info).HasVoiceInfo())
            {
                continue;
            }

            Vector position = default;
            Matrix3 orientation = default;
            Phantom.Listener? phantom = null;
            SpaceObjects.GetLocation(objects[(int)objectIndex], ref position, ref orientation);
            Phantom.Create(system, GcsHandlers.PhantomRadius, position, ObjectTypeSet.Ships, ref phantom);
            Phantom.SetActive(phantom, true);
            if (phantom != null)
            {
                if (!Phantoms.TryGetValue(system, out Dictionary<Phantom.Listener, ObjectId>? stations))
                {
                    stations = new Dictionary<Phantom.Listener, ObjectId>();
                    Phantoms.Add(system, stations);
                }
                stations[phantom] = objects[(int)objectIndex];
            }
        }
    }

    public void RemovePhantoms(SystemId system)
    {
        if (system != SystemId.None)
        {
            if (Phantoms.TryGetValue(system, out Dictionary<Phantom.Listener, ObjectId>? stations))
            {
                foreach (Phantom.Listener phantom in stations.Keys)
                {
                    Phantom.Destroy(phantom);
                }
                stations.Clear();
            }
            return;
        }

        foreach (Dictionary<Phantom.Listener, ObjectId> stations in Phantoms.Values)
        {
            foreach (Phantom.Listener phantom in stations.Keys)
            {
                Phantom.Destroy(phantom);
            }
        }
        Phantoms.Clear();
    }
}
