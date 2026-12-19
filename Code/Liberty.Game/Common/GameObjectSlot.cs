using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public static class GameObjectSlot
{
    private static readonly ComponentSlot<GameObject> s_slot = new();

    extension(EngineInstance instance)
    {
        public GameObject? Owner
        {
            get => instance.TryGet(s_slot, out GameObject? owner) ? owner : null;
            set
            {
                if (value != null)
                {
                    instance.Set(s_slot, value);
                }
                else
                {
                    instance.Clear(s_slot);
                }
            }
        }
    }
}
