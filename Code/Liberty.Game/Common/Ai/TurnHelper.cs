namespace Liberty.Game.Common.Ai;

public static class TurnHelper
{
    public static float ClampedDot(in Vector first, in Vector second)
    {
        return global::System.Math.Clamp(Vector.Dot(first, second), -1.0f, 1.0f);
    }

    public static Vector Project(in Vector vector, in Vector onto)
    {
        Vector unitVector = Normalized(vector);
        Vector unitOnto = Normalized(onto);
        return unitOnto * (vector.Magnitude() * ClampedDot(unitVector, unitOnto));
    }

    public static bool GetCollisionTime(float firstRadius, in Vector firstStart, in Vector firstEnd, float secondRadius, in Vector secondStart, in Vector secondEnd, ref float fraction)
    {
        Vector firstMove = firstEnd - firstStart;
        Vector secondMove = secondEnd - secondStart;
        Vector startOffset = secondStart - firstStart;
        Vector relativeMove = secondMove - firstMove;
        float touchDistance = firstRadius + secondRadius;
        float quadraticA = Vector.Dot(relativeMove, relativeMove);
        float quadraticB = 2.0f * Vector.Dot(relativeMove, startOffset);
        float quadraticC = Vector.Dot(startOffset, startOffset);
        if (quadraticC <= touchDistance * touchDistance)
        {
            fraction = 0.0f;
            return true;
        }
        float discriminant = quadraticB * quadraticB - 4.0f * quadraticA * (quadraticC - touchDistance * touchDistance);
        if (discriminant >= 0.0f && quadraticA * quadraticA >= 0.01f)
        {
            float root = global::System.MathF.Sqrt(discriminant);
            float inverseDenominator = 1.0f / (2.0f * quadraticA);
            float plusRoot = (root - quadraticB) * inverseDenominator;
            float minusRoot = (-quadraticB - root) * inverseDenominator;
            fraction = plusRoot > minusRoot ? minusRoot : plusRoot;
            return fraction >= 0.0f;
        }
        fraction = -1.0f;
        return false;
    }

    public static float GetAngle(SpaceObject? from, SpaceObject? target)
    {
        if (from == null || target == null)
        {
            return 0.0f;
        }
        Vector toCenter = GetCenter(target);
        Vector fromCenter = GetCenter(from);
        return GetAngle(from.GetOrientation(), fromCenter, toCenter);
    }

    public static float GetAngle(SpaceObject? gameObject, in Vector position)
    {
        if (gameObject == null)
        {
            return 0.0f;
        }
        return GetAngle(gameObject.GetOrientation(), GetCenter(gameObject), position);
    }

    public static float GetAngle(in Matrix3 orientation, in Vector target, in Vector from)
    {
        Vector direction = Normalized(target - from);
        return global::System.MathF.Abs(global::System.MathF.Acos(ClampedDot(direction, orientation.GetK())));
    }

    public static Matrix3 GetOrientation(in Matrix3 orientation, in Vector direction, Vector? upDirection)
    {
        Vector axisK = -direction;
        Matrix3 result = default;
        if (axisK.MagnitudeSquared() < 0.0001f)
        {
            return result;
        }
        Vector axisI, axisJ;
        axisK = Normalized(axisK);
        if (upDirection is Vector upVector)
        {
            if (global::System.MathF.Abs(ClampedDot(upVector, axisK)) < 0.999f)
            {
                axisI = Normalized(Vector.Cross(upVector, axisK));
                axisJ = Vector.Cross(axisK, axisI);
                return new Matrix3(axisI.X, axisJ.X, axisK.X, axisI.Y, axisJ.Y, axisK.Y, axisI.Z, axisJ.Z, axisK.Z);
            }
        }
        axisI = orientation.GetI();
        axisJ = orientation.GetJ();
        float cosineI = ClampedDot(axisI, axisK);
        float cosineJ = ClampedDot(axisJ, axisK);
        if (global::System.MathF.Abs(cosineJ) < 0.9999f)
        {
            axisJ -= axisK * cosineJ;
            axisJ = Normalized(axisJ);
            axisI = Normalized(Vector.Cross(axisJ, axisK));
            if (Vector.Dot(axisI, orientation.GetI()) < 0.0f)
            {
                axisI *= -1.0f;
                axisJ = Normalized(Vector.Cross(axisK, axisI));
            }
        }
        else
        {
            axisI -= axisK * cosineI;
            axisI = Normalized(axisI);
            axisJ = Normalized(Vector.Cross(axisK, axisI));
            if (Vector.Dot(axisJ, orientation.GetJ()) < 0.0f)
            {
                axisI *= -1.0f;
                axisJ *= -1.0f;
            }
        }
        return new Matrix3(axisI.X, axisJ.X, axisK.X, axisI.Y, axisJ.Y, axisK.Y, axisI.Z, axisJ.Z, axisK.Z);
    }

