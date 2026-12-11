using System.Collections.Generic;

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
        public List<Archetype.Explosion.Effect> effects = [];
        public int numChildPieces;
        public float debrisImpulse;
        public float innardsDebrisStartTime;
        public float innardsDebrisNum;
        public float innardsDebrisRadius;
        public List<ID_String> innardsDebrisObjects = [];
        public List<Archetype.Explosion.Debris> debris = [];
    }
}
