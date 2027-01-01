using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Как назвать переключатель другому игроку. Города у обоих одинаковые, поэтому хватает места, названия и номера квартиры
public readonly struct SwitchName {
    private readonly string _nameKey;
    private readonly int _number;

    // Какой он среди одинаковых в той же клетке
    private readonly int _index;

    public Vector2Int Place { get; }

    public SwitchName(IHouseSwitch target) {
        Place = target.Place;
        _nameKey = target.NameKey;
        _number = target.Number;
        _index = 0;
        _index = Mathf.Max(0, FindSame().IndexOf(target));
    }

    public SwitchName(SharedReader reader) {
        Place = reader.ReadCell();
        _nameKey = reader.ReadString();
        _number = reader.ReadInt16();
        _index = reader.ReadByte();
    }

    public void Write(SharedWriter writer) {
        writer.Write(Place);
        writer.Write(_nameKey);
        writer.Write((short)_number);
        writer.Write((byte)_index);
    }

    // null, если его здесь нет или ещё нет
    public IHouseSwitch Find() => FindSame().ElementAtOrDefault(_index);

    private List<IHouseSwitch> FindSame() {
        Vector2Int place = Place;
        string nameKey = _nameKey;
        int number = _number;
        return GetAll().Where(s => s.Place == place && s.Number == number && s.NameKey == nameKey).Distinct().ToList();
    }

    // Приборы и краны, щитки на стенах и приказы из окон станций и спящих
    private static IEnumerable<IHouseSwitch> GetAll() {
        return ActiveObjects<HouseTap>.All.SelectMany(t => t.Switches ?? Array.Empty<IHouseSwitch>())
            .Concat(ActiveObjects<SwitchPanel>.All.SelectMany(p => p.Switches ?? Array.Empty<IHouseSwitch>())).Concat(ActiveObjects<IHouseSwitch>.All);
    }
}