    public static Matrix3 GetRandomOrientation(in Matrix3 orientation, float coneAngle, float rollAngle)
    {
        Quaternion startRotation = new Quaternion(orientation);
        Quaternion coneRotation = new Quaternion(RandomPoints.VectorOfLength(1.0f), coneAngle);
        Matrix3 result = new Matrix3(startRotation * coneRotation);
        if (rollAngle > 0.0f)
        {
            Vector upDirection = orientation.GetJ();
            result = GetOrientation(result, -result.GetK(), upDirection);

            float angle = GameRandom.NextSingle() < 0.5f ? -rollAngle : rollAngle;
            RollOrientation(ref result, angle);
        }
        else
        {
            Vector upDirection = new Vector(0.0f, 1.0f, 0.0f);
            result = GetOrientation(result, -result.GetK(), upDirection);
        }
        return result;
    }

    public static Vector GetAngularThrottle(in Matrix3 orientation, in Matrix3 target, out float angleOut)
    {
        Matrix3 delta = target * orientation.Transpose();
        Quaternion rotation = new Quaternion(delta);

        float angle = 2.0f * global::System.MathF.Acos(global::System.Math.Clamp(rotation.W, -1.0f, 1.0f));

        Vector axis = new Vector(global::System.MathF.Asin(rotation.X), global::System.MathF.Asin(rotation.Y), global::System.MathF.Asin(rotation.Z));
        float lengthSquared = axis.MagnitudeSquared();
        if (lengthSquared > 1e-5f)
        {
            axis /= global::System.MathF.Sqrt(lengthSquared);
        }

        Vector throttle = Matrix3.TransposeMultiply(orientation, axis);
        float throttleX = global::System.MathF.Abs(throttle.X);
        float throttleY = global::System.MathF.Abs(throttle.Y);
        double biggest = throttleX < throttleY ? throttleY : throttleX;
        if (biggest > 0.001)
        {
            float scale = (float)(1.0 / biggest);
            throttle.X *= scale;
            throttle.Y *= scale;
        }
        if (global::System.MathF.Abs(throttle.Z) > 0.1f)
        {
            throttle.Z = throttle.Z > 0.0f ? 1.0f : -1.0f;
        }

        Vector result = orientation * throttle;
        if (angle > MathConstants.Pi)
        {
            result = -result;
            angle = 2.0f * MathConstants.Pi - angle;
        }
        else if (angle < -MathConstants.Pi)
        {
            result = -result;
            angle += 2.0f * MathConstants.Pi;
        }

        angleOut = angle;
        return result;
    }

    public static Vector Rotate(in Matrix3 orientation, float x, float y, float z)
    {
        return orientation * new Vector(x, y, z);
    }

