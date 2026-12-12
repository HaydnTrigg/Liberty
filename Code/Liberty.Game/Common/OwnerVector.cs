using System.Collections.Generic;

namespace Liberty.Game.Common;

public class OwnerVector<T> where T : class, new()
{
    public OwnerVector()
    {
        Items.Clear();
    }

    public void Clear()
    {
        Items.Clear();
    }

    public int Count()
    {
        return Items.Count;
    }

    public T? this[int index] { get => Items[index]; }

    public List<T?> Items = [];

    public void Destroy()
    {
        for (uint itemIndex = 0; itemIndex < (uint)Items.Count; itemIndex++)
        {
            switch (Items[(int)itemIndex])
            {
                case RoomLightInfo item:
                    item.Delete();
                    break;
                case RoomPropInfo item:
                    item.Delete();
                    break;
                case SetpointInfo item:
                    item.Delete();
                    break;
                case CharacterPlacementInfo item:
                    item.Delete();
                    break;
                case ShipPlacementInfo item:
                    item.Delete();
                    break;
                case RoomButtonInfo item:
                    item.Delete();
                    break;
                case FlashLightSetInfo item:
                    item.Delete();
                    break;
                case AmbientScriptInfo item:
                    item.Delete();
                    break;
            }
            Items[(int)itemIndex] = null;
        }
        Items.Clear();
    }

    public T? Add()
    {
        T item = new T();
        Items.Add(item);
        return item;
    }
}
