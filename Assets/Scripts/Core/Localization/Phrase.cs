using System;
using System.Collections.Generic;
using System.Linq;

// Текст, который ещё не переведён: ключ и то, что в него подставить. Уходит второму игроку и переводится там на его язык.
// Обычная строка — тоже такой текст: ключ без подстановок
public class Phrase {
    private enum ArgumentKind : byte {
        Text,
        Whole,
        Number,
        Phrase
    }

    private const string SubjectStart = "{0}: ";

    private readonly string _key;
    private readonly object[] _args;

    // Части, сложенные через _key
    private readonly Phrase[] _parts;

    private Phrase(string key, object[] args, Phrase[] parts) {
        _key = key;
        _args = args;
        _parts = parts;
    }

    public static implicit operator Phrase(string key) => key == null ? null : new Phrase(key, Array.Empty<object>(), null);
    public static Phrase Of(string key, params object[] args) => new(key, args, null);
    public static bool IsSame(Phrase one, Phrase other) => one?.ToString() == other?.ToString();

    // О ком строка вида «Аня: вдохновение». null — начинается не с имени
    public string Subject => _args is { Length: > 0 } && _key.StartsWith(SubjectStart) ? _args[0] as string : null;

    // Та же строка о других
    public Phrase WithSubject(Phrase subject) => new(_key, _args.Skip(1).Prepend(subject).ToArray(), null);

    public static Phrase Join(string separator, IEnumerable<Phrase> parts) => new(separator, null, parts.ToArray());

    public override string ToString() => _parts == null ? Localization.Get(_key, _args) : string.Join(_key, _parts.Select(p => p.ToString()));

    public static void Write(SharedWriter writer, Phrase phrase) {
        writer.Write(phrase != null);
        if (phrase == null) {
            return;
        }

        writer.Write(phrase._key);
        writer.Write(phrase._parts != null);
        if (phrase._parts != null) {
            writer.Write((byte)phrase._parts.Length);
            foreach (Phrase part in phrase._parts) {
                Write(writer, part);
            }

            return;
        }

        writer.Write((byte)phrase._args.Length);
        foreach (object argument in phrase._args) {
            WriteArgument(writer, argument);
        }
    }

    public static Phrase Read(SharedReader reader) {
        if (!reader.ReadBoolean()) {
            return null;
        }

        string key = reader.ReadString();
        bool hasParts = reader.ReadBoolean();
        int count = reader.ReadByte();
        if (hasParts) {
            Phrase[] parts = new Phrase[count];
            for (int i = 0; i < count; i++) {
                parts[i] = Read(reader);
            }

            return Join(key, parts);
        }

        object[] args = new object[count];
        for (int i = 0; i < count; i++) {
            args[i] = ReadArgument(reader);
        }

        return Of(key, args);
    }

    private static void WriteArgument(SharedWriter writer, object argument) {
        switch (argument) {
            case Phrase phrase:
                writer.Write((byte)ArgumentKind.Phrase);
                Write(writer, phrase);
                break;
            case int whole:
                writer.Write((byte)ArgumentKind.Whole);
                writer.Write(whole);
                break;
            case float number:
                writer.Write((byte)ArgumentKind.Number);
                writer.Write(number);
                break;
            default:
                writer.Write((byte)ArgumentKind.Text);
                writer.Write(argument?.ToString() ?? string.Empty);
                break;
        }
    }

    private static object ReadArgument(SharedReader reader) => (ArgumentKind)reader.ReadByte() switch {
        ArgumentKind.Phrase => Read(reader),
        ArgumentKind.Whole => reader.ReadInt32(),
        ArgumentKind.Number => reader.ReadSingle(),
        _ => reader.ReadString()
    };
}
