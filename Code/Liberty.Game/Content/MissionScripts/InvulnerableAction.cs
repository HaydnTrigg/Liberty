using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class InvulnerableAction : TriggerAction
{
    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public bool Invulnerable;

    public bool AllowPlayerDamage;

    public float MaxHitPointLoss;

    public InvulnerableAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Object = ini.GetString(0);
        Invulnerable = ini.GetBool(1);
        if (!ini.IsEmpty(2))
        {
            AllowPlayerDamage = ini.GetBool(2);
        }
        if (!ini.IsEmpty(3))
        {
            MaxHitPointLoss = ini.GetFloat(3);
        }
    }

    private static readonly uint s_playerId = NicknameId.Create(PlayerShip.ScriptNickname);

    public override void Execute()
    {
        uint id = NicknameId.Create(Object);
        if (id == s_playerId)
        {
            if (ContentPlayer.Find(Mission.OwnerClient) != null)
            {
                SpaceObjects.SetInvincible(Mission.RequiredOwnerPlayer.GetShipId(), Invulnerable, AllowPlayerDamage,
                    MaxHitPointLoss);
            }
            return;
        }

        LinkedListNode<ObjectId>? node = Mission.LabelObjects.First(id);
        if (node != null)
        {
            for (; node != null; node = node.Next)
            {
                SpaceObjects.SetInvincible(node.Value, Invulnerable, AllowPlayerDamage, MaxHitPointLoss);

                string name = NameLimits.Cut(Mission.GetObjectName(node.Value), NameLimits.Nickname);
                int entry = Mission.Invulnerables.FindIndex(invulnerableObject => invulnerableObject.Name == name);

                if (Invulnerable)
                {
                    if (entry == -1)
                    {
                        Mission.Invulnerables.Add(new MissionInvulnerable(name, MaxHitPointLoss, AllowPlayerDamage));
                    }
                }
                else if (entry != -1)
                {
                    Mission.Invulnerables.RemoveAt(entry);
                }
            }
        }
        else if (ContentPlayer.Find(Mission.OwnerClient) != null)
        {
            SystemInfo? system = Mission.RequiredOwnerPlayer.GetSystem();
            if (system != null)
            {
                ObjectId objectId = system.FindObjectId(Object, Mission.Id);
                if (objectId.IsValid)
                {
                    SpaceObjects.SetInvincible(objectId, Invulnerable, AllowPlayerDamage, MaxHitPointLoss);
                }
            }
        }
    }
}