    public static Vector GetTurnThrottle(SpaceObject? ship, Vector throttle, in Matrix3 target, float targetAngularSpeed, float easeAngle, bool withRoll)
    {
        if (ship == null)
        {
            return throttle;
        }

        Matrix3 orientation = ship.GetOrientation();
        Vector pitchAxis = Project(throttle, orientation.GetI());
        Vector yawAxis = Project(throttle, orientation.GetJ());
        Vector rollAxis = Project(throttle, orientation.GetK());
        float angleK = global::System.MathF.Acos(ClampedDot(target.GetK(), orientation.GetK()));
        float angleJ = global::System.MathF.Acos(ClampedDot(target.GetJ(), orientation.GetJ()));

        float maxThrottle = 1.0f;
        Vector spin = Matrix3.TransposeMultiply(orientation, ship.GetAngularVelocity());
        spin.Z = 0.0f;
        float speed = spin.Magnitude();
        if (speed < 0.01f)
        {
            speed = 0.0f;
        }
        float stopTime = GetTimeToAccelerateAngularly(ship, 0.0f, 0.0f, speed, targetAngularSpeed);
        float stopAngle = GetAngularDistanceTraveled(ship, 0.0f, 0.0f, speed, stopTime) * 0.98f;
        if (stopAngle < 0.001f)
        {
            stopAngle = 0.001f;
        }
        if (angleK < stopAngle)
        {
            maxThrottle = targetAngularSpeed == 0.0f ? 0.0f : ship.GetProjectedAxisThrottleXY(targetAngularSpeed);
        }

        float scale = angleK < easeAngle ? angleK / easeAngle : 1.0f;

        Vector current = new Vector(0.0f, 0.0f, 0.0f);
        ship.GetAxisThrottle(ref current);
        float requestedTurn = (pitchAxis + yawAxis).Magnitude();
        Vector currentJ = Project(current, orientation.GetJ());
        Vector currentI = Project(current, orientation.GetI());
        float currentTurn = (currentI + currentJ).Magnitude();
        if (requestedTurn + 0.4f > currentTurn && scale > currentTurn + 0.4f)
        {
            scale = currentTurn + 0.4f;
        }
        if (scale > maxThrottle)
        {
            scale = maxThrottle;
        }

        float rollScale = 1.0f;
        if (withRoll)
        {
            if (rollAxis.MagnitudeSquared() > 0.01f)
            {
                rollAxis = Normalized(rollAxis);
            }
            if (angleJ < MathConstants.Pi / 8)
            {
                float fraction = angleJ * (8.0f / MathConstants.Pi);
                rollScale = fraction * fraction * 0.5f;
            }
            else
            {
                rollScale = angleJ < MathConstants.Pi * 0.5f ? 0.5f : 1.0f;
            }
        }
        return (pitchAxis + yawAxis) * scale + rollAxis * rollScale;
    }

    public static bool TryBuildLevelOrientation(in Vector direction, ref Matrix3 orientation, float cosine, Vector? upDirection)
    {
        if (direction.MagnitudeSquared() < 0.00001f)
        {
            return false;
        }
        Vector axisK = Normalized(-direction);
        Vector upVector = upDirection ?? new Vector(0.0f, 1.0f, 0.0f);
        if (global::System.MathF.Abs(ClampedDot(axisK, upVector)) < cosine)
        {
            Vector axisI = Normalized(Vector.Cross(upVector, axisK));
            orientation.SetI(axisI);
            orientation.SetJ(Vector.Cross(axisK, axisI));
            orientation.SetK(axisK);
            return true;
        }
        return false;
    }

    public static Matrix3 GetLevelOrientation(in Matrix3 orientation, in Vector direction, in Vector upDirection)
    {
        Matrix3 level = default;
        if (TryBuildLevelOrientation(direction, ref level, 0.999f, upDirection))
        {
            Vector levelUp = level.GetJ();
            return GetOrientation(orientation, direction, levelUp);
        }
        return GetOrientation(orientation, direction, null);
    }

