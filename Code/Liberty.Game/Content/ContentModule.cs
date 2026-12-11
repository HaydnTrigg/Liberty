namespace Liberty.Game.Content;

public sealed partial class ContentModule
{
    public static ContentModule Current { get; private set; } = null!;

    private ContentModule()
    {
        Current = this;
        gcs_manager = new();
        _ = new VignetteDecisionTree();
    }

    private int loads;

    public static ContentModule Load()
    {
        if (Current == null)
        {
            _ = new ContentModule();
        }
        Current.loads++;
        return Current;
    }

    public void Free()
    {
        if (--loads == 0)
        {
            Current = null!;
        }
    }
}
