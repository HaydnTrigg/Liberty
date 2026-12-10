
namespace Liberty.Game.Common;

public static partial class Geometry
{
    public partial class Sphere
    {
        public Sphere()
        {
        }

        public Sphere(in Vector sphere_center, float sphere_radius)
        {
            center = sphere_center;
            radius = sphere_radius;
        }

        public Vector center;
        public float radius;
    }

    public partial class Plane
    {
        public Plane()
        {
            normal = new Vector(0.0f, 0.0f, 0.0f);
            offset = 0.0f;
        }

        public Plane(in Vector point, in Vector plane_normal)
        {
            set(point, plane_normal);
        }

        public int classify(in Vector point, float sphere_radius)
        {
            float d = distance(point);
            if (d > sphere_radius)
            {
                return 1;
            }
            if (d < -sphere_radius)
            {
                return 2;
            }
            return 0;
        }

        public void set(in Vector point, in Vector n)
        {
            normal = n;
            normal.Normalize();
            offset = Vector.Dot(point, normal);
        }

        public float distance(in Vector point)
        {
            return Vector.Dot(point, normal) - offset;
        }

        public Vector normal;
        public float offset;
    }

    public partial class Frustum
    {
        public Frustum(in Transform eye, float horizontal_fov, float vertical_fov, float far_distance)
        {
            transform = eye;
            horizontalFov = horizontal_fov;
            verticalFov = vertical_fov;
            farDistance = far_distance;
        }

        public Transform transform = Transform.Identity;
        public float horizontalFov;
        public float verticalFov;
        public float farDistance;
    }
}
