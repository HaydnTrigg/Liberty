using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Flight;

namespace Liberty.Client.Test;

internal sealed class CollisionLog : ICollisionObserver
{
    internal readonly record struct Contact(GameObject First, GameObject Second, GameObject? FirstRoot, GameObject? SecondRoot, Vector Normal, string? Other);

    internal static readonly List<Contact> Contacts = [];

    internal static void Install() => CollisionPass.Observer = new CollisionLog();

    public void Begin() => Contacts.Clear();

    public void Observe(PhysicsSystem.CollisionEvent collision)
    {
        GameObject first = collision.ObjectA ?? throw new InvalidOperationException("The collision has no object.");
        GameObject second = collision.ObjectB ?? throw new InvalidOperationException("The collision has no object.");
        GameObject? firstRoot = Hierarchy.GetRoot(first);
        GameObject? secondRoot = Hierarchy.GetRoot(second);
        string? other = null;
        ClientGameObject? player = Space.GetPlayer();
        Ship? ship = player != null ? Ship.Cast(player.Link.CommonObject) : null;
        if (player != null && ship != null && (firstRoot == ship || secondRoot == ship))
        {
            GameObject partner = firstRoot == ship ? second : first;
            other = Surroundings.Describe(Hierarchy.GetRoot(partner) ?? partner, player.GetPosition());
        }
        Contacts.Add(new Contact(first, second, firstRoot, secondRoot, collision.Normal, other));
    }
}
