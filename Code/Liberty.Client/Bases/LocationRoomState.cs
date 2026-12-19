namespace Liberty.Client.Bases;

public class LocationRoomState
{
    public readonly MirrorDatabase<CharacterProperties> Characters = new();

    public readonly MirrorDatabase<ScriptBehavior> Behaviors = new();

    public readonly MirrorDatabase<AmbientScriptProperties> Ambients = new();
}
