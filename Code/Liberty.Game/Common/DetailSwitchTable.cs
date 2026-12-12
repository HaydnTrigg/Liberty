using System.Collections.Generic;

namespace Liberty.Game.Common;

public class DetailSwitchTable
{
    public List<(float distance, float value)> Table = [];
    public float Fov;

    public DetailSwitchTable()
    {
        Fov = 20.0f;
        Table.EnsureCapacity(16);
    }

    public float GetSwitchDistance(float distance)
    {
        int count = Table.Count;
        if (count == 0)
        {
            return 1.0f;
        }
        if (distance >= Table[0].distance)
        {
            return Table[0].value;
        }
        if (distance <= Table[count - 1].distance)
        {
            return Table[count - 1].value;
        }
        for (int entryIndex = 0; entryIndex < count - 1; entryIndex++)
        {
            if (Table[entryIndex].distance >= distance && Table[entryIndex + 1].distance <= distance)
            {
                float farDistance = Table[entryIndex].distance;
                float farValue = Table[entryIndex].value;
                return farValue + (Table[entryIndex + 1].value - farValue) * (distance - farDistance) / (Table[entryIndex + 1].distance - farDistance);
            }
        }
        return 1.0f;
    }

    public float AdjustDistance(float distance, float newFov)
    {
        const float DegreesToRadians = (float)(3.14159 / 180.0);
        float newTangent = (float)global::System.Math.Tan(newFov * DegreesToRadians);
        float tangent = (float)global::System.Math.Tan(Fov * DegreesToRadians);
        return distance * (newTangent / tangent);
    }

    private void AddTableEntry(float distance, float value)
    {
        Table.Add((distance, value));
    }

    public void ReadFromIni(IniFileReader? ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("switch"))
            {
                float distance = (float)ini.GetValueNumber(0);
                float value = (float)ini.GetValueNumber(1);
                AddTableEntry(distance, value);
            }
            else if (ini.IsValue("fovx"))
            {
                Fov = (float)(ini.GetValueNumber(0) * 0.5);
            }
        }
    }
}
