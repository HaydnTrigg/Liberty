using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public class GcsPhantomHandler : GcsHandler
{
    public bool IsPending(uint ship, object? phantom)
    {
        foreach ((object? pendingPhantom, uint pendingShip) in Pending)
        {
            if ((pendingPhantom == phantom || pendingPhantom == null) && pendingShip == ship)
            {
                return true;
            }
        }
        return false;
    }

    public Dictionary<uint, Dictionary<object, uint>> Phantoms = new();

    public Queue<(object? phantom, uint ship)> Pending = new();

    public void AddPendingHail(uint ship, object? phantom, int seconds)
    {
        Pending.Enqueue((phantom, ship));

        Controllers.TimerExpired expired = new(GcsHandlers.HailTimer);
        expired.Data = (phantom, ship);
        GameApi.SetTimer(ContentModule.Current._spaceSupportId, expired, (float)seconds);
    }

    public override void Handle(int message, object? data)
    {
        switch (message)
        {
            case (int)ControllerMessage.TimerExpired:
                if (((Controllers.TimerExpired)data).Id == GcsHandlers.HailTimer)
                {
                    Pending.Dequeue();
                }
                break;

            case (int)ControllerMessage.PhantomEnter:
            {
                PhantomMessage enter = (PhantomMessage)data;
                if (!Phantoms.TryGetValue(enter.System, out Dictionary<object, uint>? stations) ||
                    IsPending(enter.Object, enter.Phantom))
                {
                    break;
                }

                if (!stations.TryGetValue(enter.Phantom, out uint station))
                {
                    break;
                }

                AddPendingHail(enter.Object, enter.Phantom, GcsHandlers.HailSeconds);

                GcsStationHailEvent @event = new(SystemInfo.Get(enter.System));
                NpcShip? npc = @event.System.FindNpcShip(enter.Object);
                if (npc != null && GcsSpeakers.IsFormationLeader(npc) && npc.IsSpacePop())
                {
                    @event.Sender = station;
                    @event.Receiver = enter.Object;
                    ContentModule.Current._gcsManager.Handle(@event);
                }
            }
            break;

            case (int)ControllerMessage.SystemLoaded:
                CreatePhantoms((uint)data);
                break;

            case (int)ControllerMessage.SystemUnloaded:
                RemovePhantoms((uint)data);
                break;
        }
    }

    public void CreatePhantoms(uint system)
    {
        const ObjectType Types = ObjectType.Station | ObjectType.Capital;
        global::System.Span<uint> objects = stackalloc uint[64];
        uint count = 0;
        StarSystems.ScanObjects(system, objects, 64, new Vector(0.0f, 0.0f, 0.0f), -1.0f, Types, ref count);

        for (uint objectIndex = 0; objectIndex < count; objectIndex++)
        {
            ObjectType type = ObjectType.None;
            SpaceObjects.GetType(objects[(int)objectIndex], ref type);
            if ((type & Types) == 0 || (type & ObjectType.Planet) != 0)
            {
                continue;
            }

            uint @base = 0;
            SpaceObjects.GetDockingTarget(objects[(int)objectIndex], ref @base);
            BaseInfo? info = BaseInfo.Find(@base);
            if (info == null || !((ICommReferrable)info).HasVoiceInfo())
            {
                continue;
            }

            Vector position = default;
            Matrix3 orientation = default;
            object? phantom = null;
            SpaceObjects.GetLocation(objects[(int)objectIndex], ref position, ref orientation);
            Phantom.Create(system, GcsHandlers.PhantomRadius, position, ObjectType.Ships, ref phantom);
            Phantom.SetActive(phantom, true);
            if (phantom != null)
            {
                if (!Phantoms.TryGetValue(system, out Dictionary<object, uint>? stations))
                {
                    stations = new Dictionary<object, uint>();
                    Phantoms.Add(system, stations);
                }
                stations[phantom] = objects[(int)objectIndex];
            }
        }
    }

    public void RemovePhantoms(uint system)
    {
        if (system != ObjectIds.All)
        {
            if (Phantoms.TryGetValue(system, out Dictionary<object, uint>? stations))
            {
                foreach (object phantom in stations.Keys)
                {
                    Phantom.Destroy(phantom);
                }
                stations.Clear();
            }
            return;
        }

        foreach (Dictionary<object, uint> stations in Phantoms.Values)
        {
            foreach (object phantom in stations.Keys)
            {
                Phantom.Destroy(phantom);
            }
        }
        Phantoms.Clear();
    }
}
