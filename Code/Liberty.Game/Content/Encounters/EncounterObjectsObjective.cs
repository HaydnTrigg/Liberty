using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.Encounters;

public class EncounterObjectsObjective : EncounterObjective
{
    public override EncounterObjectiveClass GetKind()
    {
        return EncounterObjectiveClass.Objects;
    }

    public List<ObjectId> MarkedObjectIds = new();
    public List<ContentPlayer> Players = new();

    public EncounterObjectsObjective(EncounterText text)
    {
        StringId = text.StringId;
        Parameters.Clear();
        Parameters.AddRange(text.Parameters);
    }

    protected override void Destruct()
    {
        foreach (ObjectId id in MarkedObjectIds)
        {
            foreach (ContentPlayer? player in Players)
            {
                Player.MarkObject(player.GetClient(), id, false);
            }
        }
        base.Destruct();
    }

    public override FormattedText GetText(IEncounterTextParameters textParameters)
    {
        return GetTextOwn(textParameters);
    }

    public virtual void SetObjects(EncounterObjectList objects, List<ContentPlayer> players, SystemId system, Vector position)
    {
        List<ObjectId> alive = new();
        foreach (EncounterObject? encounterObject in objects)
        {
            if (encounterObject.IsTarget && encounterObject.State == EncounterObjectState.Alive)
            {
                alive.Add(encounterObject.GetObject());
            }
        }
        SetObjectIds(alive, players, system, position);
    }

    public virtual void SetObjectIds(List<ObjectId> ids, List<ContentPlayer> players, SystemId system, Vector position)
    {
        Marker.System = system;
        Marker.Position = position;
        Marker.IdsName = StringId.None;
        this.Players = players;
        Text.Clear();

        foreach (ObjectId id in this.MarkedObjectIds)
        {
            foreach (ContentPlayer? player in players)
            {
                Player.MarkObject(player.GetClient(), id, false);
            }
        }

        this.MarkedObjectIds = new List<ObjectId>(ids);

        foreach (ObjectId id in ids)
        {
            foreach (ContentPlayer? player in players)
            {
                Player.MarkObject(player.GetClient(), id, true);
            }
        }
    }
}
