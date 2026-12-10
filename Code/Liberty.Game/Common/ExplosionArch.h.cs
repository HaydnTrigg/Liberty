
namespace Liberty.Game.Common;

public static partial class Archetype
{
    public partial class Explosion
    {
        public partial class Effect
        {
            public ID_String effect = new();
            public float time;
        }

        public partial class Debris
        {
            public Debris()
            {
                count = 0;
            }

            public ID_String type = new();
            public float count;
        }

        public ID_String id = new();
        public float radius;
        public float impulse;
        public float hullDamage;
        public float energyDamage;
        public int process;
        public float lifetimeMin;
        public float lifetimeMax;
        public StdList<Archetype.Explosion.Effect> effects = new(() => new Archetype.Explosion.Effect());
        public int numChildPieces;
        public float debrisImpulse;
        public float innardsDebrisStartTime;
        public float innardsDebrisNum;
        public float innardsDebrisRadius;
        public StdVector<ID_String> innardsDebrisObjects = new();
        public StdVector<Archetype.Explosion.Debris> debris = new(() => new Archetype.Explosion.Debris());
    }
}
