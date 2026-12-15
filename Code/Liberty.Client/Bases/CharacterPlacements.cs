using System.Collections.Generic;
using Liberty.Client.Screens;

namespace Liberty.Client.Bases;

public class CharacterPlacements
{
    public int Count()
    {
        return Placements.Count;
    }

    public List<CharacterPlacement> Placements = [];

    public void Init(OwnerVector<CharacterPlacementInfo> places)
    {
        for (int placeIndex = 0; placeIndex < places.Count(); placeIndex++)
        {
            CharacterPlacementInfo place = places[placeIndex];
            if (place.Posture != Posture.Special)
            {
                Placements.Add(new CharacterPlacement { Place = place, Character = null });
            }
        }
    }

    public CharacterObject? Create(CharacterProperties properties, RoomObject? room)
    {
        Occupancy occupancy = properties.Occupancy;
        if (properties.Client != ClientId.None && properties.Client != Player.ClientId)
        {
            occupancy = Occupancy.OtherPlayer;
        }

        int index = -1;
        bool origin = false;
        if (properties.Placement.Length != 0)
        {
            for (int placementIndex = 0; placementIndex < Count(); placementIndex++)
            {
                if (Placements[placementIndex].Character == null && Placements[placementIndex].Place.IsNamed(properties.Placement))
                {
                    index = placementIndex;
                    break;
                }
            }
        }
        else if (occupancy is Occupancy.Player or Occupancy.OtherPlayer)
        {
            for (int placementIndex = 0; placementIndex < Count(); placementIndex++)
            {
                CharacterPlacementInfo place = Placements[placementIndex].Place;
                if (Placements[placementIndex].Character == null && occupancy == place.Occupancy && properties.Posture == place.Posture)
                {
                    index = placementIndex;
                    break;
                }
            }
        }
        else
        {
            origin = true;
        }

        if (index != -1)
        {
            CharacterObject? character = CharacterObject.Create(properties, Placements[index].Place, index, room, false, Placements[index].Place.Csys);
            Placements[index].Character = character;
            return character;
        }
        if (origin)
        {
            Csys csys = new();
            csys.SetIdentity();
            return CharacterObject.Create(properties, null, -1, room, true, csys);
        }
        return null;
    }

    public void Release(int index)
    {
        Placements[index].Character = null;
    }
}
