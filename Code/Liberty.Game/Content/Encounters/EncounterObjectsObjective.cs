using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.Encounters;

public class EncounterObjectsObjective : EncounterObjective
{
    public override int GetKind()
    {
        return 3;
    }

    public List<uint> MarkedObjectIds = new();
    public List<ContentPlayer?>? Players;

    public EncounterObjectsObjective(EncounterText text)
    {
        Players = null;
        StringId = text.StringId;
        Parameters.Clear();
        Parameters.AddRange(text.Parameters);
    }

    protected override void Destruct()
    {
        foreach (uint id in MarkedObjectIds)
        {
            foreach (ContentPlayer? player in Players!)
            {
                Player.MarkObject(player!.GetClient(), id, 0);
            }
        }
        base.Destruct();
    }

    public override FormattedText? GetText(IEncounterTextParameters? textParameters)
    {
        return GetTextOwn(textParameters);
    }

    public virtual void SetObjects(EncounterObjectList? objects, List<ContentPlayer?>? players, EncounterObjectFlags flags, uint system, Vector position)
    {
        List<uint> alive = new();
        foreach (EncounterObject? encounterObject in objects)
        {
            if ((encounterObject!.Flags & flags) != 0 && encounterObject.State == EncounterObjectState.Alive)
            {
                alive.Add(encounterObject.GetObject());
            }
        }
        SetObjectIds(alive, players, system, position);
    }

    public virtual void SetObjectIds(List<uint> ids, List<ContentPlayer?>? players, uint system, Vector position)
    {
        Marker.System = system;
        Marker.Position = position;
        Marker.IdsName = 0;
        this.Players = players;
        Text.Clear();

        foreach (uint id in this.MarkedObjectIds)
        {
            foreach (ContentPlayer? player in players!)
            {
                Player.MarkObject(player!.GetClient(), id, 0);
            }
        }

        this.MarkedObjectIds = new List<uint>(ids);

        foreach (uint id in ids)
        {
            foreach (ContentPlayer? player in players!)
            {
                Player.MarkObject(player!.GetClient(), id, 1);
            }
        }
    }
}
