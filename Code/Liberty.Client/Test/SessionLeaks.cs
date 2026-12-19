using System;
using System.Collections.Generic;
using System.Reflection;
using static Liberty.Client.Test.Autopilot;

namespace Liberty.Client.Test;

internal static class SessionLeaks
{
    internal static readonly string[] s_sessionNamespaces =
    [
        "Liberty.Game.Server", "Liberty.Game.Content", "Liberty.Game.Network", "Liberty.Client.RpcLocal",
        "Liberty.Client.RemoteServer",
    ];

    internal const int MaxDepth = 12;
    internal const int MaxObjects = 1_000_000;

    private static readonly List<(string Name, WeakReference Target)> s_held = [];
    private static readonly HashSet<object> s_seen = new(ReferenceEqualityComparer.Instance);

    internal static void Hold(string name, object? module)
    {
        if (module == null)
        {
            return;
        }
        s_seen.Clear();
        s_seen.Add(module);
        s_held.Add((name, new WeakReference(module)));
        foreach ((string child, object? value) in Children(name, module))
        {
            if (value is not null and not string and not Delegate and not MemberInfo)
            {
                Walk(child, value, 1);
            }
        }
        s_seen.Clear();
    }

    internal static List<string> Check(out int count)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        List<string> alive = [];
        foreach ((string name, WeakReference target) in s_held)
        {
            if (target.IsAlive)
            {
                alive.Add(name);
            }
        }
        count = s_held.Count;
        s_held.Clear();
        return alive;
    }

    private static void Walk(string name, object value, int depth)
    {
        Type type = value.GetType();
        if (type.IsValueType)
        {
            if (depth <= MaxDepth && Owned(type, depth))
            {
                foreach ((string child, object? field) in Children(name, value))
                {
                    if (field is not null and not string && (field.GetType().IsValueType || Owned(field.GetType(), depth + 1)))
                    {
                        Walk(child, field, depth);
                    }
                }
            }
            return;
        }
        if (Shared(value) || !s_seen.Add(value) || s_held.Count >= MaxObjects)
        {
            return;
        }
        s_held.Add((name, new WeakReference(value)));
        if (depth >= MaxDepth || !Owned(type, depth + 1))
        {
            return;
        }
        foreach ((string child, object? field) in Children(name, value))
        {
            if (field is not null and not string && (field.GetType().IsValueType || Owned(field.GetType(), depth + 1)))
            {
                Walk(child, field, depth + 1);
            }
        }
    }

    private static bool Shared(object value)
    {
        if (value is Array { Length: 0 })
        {
            return true;
        }
        Type type = value.GetType();
        return type.Namespace != null && type.Namespace.StartsWith("System", StringComparison.Ordinal) &&
            (value is System.Collections.IComparer || value is System.Collections.IEqualityComparer ||
             Array.Exists(type.GetInterfaces(), face => face.IsGenericType &&
                 (face.GetGenericTypeDefinition() == typeof(IComparer<>) || face.GetGenericTypeDefinition() == typeof(IEqualityComparer<>))));
    }

    private static bool Owned(Type type, int depth)
    {
        if (depth <= 1)
        {
            return !typeof(Delegate).IsAssignableFrom(type) && !typeof(MemberInfo).IsAssignableFrom(type);
        }
        if (type.IsArray)
        {
            return true;
        }
        if (type.Namespace is not { } space)
        {
            return false;
        }
        if (space.StartsWith("System.Collections", StringComparison.Ordinal))
        {
            return true;
        }
        foreach (string session in s_sessionNamespaces)
        {
            if (space == session || space.StartsWith(session + ".", StringComparison.Ordinal))
            {
                return true;
            }
        }
        return type.IsValueType && type.IsGenericType;
    }

    private static IEnumerable<(string Name, object? Value)> Children(string name, object value)
    {
        if (value is Array arrayValue)
        {
            Type element = Require(arrayValue.GetType().GetElementType());
            if (arrayValue.Rank != 1 || element.IsPointer)
            {
                yield break;
            }
            if (element.IsPrimitive || element.IsEnum)
            {
                yield break;
            }
            for (int elementIndex = 0; elementIndex < arrayValue.Length; elementIndex++)
            {
                yield return ($"{name}[{elementIndex}]", arrayValue.GetValue(elementIndex));
            }
            yield break;
        }
        for (Type? type = value.GetType(); type != null && type != typeof(object) && type != typeof(ValueType); type = type.BaseType)
        {
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                Type fieldType = field.FieldType;
                if (fieldType.IsPointer || fieldType.IsByRefLike || fieldType.IsPrimitive || fieldType.IsEnum)
                {
                    continue;
                }
                yield return ($"{name}.{field.Name}", field.GetValue(value));
            }
        }
    }
}
