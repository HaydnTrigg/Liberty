namespace Liberty.Game.Content.Bases;

public class NewsItem
{
    public NewsItem()
    {
        FirstStoryState = 0;
        LastStoryState = StoryStates.End;
    }

    public VectorSet<uint> Bases = new();
    public int FirstStoryState;
    public int LastStoryState;
    public NewsBroadcastDescription Description = new();

    protected virtual void Destruct()
    {
        Description.Delete();
    }

    public void Delete() => Destruct();
}
