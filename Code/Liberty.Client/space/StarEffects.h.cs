
namespace Liberty.Client;

public static partial class StarEffects
{
    public partial class Star
    {
        public static ShapeMap shapes = new();
        public IObjRW? @object;
        public float scale;
        public StarPart? centerPart;
        public StarPart? glowPart;
        public StarSpines? spines;
        public StarLensFlare? lensFlare;
        public StarSpineSet? spineSet;
        public float intensityFadeIn;
        public float intensityFadeOut;
        public float occlusionFadeIn;
        public float occlusionFadeOut;
        public float unknown30;
        public float alpha;
        public float glowHidden;
        public byte[] unknown3C = new byte[36];
        public float frameTime;
        public float visibility;
        public Vector viewPosition;
        public byte[] unknown74 = new byte[4];
        public float screenDepth;
        public Vector screenPoint;
        public float screenRadius;
    }
}
