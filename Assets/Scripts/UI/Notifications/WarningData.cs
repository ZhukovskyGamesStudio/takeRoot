using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Предупреждение, которое висит, пока причина на месте
public class WarningData {
    private const int MaxNames = 3;

    // Что случилось
    public Phrase Message;

    public Vector2? Position;

    // Беда у поселенцев, по именам. null — ни у кого
    public static WarningData Of(string titleKey, List<AI.Settler> settlers, Func<AI.Settler, bool> hasProblem) {
        List<AI.Settler> troubled = settlers.Where(s => !s.Data.Dead && hasProblem(s)).ToList();
        if (troubled.Count == 0) {
            return null;
        }

        // При полусотне поселенцев все имена в строку не влезут
        Phrase names = Phrase.Join(", ", troubled.Take(MaxNames).Select(s => (Phrase)s.Data.names.Name));
        Phrase message = Phrase.Of("{0}: {1}", titleKey, names);
        if (troubled.Count > MaxNames) {
            message = Phrase.Join(" ", new[] { message, Phrase.Of("и ещё {0}", troubled.Count - MaxNames) });
        }

        return new WarningData { Message = message, Position = troubled[0].transform.position };
    }
}