    public static void AddRoll(ShipInfo? ship, in Vector upDirection, ref Matrix3 target, ref Vector throttle, bool check)
    {
        if ((ship.GetObjectType() & (ObjectType.Fighter | ObjectType.Freighter)) == 0)
        {
            return;
        }

        Vector turn;
        if (check)
        {
            if (Vector.Dot(ship.GetOrientation().GetK(), target.GetK()) >= 0.98f)
            {
                return;
            }
            turn = Matrix3.TransposeMultiply(ship.GetOrientation(), throttle);
        }
        else
        {
            turn = throttle;
        }

        Matrix3 rollTarget = target;
        ref readonly Matrix3 shipOrientation = ref ship.GetOrientation();
        float noseUpCosine = global::System.MathF.Abs(Vector.Dot(shipOrientation.GetK(), upDirection));
        float upright = Vector.Dot(shipOrientation.GetJ(), upDirection);
        if (!(noseUpCosine > 0.999f || (upright < 0.0f && !ship.IsPlayer())))
        {
            float side = turn.Y;
            float roll = 0.0f;
            Matrix3 level = default;
            if (TryBuildLevelOrientation(-shipOrientation.GetK(), ref level, LevelCosine, upDirection))
            {
                Vector levelSide = Matrix3.TransposeMultiply(shipOrientation, level.GetI());
                float along = -ClampedDot(levelSide, Normalized(new Vector(-turn.Y, turn.X, 0.0f)));
                roll = global::System.Math.Clamp(along * turn.Magnitude(), -1.0f, 1.0f);
            }

            float bank = 0.0f;
            float amount = global::System.MathF.Abs(roll);
            if (amount > 0.01f)
            {
                float engineThrottle = 0.0f;
                ship.Ship.GetThrottle(ref engineThrottle);
                float absoluteThrottle = global::System.MathF.Abs(engineThrottle);
                engineThrottle = absoluteThrottle < 0.4f ? 0.4f : absoluteThrottle;
                bank = ship.Ship.GetMaxBankAngle() * engineThrottle * amount;
                if (roll < 0.0f)
                {
                    bank = -bank;
                }
            }
            float cosine = global::System.MathF.Cos(global::System.MathF.Abs(bank));

            if (global::System.MathF.Abs(Vector.Dot(shipOrientation.GetK(), upDirection)) < 0.9999f && amount > 0.01f)
            {
                Vector sideI = Normalized(Vector.Cross(upDirection, shipOrientation.GetK()));
                float sideCosine = ClampedDot(Normalized(sideI), shipOrientation.GetI());
                rollTarget.SetI(sideI);
                rollTarget.SetJ(Normalized(Vector.Cross(shipOrientation.GetK(), sideI)));
                rollTarget.SetK(shipOrientation.GetK());
                RollOrientation(ref rollTarget, bank);
                float error = global::System.MathF.Acos(ClampedDot(rollTarget.GetI(), shipOrientation.GetI()));

                float upSide = 0.0f;
                if (global::System.MathF.Abs(Vector.Dot(shipOrientation.GetJ(), upDirection)) < 0.9999f)
                {
                    upSide = Vector.Dot(Vector.Cross(shipOrientation.GetJ(), upDirection), shipOrientation.GetK());
                }

                bool flip = false;
                if (upSide > 0.0f && roll > 0.0f)
                {
                    flip = true;
                    side = 1.0f;
                }
                else if (upSide < 0.0f && roll < 0.0f)
                {
                    flip = true;
                    side = -1.0f;
                }
                else if (sideCosine > cosine)
                {
                    flip = true;
                }
                else
                {
                    side = upSide > 0.0f ? -1.0f : 1.0f;
                }

                float speed = ship.Ship.GetAngularSpeedZ(1.0f);
                float range = ship.Ship.GetAngularDistanceTraveled(0.0f, speed, CoastTime);
                float rollRate = GetRollRatio(error, range) * side;
                turn.Z = flip ? rollRate : -rollRate;
            }
            else
            {
                turn.Z = -Vector.Dot(shipOrientation.GetI(), upDirection);
                TryBuildLevelOrientation(-shipOrientation.GetK(), ref rollTarget, LevelCosine, upDirection);
            }
        }

        Vector rollTargetUp = rollTarget.GetJ();
        target = GetOrientation(ship.GetOrientation(), -target.GetK(), rollTargetUp);
        throttle = Rotate(ship.GetOrientation(), turn.X, turn.Y, turn.Z);
    }

    public static bool IsWithin(ShipInfo? ship, ShipInfo? other, float distance)
    {
        float separation;
        if ((ship.GetObjectType() & (ObjectType.Fighter | ObjectType.Freighter)) != 0 && (other.GetObjectType() & (ObjectType.Fighter | ObjectType.Freighter)) != 0)
        {
            float otherRadius = other.GetRadius();
            ref readonly Vector otherCenter = ref other.GetCenter();
            separation = GetSurfaceDistance(ship, otherCenter, otherRadius);
        }
        else
        {
            separation = GetBoxDistance(ship, other.GetShip());
        }
        return separation <= distance;
    }

