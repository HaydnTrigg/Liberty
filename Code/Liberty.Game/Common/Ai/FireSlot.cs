namespace Liberty.Game.Common.Ai;

public struct FireSlot
{
    public FireSlot()
    {
        InUse = false;
        Target = ObjectId.None;
        Gun = SubObjectIds.None;
        CheckDue = true;
        TimeSinceCheck = 0.0f;
        RecheckTimer = 0.0f;
        Blocked = false;
    }

    public void Set(ObjectId target, ushort gun)
    {
        CheckDue = true;
        TimeSinceCheck = 0.0f;
        RecheckTimer = 0.0f;
        Blocked = false;
        InUse = true;
        Target = target;
        Gun = gun;
    }

    public bool InUse;
    public ObjectId Target;
    public ushort Gun;
    public float TimeSinceCheck;
    public float RecheckTimer;
    public bool CheckDue;
    public bool Blocked;

    public void Update(float deltaTime)
    {
        if (!InUse)
        {
            return;
        }
        TimeSinceCheck += deltaTime;
        if (!CheckDue)
        {
            RecheckTimer += deltaTime;
            if (RecheckTimer >= CheckInterval)
            {
                RecheckTimer = 0.0f;
                CheckDue = true;
            }
        }
        if (TimeSinceCheck > Lifetime)
        {
            InUse = false;
            Target = ObjectId.None;
            Gun = SubObjectIds.None;
            CheckDue = true;
            TimeSinceCheck = 0.0f;
            RecheckTimer = 0.0f;
            Blocked = false;
        }
    }

    internal const float CheckInterval = 1.0f;

    internal const float Lifetime = 10.0f;
}
