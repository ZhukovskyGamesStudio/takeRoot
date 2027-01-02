using System.Linq;
using LevelGeneration;

// Всё, что второму игроку нужно знать до входа в идущую партию: какой город построить и за кого он играет
public class ReturnTicket {
    private const string Mark = "return";

    public readonly int CitySeed;
    public readonly int[] Blocks;
    public readonly Race Race;

    public ReturnTicket(int citySeed, int[] blocks, Race race) {
        CitySeed = citySeed;
        Blocks = blocks;
        Race = race;
    }

    public bool IsPrepared => DistrictStorage.IsPrepared(CitySeed, Blocks);

    public void Prepare() {
        LevelSelection.SelectBlocks(CitySeed, Blocks);
        DistrictStorage.Prepare(CitySeed, Blocks);
    }

    public bool Matches(ReturnTicket other) => other != null && other.CitySeed == CitySeed && other.Blocks.SequenceEqual(Blocks) && other.Race == Race;

    public override string ToString() => $"{Mark} {CitySeed} {(int)Race} {string.Join(" ", Blocks)}";

    // null — это не билет
    public static ReturnTicket Parse(string text) {
        string[] parts = (text ?? string.Empty).Split(' ');
        if (parts.Length < 4 || parts[0] != Mark) {
            return null;
        }

        int[] numbers = parts.Skip(1).Select(p => int.TryParse(p, out int number) ? number : -1).ToArray();
        return new ReturnTicket(numbers[0], numbers.Skip(2).ToArray(), (Race)numbers[1]);
    }
}