    public static bool IsReachable(ShipInfo? ship, SpaceObject? target, float range)
    {
        return GetDistance(ship, target) <= range;
    }

    public static float GetBoxDistance(ShipInfo? ship, SpaceObject? target)
    {
        ship.UpdateBox();
        ref readonly Transform transform = ref ship.GetTransform();
        Vector direction = target.GetPosition() - transform.Translation;
        direction.Normalize();
        Vector surfacePoint = transform.Translation + direction * ship.GetRadius();
        Vector lowCorner = default, highCorner = default;
        target.GetArchetypeExtents(ref lowCorner, ref highCorner);
        BoxExtents extents = default;
        extents.LowX = lowCorner.X;
        extents.LowY = lowCorner.Y;
        extents.LowZ = lowCorner.Z;
        extents.HighX = highCorner.X;
        extents.HighY = highCorner.Y;
        extents.HighZ = highCorner.Z;
        Vector hit = default;
        if (!IntersectionTests.IntersectBox(surfacePoint, direction, target.GetTransform(), extents, ref hit, out bool inside))
        {
            float radius = 0.0f;
            Vector center = default;
            target.GetPhysicalRadius(ref radius, ref center);
            return FastMath.Length(center - transform.Translation);
        }
        if (inside)
        {
            return 0.0f;
        }
        return FastMath.Length(hit - surfacePoint);
    }

    public static void GetBoxCorners(in Transform transform, in Vector lowCorner, in Vector highCorner, global::System.Span<Vector> corners)
    {
        corners[0] = transform.RotateTranslate(new Vector(lowCorner.X, lowCorner.Y, lowCorner.Z));
        corners[1] = transform.RotateTranslate(new Vector(lowCorner.X, lowCorner.Y, highCorner.Z));
        corners[2] = transform.RotateTranslate(new Vector(lowCorner.X, highCorner.Y, lowCorner.Z));
        corners[3] = transform.RotateTranslate(new Vector(lowCorner.X, highCorner.Y, highCorner.Z));
        corners[4] = transform.RotateTranslate(new Vector(highCorner.X, lowCorner.Y, lowCorner.Z));
        corners[5] = transform.RotateTranslate(new Vector(highCorner.X, lowCorner.Y, highCorner.Z));
        corners[6] = transform.RotateTranslate(new Vector(highCorner.X, highCorner.Y, lowCorner.Z));
        corners[7] = transform.RotateTranslate(new Vector(highCorner.X, highCorner.Y, highCorner.Z));
    }

    public static float GetDistance(ShipInfo? ship, SpaceObject? target)
    {
        ObjectType type = ObjectType.None;
        target.QueryObjectType(ref type);
        if (((ship.GetObjectType() & (ObjectType.Fighter | ObjectType.Freighter)) != 0 && (type & (ObjectType.Fighter | ObjectType.Freighter)) != 0) || (type & (ObjectType.Moon | ObjectType.Planet | ObjectType.Sun | ObjectType.Waypoint)) != 0)
        {
            float radius = 0.0f;
            Vector center = default;
            target.GetPhysicalRadius(ref radius, ref center);
            return GetSurfaceDistance(ship, center, radius);
        }
        return GetBoxDistance(ship, target);
    }

    public static float GetDistance(ShipInfo? ship, ShipInfo? other)
    {
        if ((ship.GetObjectType() & (ObjectType.Fighter | ObjectType.Freighter)) != 0 && (other.GetObjectType() & (ObjectType.Fighter | ObjectType.Freighter)) != 0)
        {
            float otherRadius = other.GetRadius();
            ref readonly Vector otherCenter = ref other.GetCenter();
            return GetSurfaceDistance(ship, otherCenter, otherRadius);
        }
        return GetBoxDistance(ship, other.GetShip());
    }

    public static float GetClearance(ShipInfo? ship, in Vector position)
    {
        return (ship.GetCenter() - position).Magnitude() - ship.GetRadius();
    }

    public static float GetDistance(in Vector first, in Vector second)
    {
        return (first - second).Magnitude();
    }

