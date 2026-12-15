namespace Liberty.Game.Content.Bases;

public class NewsItem
{
    public NewsItem()
    {
        FirstStoryState = StoryState.Base0Rank;
        LastStoryState = StoryState.End;
    }

    public VectorSet<BaseId> Bases = new();
    public StoryState FirstStoryState;
    public StoryState LastStoryState;
    public NewsBroadcastDescription Description = new();

    protected virtual void Destruct()
    {
        Description.Delete();
    }

    public void Delete() => Destruct();
}
