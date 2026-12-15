using System;

namespace Liberty.Game.Content.Encounters;

public class EncounterDescriptionReference
{
    public EncounterDescriptionReference(EncounterDescription description)
    {
        _description = description;
        ((IReferenceCounted)description).AddReference();
    }

    protected virtual void Destruct()
    {
        if (_description != null)
        {
            ((IReferenceCounted)_description).Release();
            _description = null;
        }
    }

    public void Delete() => Destruct();

    private EncounterDescription? _description;

    public EncounterDescription Description =>
        _description ?? throw new InvalidOperationException("The reference holds no encounter description.");

    public BattleEncounterDescription AsBattle()
    {
        return (BattleEncounterDescription)Description;
    }
}
