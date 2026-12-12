namespace Liberty.Rendering.Materials.Freelancer;

internal static class GroupMaterial
{
    public static bool IsBatched(IMaterial material) => material is BatchedMaterial;

    public static void Apply(MaterialContext context)
    {
        if (context.Material is BatchedMaterial batched)
        {
            batched.SuperApply(context);
        }
        else
        {
            context.Material!.Apply(context);
        }
    }

    public static bool Unapply(MaterialContext context) =>
        context.Material is BatchedMaterial batched ? batched.SuperUnapply(context) : context.Material!.Unapply(context);

    public static bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags) =>
        context.Material is BatchedMaterial batched
            ? batched.SuperRender(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags)
            : context.Material!.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
}
