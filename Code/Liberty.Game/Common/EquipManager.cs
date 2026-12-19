using System;
using System.Collections.Generic;
using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public class EquipManager
{
    public int Size()
    {
        return PassiveEquipment.Count + MainEquipment.Count;
    }

    public bool HasDecayingCargo()
    {
        return DecayingCargo > 0;
    }

    public EquippedObject? Owner;
    public LinkedList<Equip?> MainEquipment = [];
    public LinkedList<Equip?> PassiveEquipment = [];
    public int DecayingCargo;

    protected virtual void Destruct()
    {
        Clear();
    }

    public void Delete() => Destruct();

    public void Initialize(EquippedObject? owner)
    {
        if (Owner == null)
        {
            Owner = owner;
        }
    }

    public void AddNewEquipment(Equip equipment)
    {
        if ((equipment.GetType() & EquipType.Passive) != 0)
        {
            PassiveEquipment.AddLast(equipment);
        }
        else
        {
            MainEquipment.AddLast(equipment);
        }
        if (IsDecayingCargo(equipment))
        {
            DecayingCargo++;
        }
    }

    public void Clear()
    {
        Clear(PassiveEquipment);
        Clear(MainEquipment);
        DecayingCargo = 0;
    }

    private static void Clear(LinkedList<Equip?> list)
    {
        for (LinkedListNode<Equip?>? node = list.First; node != null; node = node.Next)
        {
            Equip? equipment = node.Value;
            node.Value = null;
            equipment?.Delete();
        }
        list.Clear();
    }

    public void CleanUp()
    {
        CleanUp(PassiveEquipment);
        CleanUp(MainEquipment);
    }

    private void CleanUp(LinkedList<Equip?> list)
    {
        LinkedListNode<Equip?>? node = list.First;
        while (node != null)
        {
            LinkedListNode<Equip?>? next = node.Next;
            Equip equipment = RequireEquip(node);
            if (equipment.CanDelete())
            {
                if (IsDecayingCargo(equipment))
                {
                    DecayingCargo--;
                }
                list.Remove(node);
                equipment.Delete();
            }
            node = next;
        }
    }

    public ushort InstanceToSubObjectId(EngineInstance? instance)
    {
        if (instance == null)
        {
            return SubObjectIds.None;
        }
        foreach (AttachedEquip equipment in Equipment(EquipType.Attached))
        {
            if (equipment.IsInstanceOnEquipment(instance))
            {
                return equipment.GetId();
            }
        }
        return SubObjectIds.None;
    }

    public Walk Equipment(EquipType types = EquipType.All, bool includeDestroyed = false) => new(this, types, includeDestroyed);

    public struct Walk
    {
        private readonly EquipManager _manager;
        private readonly EquipType _types;
        private readonly bool _includeDestroyed;
        private LinkedListNode<Equip?>? _node;
        private bool _passive;
        private bool _started;

        internal Walk(EquipManager manager, EquipType types, bool includeDestroyed)
        {
            _manager = manager;
            _types = types;
            _includeDestroyed = includeDestroyed;
            Current = null!;
        }

        public Equip Current { get; private set; }

        public readonly Walk GetEnumerator() => this;

        public bool MoveNext()
        {
            while (true)
            {
                if (!_started)
                {
                    _started = true;
                    _node = (_types & ~EquipType.Passive) != 0 ? _manager.MainEquipment.First : null;
                }
                else
                {
                    _node = _node?.Next;
                }
                if (_node == null)
                {
                    if (_passive || (_types & EquipType.Passive) == 0 || _manager.PassiveEquipment.First is not { } first)
                    {
                        return false;
                    }
                    _passive = true;
                    _node = first;
                }
                if (_node.Value is { } equipment && (_types & equipment.GetType()) != 0 && (_includeDestroyed || !equipment.IsDestroyed()))
                {
                    Current = equipment;
                    return true;
                }
            }
        }
    }

    public ExternalEquip? FindByHardpoint(in CacheString hardpoint)
    {
        foreach (ExternalEquip equipment in Equipment(EquipType.External))
        {
            if (string.Equals(equipment.GetParentHardpointName().GetString(), hardpoint.GetString(), StringComparison.OrdinalIgnoreCase))
            {
                return equipment;
            }
        }
        return null;
    }

    public Equip RequireById(ushort id)
    {
        return FindById(id) ?? throw new InvalidOperationException("There is no equipment with the sub-object id.");
    }

    public Equip? FindById(ushort id)
    {
        for (LinkedListNode<Equip?>? node = MainEquipment.First; node != null; node = node.Next)
        {
            Equip equipment = RequireEquip(node);
            if (equipment.GetId() == id)
            {
                return equipment;
            }
        }
        for (LinkedListNode<Equip?>? node = PassiveEquipment.First; node != null; node = node.Next)
        {
            Equip equipment = RequireEquip(node);
            if (equipment.GetId() == id)
            {
                return equipment;
            }
        }
        return null;
    }

    public Equip? FindFirst(EquipType types)
    {
        Walk walk = Equipment(types);
        return walk.MoveNext() ? walk.Current : null;
    }

    private static Equip RequireEquip(LinkedListNode<Equip?> node)
    {
        return node.Value ?? throw new InvalidOperationException("The list node holds no equipment.");
    }

    internal static bool IsDecayingCargo(Equip equipment)
    {
        return equipment.GetType() == EquipType.Cargo && ((CargoEquip)equipment).GetDecayDamagePerSecond() != 0.0f;
    }
}