    public static bool IsClosing(ShipInfo? ship, ShipInfo? other, float cosine)
    {
        Vector otherHeading = other.GetHeading();
        Vector shipHeading = ship.GetHeading();
        float headingCosine = Vector.Dot(shipHeading, otherHeading);
        Vector otherCenter = other.GetCenter();
        Vector shipCenter = ship.GetCenter();
        Vector toShip = Normalized(shipCenter - otherCenter);
        return headingCosine > 0.0f && ClampedDot(toShip, other.GetHeading()) < cosine;
    }

    public static bool IsFacing(ShipInfo? ship, SpaceObject? other, float cosine)
    {
        Vector otherHeading = GetHeading(other);
        Vector shipHeading = ship.GetHeading();
        float headingCosine = Vector.Dot(shipHeading, otherHeading);
        Vector otherCenter = GetCenter(other);
        Vector shipCenter = ship.GetCenter();
        Vector toShip = Normalized(shipCenter - otherCenter);
        return headingCosine > 0.0f && ClampedDot(toShip, GetHeading(other)) < cosine;
    }

    public static bool IsClear(in Vector position, SpaceObject? gameObject, float cosine)
    {
        Vector toPosition = Normalized(position - GetCenter(gameObject));
        return ClampedDot(toPosition, GetHeading(gameObject)) < cosine;
    }

    public static Vector GetAwayDirection(ShipInfo? ship, SpaceObject? obstacle)
    {
        Vector result = new Vector(0.0f, 0.0f, 0.0f);
        if (obstacle == null)
        {
            return result;
        }
        float radius = 0.0f;
        Vector center = default;
        obstacle.GetPhysicalRadius(ref radius, ref center);
        Vector localCenter = ship.Ship.GetTransform().InverseRotateTranslate(center);
        float distanceSquared = localCenter.MagnitudeSquared();
        if (FastMath.InverseSquareRoot(distanceSquared) * distanceSquared < 0.00001f)
        {
            return new Vector(1.0f, 0.0f, 0.0f);
        }
        Vector lowCorner = default, highCorner = default;
        obstacle.GetArchetypeExtents(ref lowCorner, ref highCorner);
        float width = ((highCorner.X - lowCorner.X) + (highCorner.Z - lowCorner.Z)) * 0.5f;
        float height = highCorner.Y - lowCorner.Y;
        if (width / height > 2.0f)
        {
            localCenter.X *= 0.3f;
            localCenter.Normalize();
        }
        if (height / width > 2.0f)
        {
            localCenter.Y *= 0.3f;
            localCenter.Normalize();
        }
        result = new Vector(-localCenter.X, -localCenter.Y, 0.0f);
        result.Normalize();
        return ship.Ship.GetTransform().Rotate(result);
    }

    public static float GetTimeToAccelerate(SpaceObject? ship, float throttle, float startSpeed, float endSpeed, int thrustType)
    {
        if (ship == null)
        {
            return 0.0f;
        }
        if (startSpeed < 0.0f)
        {
            startSpeed = 0.0f;
        }
        if (endSpeed < 0.0f)
        {
            endSpeed = 0.0f;
        }
        if (startSpeed == 0.0f && throttle == 0.0f)
        {
            return 0.0f;
        }
        if (startSpeed < 0.001f)
        {
            startSpeed = 0.0f;
        }
        return ship.GetTimeToAccelerate(throttle, startSpeed, endSpeed, (MotionEstimate.ThrustEquipType)thrustType);
    }

    public static float GetDistanceTraveled(SpaceObject? ship, float throttle, float speed, float time, int thrustType)
    {
        if (ship == null || time < 0.0f)
        {
            return 0.0f;
        }
        if (speed < 0.001f)
        {
            speed = 0.0f;
        }
        return ship.GetDistanceTraveled(throttle, speed, time, (MotionEstimate.ThrustEquipType)thrustType);
    }

    public static float GetAngularDistanceTraveled(SpaceObject? ship, float throttleX, float throttleY, float speed, float time)
    {
        if (ship == null || time <= 0.0f)
        {
            return 0.0f;
        }
        if (speed < 0.001f)
        {
            speed = 0.0f;
        }
        return ship.GetAngularDistanceTraveled(throttleX, throttleY, speed, time);
    }

