using System.Linq;
using LevelGeneration;
using UnityEngine;

// Всё, что второму игроку нужно знать до входа в идущую партию: какой город построить и за кого он играет
public class ReturnTicket {
    private const string Mark = "return";

    public readonly int CitySeed;
    public readonly Vector2Int Cell;
    public readonly Race Race;

    public ReturnTicket(int citySeed, Vector2Int cell, Race race) {
        CitySeed = citySeed;
        Cell = cell;
        Race = race;
    }

    public bool IsPrepared => DistrictStorage.IsPrepared(CitySeed, Cell);

    public void Prepare() {
        LevelSelection.SelectCell(CitySeed, Cell);
        DistrictStorage.Prepare(CitySeed, Cell);
    }

    public bool Matches(ReturnTicket other) => other != null && other.CitySeed == CitySeed && other.Cell == Cell && other.Race == Race;

    public override string ToString() => $"{Mark} {CitySeed} {Cell.x} {Cell.y} {(int)Race}";

    // null — это не билет
    public static ReturnTicket Parse(string text) {
        string[] parts = (text ?? string.Empty).Split(' ');
        if (parts.Length != 5 || parts[0] != Mark) {
            return null;
        }

        int[] numbers = parts.Skip(1).Select(p => int.TryParse(p, out int number) ? number : -1).ToArray();
        return new ReturnTicket(numbers[0], new Vector2Int(numbers[1], numbers[2]), (Race)numbers[3]);
    }
}
