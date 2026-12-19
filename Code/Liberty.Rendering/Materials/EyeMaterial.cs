using System;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Matrix4x4 = System.Numerics.Matrix4x4;

namespace Liberty.Rendering.Materials;

public sealed class EyeMaterial() : MaterialBase(MaterialTexture.Clamped())
{
    public const string Type = "EyeMaterial";

    public override string TypeName => Type;

    public override float Opacity => Material.Diffuse.W;

    public override MaterialTexture? DiffuseTexture => Textures[0];

    protected override void Load(MaterialReader reader)
    {
        LoadLighting(reader);
        reader.Texture("Dt", Textures[0]);
    }

    public override void Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, Textures[0]);
        MaterialStates.Modulate(ref Pipeline.Stage(0));
        MaterialStates.Disable(ref Pipeline.Stage(1));
        MaterialStates.Lit(ref Pipeline.States, AlphaBlend);
        if (context?.ComponentContext is UVBoneContext boneContext && boneContext.UVBone != null && GetUVOffset(boneContext, boneContext.UVBone, out float uOffset, out float vOffset))
        {
            Pipeline.Stage(0).TextureTransformFlags = TextureTransformFlags.Count2;
            Pipeline.SetTextureTransform(0, Matrix4x4.Identity with { M31 = uOffset, M32 = vOffset });
        }
    }

    public override void Unapply(MaterialContext? context)
    {
        if (context != null)
        {
            Pipeline.Stage(0).TextureTransformFlags = TextureTransformFlags.Disable;
            SetColorVertex(context, false);
        }
    }

    private static bool GetUVOffset(UVBoneContext boneContext, UVBone bone, out float uOffset, out float vOffset)
    {
        Vector look = boneContext.BoneTransform.Orientation.GetK();
        if (boneContext.BoneInstance?.Parent is EngineInstance parent)
        {
            look = Matrix3.TransposeMultiply(parent.Transform.Orientation, look);
        }
        return bone.GetUVOffset(look, out uOffset, out vOffset);
    }
}