    public static float GetAccelerationDistance(SpaceObject? ship, float speed, int thrustType)
    {
        if (ship == null)
        {
            return 0.0f;
        }
        MotionEstimate.ThrustEquipType thrust = (MotionEstimate.ThrustEquipType)thrustType;
        float topSpeed = ship.GetSpeed(1.0f, thrust) - 1.0f;
        float maxSpeed = topSpeed < 0.0f ? 0.0f : topSpeed;
        if (maxSpeed < speed)
        {
            return 0.0f;
        }
        if (speed < 0.001f)
        {
            speed = 0.0f;
        }
        float time = GetTimeToAccelerate(ship, 1.0f, speed, maxSpeed, thrustType);
        return ship.GetDistanceTraveled(1.0f, speed, time, thrust);
    }

    public static float GetStopDistance(SpaceObject? ship, float speed)
    {
        if (ship == null || speed < 0.001f)
        {
            return 0.0f;
        }
        return ship.GetDistanceTraveled(0.0f, speed, CoastTime, MotionEstimate.ThrustEquipType.Normal);
    }

    public static float GetSpeed(SpaceObject? ship, float throttle, int thrustType)
    {
        if (ship == null)
        {
            return 0.0f;
        }
        return ship.GetSpeed(throttle, (MotionEstimate.ThrustEquipType)thrustType);
    }

    public static float GetTurnSpeed(SpaceObject? ship, float throttleX, float throttleY)
    {
        if (ship == null)
        {
            return 0.0f;
        }
        return ship.GetAngularSpeedXY(throttleX, throttleY);
    }

    public static float GetProjectedThrottle(SpaceObject? ship, float speed, int thrustType)
    {
        if (ship == null)
        {
            return 0.0f;
        }
        return ship.GetProjectedThrottle(speed, (MotionEstimate.ThrustEquipType)thrustType);
    }

    public static float GetProjectedTurnThrottle(SpaceObject? ship, float speed)
    {
        if (ship == null)
        {
            return 0.0f;
        }
        return ship.GetProjectedAxisThrottleXY(speed);
    }

    public static float GetCoastSpeed(SpaceObject? ship, float distance)
    {
        if (ship == null || distance == 0.0f)
        {
            return 0.0f;
        }
        return ship.GetInitialSpeedToCoastDistance(distance, true);
    }

    public static float GetApproachThrottle(SpaceObject? ship, in Vector position, float turnSpeed, float speed)
    {
        float result = 1.0f;
        float radius = 0.0f;
        Vector center = default;
        ship.GetPhysicalRadius(ref radius, ref center);
        Transform transform = ship.GetTransform();
        transform.Translation = center;
        Vector toPosition = position - transform.Translation;
        float distance = FastMath.Length(toPosition);
        float radiusRange = radius * 5.0f;
        float range = radiusRange < 100.0f ? 100.0f : radiusRange;
        if (distance > 0.01f && distance < range)
        {
            toPosition.Normalize();
            if (turnSpeed == 0.0f)
            {
                turnSpeed = ship.GetAngularSpeedXY(0.0f, 1.0f);
            }
            if (speed == 0.0f)
            {
                speed = ship.GetSpeed(1.0f, MotionEstimate.ThrustEquipType.Normal);
            }
            float circle = speed / turnSpeed;
            if (circle > 0.01f)
            {
                Vector right = transform.RotateTranslate(new Vector(circle, 0.0f, 0.0f));
                Vector left = transform.RotateTranslate(new Vector(-circle, 0.0f, 0.0f));
                float toLeft = FastMath.Length(position - left);
                float toRight = FastMath.Length(position - right);
                float inner = toLeft < toRight ? toLeft : toRight;
                if (inner < circle)
                {
                    float limit = inner * turnSpeed;
                    float along = Vector.Dot(-transform.Orientation.GetK(), toPosition);
                    float forwardAlong = along < 0.0f ? 0.0f : along;
                    result = forwardAlong * forwardAlong * limit / speed;
                }
            }
        }
        return result;
    }

    public static float GetRadius(SpaceObject? gameObject)
    {
        float radius = 1.0f;
        Vector center = default;
        gameObject.GetPhysicalRadius(ref radius, ref center);
        float range = 0.0f;
        gameObject.GetAtmosphereRange(ref range);
        return range < radius ? radius : range;
    }

