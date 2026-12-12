namespace Liberty.Game.Content;

public class MissionInvulnerable
{
    public MissionInvulnerable(string name, float value, bool allowPlayerDamage)
    {
        this.Name = name;
        MaxHitPointLoss = value;
        this.AllowPlayerDamage = allowPlayerDamage;
    }

    public string Name { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public float MaxHitPointLoss;

    public bool AllowPlayerDamage;
}
