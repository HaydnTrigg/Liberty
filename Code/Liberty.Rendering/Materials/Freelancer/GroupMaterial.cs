using Liberty.Files;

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
            context.RequiredMaterial.Apply(context);
        }
    }

    public static bool Unapply(MaterialContext context) =>
        context.Material is BatchedMaterial batched ? batched.SuperUnapply(context) : context.RequiredMaterial.Unapply(context);

    public static bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options) =>
        context.Material is BatchedMaterial batched
            ? batched.SuperRender(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options)
            : context.RequiredMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
}
