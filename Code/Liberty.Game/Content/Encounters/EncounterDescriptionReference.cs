namespace Liberty.Game.Content.Encounters;

public class EncounterDescriptionReference
{
    public EncounterDescriptionReference(EncounterDescription? description)
    {
        this.Description = description;
        ((IReferenceCounted)description!).AddReference();
    }

    protected virtual void Destruct()
    {
        if (Description != null)
        {
            ((IReferenceCounted)Description).Release();
            Description = null;
        }
    }

    public void Delete() => Destruct();

    public EncounterDescription? Description;

    public BattleEncounterDescription? AsBattle()
    {
        return (BattleEncounterDescription?)Description;
    }
}
