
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
        public float alpha;
        public float glowHidden;
        public float frameTime;
        public float visibility;
        public Vector viewPosition;
        public float screenDepth;
        public Vector screenPoint;
        public float screenRadius;
    }
}
