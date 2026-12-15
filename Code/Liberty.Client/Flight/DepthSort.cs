using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public static class DepthSort
{
    public abstract class Item
    {
        public abstract void Render(global::Liberty.Engine.Cameras.IRenderCamera camera);

        public float DistanceSquared;
    }

    public class ObjectItem : DepthSort.Item
    {
        public ObjectItem(float distanceSquared, ClientGameObject @object, ObjectLod lod)
        {
            this.Object = @object;
            this.Lod = lod;
            this.DistanceSquared = distanceSquared;
        }

        public override void Render(global::Liberty.Engine.Cameras.IRenderCamera camera)
        {
            Object.Draw(camera, Lod.Clone(), null);
        }

        public ClientGameObject Object;
        public ObjectLod Lod = new();
    }

    public class ItemLists
    {
        public float FarDistance;

        public void Clear()
        {
            foreach (List<DepthSort.Item> list in s_lists)
            {
                list.Clear();
            }
        }

        public void Sort()
        {
            foreach (List<DepthSort.Item> list in s_lists)
            {
                list.SortAsVisualCpp((first, second) => first.DistanceSquared > second.DistanceSquared);
            }
        }

        public void AddNear(DepthSort.Item item)
        {
            Add(ListIndex.Near, item);
        }

        public void AddFar(DepthSort.Item item)
        {
            Add(ListIndex.Far, item);
        }

        public void AddObject(ClientGameObject @object, EngineCamera camera)
        {
            Vector offset = @object.GetPosition() - camera.Position;
            float distanceSquared = offset.X * offset.X + offset.Y * offset.Y + offset.Z * offset.Z;

            if (distanceSquared >= CameraDistances.FadeDistance * CameraDistances.FadeDistance)
            {
                if (@object.Kind == ObjectKind.Solar && CameraNebula.State != NebulaView.Inside)
                {
                    camera.SetClip(camera.ZNear, CameraDistances.MaxZFar);
                    ObjectLod farLod = @object.GetLod(camera, null);
                    camera.SetClip(camera.ZNear, FarDistance);
                    if (farLod.Visibility >= global::Liberty.Engine.Cameras.Visibility.PartiallyVisible && farLod.Level < LodLevel.BeyondLodRange)
                    {
                        float immersion = 0.0f;
                        if (@object.GetZone(ref immersion) == null)
                        {
                            Add(ListIndex.Far, new ObjectItem(distanceSquared, @object, farLod.Clone()));
                        }
                    }
                }
                return;
            }

            if (@object.Kind == ObjectKind.Solar && ((Solar)@object.RequiredCommonObject).Type.IsPlanetary &&
                ((ClientSolar)@object).Star == null)
            {
                Vector center = default;
                float radius = @object.GetRadius(ref center);
                distanceSquared -= radius * radius;
            }

            ListIndex list = ListIndex.Near;
            if (CameraNebula.Current != null)
            {
                float immersion = 0.0f;
                if (@object.GetZone(ref immersion) != CameraNebula.Current)
                {
                    if (immersion > HiddenImmersion)
                    {
                        return;
                    }
                    immersion = 0.0f;
                }
                else if (immersion > 0.0f)
                {
                    list = ListIndex.Nebula;
                }

                if (CameraNebula.State == NebulaView.Inside)
                {
                    if (immersion <= 0.0f)
                    {
                        return;
                    }
                }
                else if (CameraNebula.State == NebulaView.None)
                {
                    if (immersion >= 1.0f)
                    {
                        return;
                    }
                }
                else if (immersion >= 1.0f && distanceSquared > CameraNebula.FadeDistanceSquared)
                {
                    return;
                }
            }

            ObjectLod lod = @object.GetLod(camera, null);
            if (lod.Visibility < global::Liberty.Engine.Cameras.Visibility.PartiallyVisible || lod.Level >= LodLevel.BeyondLodRange)
            {
                return;
            }

            if (distanceSquared < NearDistanceSquared)
            {
                list = CameraNebula.State != NebulaView.None ? ListIndex.Nebula : ListIndex.Near;
            }

            EquippedObject? equipped = EquippedObject.Cast(@object);
            if (equipped != null && equipped.archetype != null && equipped.EquippedArchetype().Nomad)
            {
                list += (int)ListIndex.Nomad;
            }

            Add(list, new ObjectItem(distanceSquared, @object, lod.Clone()));
        }

        public void AddObjects(ObjectKind kind, EngineCamera camera)
        {
            for (ClientGameObject? @object = ObjectDatabase.First(kind); @object != null; @object = @object.Next)
            {
                AddObject(@object, camera);
            }
        }

        public void DrawList(EngineCamera camera, ListIndex list, bool noDepth)
        {
            OpenGl.PerspectiveCamera(camera);
            foreach (DepthSort.Item? item in s_lists[(int)list])
            {
                if (noDepth)
                {
                    SetDepth(false);
                }
                item.Render(camera);
                RenderHost.Batcher.Flush(true);
            }
            if (noDepth)
            {
                SetDepth(true);
            }
        }

        public void DrawFar(EngineCamera camera)
        {
            if (s_lists[(int)ListIndex.Far].Count != 0)
            {
                SetDepth(false);
                camera.SetClip(camera.ZNear, CameraDistances.MaxZFar);
                DrawList(camera, ListIndex.Far, true);
            }
        }

        public void Draw(EngineCamera camera)
        {
            camera.SetClip(camera.ZNear, FarDistance);
            SetDepth(true);
            RenderHost.Pipeline.SetZFunction(global::Liberty.Graphics.CompareFunction.LessEqual);

            if (CameraNebula.State == NebulaView.None)
            {
                if (CameraNebula.Current != null)
                {
                    camera.SetClip(camera.ZNear, CameraDistances.MaxZFar);
                    CameraNebula.RequiredCurrent.DrawExterior(camera);
                    camera.SetClip(camera.ZNear, FarDistance);
                    DrawList(camera, ListIndex.Nebula, false);
                    camera.SetClip(camera.ZNear, CameraDistances.MaxZFar);
                    CameraNebula.RequiredCurrent.DrawInterior(camera);
                    camera.SetClip(camera.ZNear, FarDistance);
                }
                DrawList(camera, ListIndex.Near, false);
                PlanetaryRings.DrawClouds(camera);
                AsteroidFields.Draw(camera);
                DrawList(camera, ListIndex.Nomad, false);
                return;
            }

            DrawList(camera, ListIndex.Near, false);
            DrawList(camera, ListIndex.Nomad, false);
            if (CameraNebula.State == NebulaView.Near)
            {
                camera.SetClip(camera.ZNear, CameraDistances.MaxZFar);
                CameraNebula.RequiredCurrent.DrawExterior(camera);
                camera.SetClip(camera.ZNear, FarDistance);
            }
            CameraNebula.RequiredCurrent.DrawFog(camera);

            foreach (StarEffects.Star star in StarEffects.GetStars())
            {
                float size = CameraNebula.RequiredCurrent.GetSunBurnthroughScaler();
                float alpha = CameraNebula.RequiredCurrent.GetSunBurnthroughIntensity() * CameraNebula.RequiredCurrent.GetFogAmount();
                star.DrawParts(camera, alpha, size);
            }

            if (CameraNebula.State == NebulaView.Near)
            {
                camera.SetClip(camera.ZNear, CameraDistances.MaxZFar);
                CameraNebula.RequiredCurrent.DrawInterior(camera);
                camera.SetClip(camera.ZNear, FarDistance);
            }
            DrawList(camera, ListIndex.Nebula, false);
            CameraNebula.RequiredCurrent.DrawZoneShell(camera);
            AsteroidFields.Draw(camera);
            DrawList(camera, ListIndex.NomadNebula, false);
            CameraNebula.RequiredCurrent.DrawClouds(camera);
        }

        internal const float HiddenImmersion = 0.25f;
        internal const float NearDistanceSquared = (float)(200.0f * 200.0f);

        internal static void Add(ListIndex list, DepthSort.Item item)
        {
            s_lists[(int)list].Add(item);
        }

        internal static void SetDepth(bool enabled)
        {
            RenderHost.Pipeline.SetZEnable(enabled);
            RenderHost.Pipeline.SetZWriteEnable(enabled);
        }
    }
    public static DepthSort.ItemLists Lists = new();

    public enum ListIndex
    {
        Near,
        Nebula,
        Far,
        Nomad,
        NomadNebula,
        Count,
    }

    internal static List<DepthSort.Item>[] s_lists = Arrays.New((int)ListIndex.Count, () => new List<DepthSort.Item>());

    public static void Shutdown()
    {
        Lists.Clear();
        foreach (List<DepthSort.Item> list in s_lists)
        {
            list.Clear();
        }
    }
}