    public static float GetRadius(ShipInfo? ship)
    {
        float radius = ship.GetRadius();
        float range = 0.0f;
        ship.Ship.GetAtmosphereRange(ref range);
        return range < radius ? radius : range;
    }

    public static Vector GetCenter(SpaceObject? gameObject)
    {
        if (gameObject != null)
        {
            float radius = 0.0f;
            Vector center = default;
            if (gameObject.GetPhysicalRadius(ref radius, ref center) == 0)
            {
                return center;
            }
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public static Vector GetHeading(SpaceObject? gameObject)
    {
        if (gameObject != null)
        {
            return -gameObject.GetOrientation().GetK();
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public static float GetCurrentSpeed(SpaceObject? gameObject)
    {
        if (gameObject != null)
        {
            return gameObject.GetVelocity().Magnitude();
        }
        return 0.0f;
    }

    public static ref readonly Matrix3 GetOrientation(SpaceObject? gameObject)
    {
        return ref gameObject.GetOrientation();
    }

    public static ObjectType GetObjectType(SpaceObject? gameObject)
    {
        ObjectType type = ObjectType.None;
        if (gameObject != null && gameObject.QueryObjectType(ref type) == 0)
        {
            return type;
        }
        return 0;
    }

    public static void Clamp(ref float value, float minimum, float maximum)
    {
        float atLeast = value < minimum ? minimum : value;
        value = maximum < atLeast ? maximum : atLeast;
    }

    public static void GetInputTurnThrottle(BehaviorManager? manager, in Vector direction, ref Vector turn)
    {
        turn.X = -direction.Y;
        turn.Y = -direction.X;
        turn.Z = 0.0f;
        float sensitivity = manager.GetTurnSensitivity();
        if (sensitivity > 0.0)
        {
            float scale = 1.0f / sensitivity;
            turn.X *= scale;
            turn.Y *= scale;
        }
        TurnHelper.Clamp(ref turn.X, -1.0f, 1.0f);
        TurnHelper.Clamp(ref turn.Y, -1.0f, 1.0f);
    }

    internal const float CoastTime = 1000.0f;

    internal const float LevelCosine = 0.707f;

    internal static float GetTimeToAccelerateAngularly(SpaceObject? ship, float throttleX, float throttleY, float startSpeed, float endSpeed)
    {
        if (ship == null)
        {
            return 0.0f;
        }
        if (endSpeed < 0.0f)
        {
            endSpeed = 0.0f;
        }
        if (startSpeed < 0.001f)
        {
            startSpeed = 0.0f;
        }
        return ship.GetTimeToAccelerateAngularly(throttleX, throttleY, startSpeed, endSpeed);
    }

    internal static void RollOrientation(ref Matrix3 orientation, float angle)
    {
        float cosine = global::System.MathF.Cos(angle);
        float sine = global::System.MathF.Sin(angle);
        for (int row = 0; row < 3; row++)
        {
            float columnI = orientation[row, 0];
            orientation[row, 0] = columnI * cosine + orientation[row, 1] * sine;
            orientation[row, 1] = orientation[row, 1] * cosine - columnI * sine;
        }
    }

    internal static float GetRollRatio(float error, float range)
    {
        range += MathConstants.Pi * 0.1f;
        float ratio = 1.0f;
        if (error < range)
        {
            ratio = error / range;
            ratio = ratio * ratio;
        }
        if (ratio < 0.005f)
        {
            ratio = 0.0f;
        }
        return ratio;
    }

    internal static float GetSurfaceDistance(ShipInfo? ship, in Vector center, float radius)
    {
        float distanceSquared = (ship.GetCenter() - center).MagnitudeSquared();
        float gap = FastMath.InverseSquareRoot(distanceSquared) * distanceSquared - (ship.GetRadius() + radius);
        return gap < 0.0f ? 0.0f : gap;
    }

    public static Vector Normalized(in Vector vector)
    {
        Vector result = vector;
        float length = result.Magnitude();
        if (length > 0.01f)
        {
            result /= length;
        }
        else
        {
            result = new Vector(0.0f, 0.0f, 0.0f);
        }
        return result;
    }
}
