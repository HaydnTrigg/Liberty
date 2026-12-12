namespace Liberty.Client.Bases;

public class LocationRoomState
{
    public MirrorDatabase<CharacterProperties> Characters = new();

    public MirrorDatabase<ScriptBehavior> Behaviors = new();

    public MirrorDatabase<AmbientScriptProperties> Ambients = new();
}
