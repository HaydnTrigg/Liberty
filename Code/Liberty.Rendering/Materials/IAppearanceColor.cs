using Liberty.Engine.Scene;

namespace Liberty.Rendering.Materials;

public interface IAppearanceColor
{
    AppearanceColor AppearanceColor { get; }
}

public static class AppearanceColorSlot
{
    private static readonly ComponentSlot<IAppearanceColor> s_slot = new();

    extension(EngineInstance instance)
    {
        public IAppearanceColor? ColorSource
        {
            get => instance.TryGet(s_slot, out IAppearanceColor? source) ? source : null;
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
