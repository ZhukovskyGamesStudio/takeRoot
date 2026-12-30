using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Предупреждение, которое висит, пока причина на месте
public class WarningData {
    private const int MaxNames = 3;

    // Уже переведённый текст: что случилось
    public string Message;

    // Русский ключ: что делать
    public string Hint;
    public Vector2? Position;

    // Беда у поселенцев, по именам. null — ни у кого
    public static WarningData Of(string titleKey, List<AI.Settler> settlers, Func<AI.Settler, bool> hasProblem, string hint) {
        List<AI.Settler> troubled = settlers.Where(s => !s.Data.Dead && hasProblem(s)).ToList();
        if (troubled.Count == 0) {
            return null;
        }

        // При полусотне поселенцев все имена в строку не влезут
        string names = string.Join(", ", troubled.Take(MaxNames).Select(s => Localization.Get(s.Data.names.Name)));
        string left = troubled.Count > MaxNames ? " " + Localization.Get("и ещё {0}", troubled.Count - MaxNames) : string.Empty;
        return new WarningData { Message = $"{Localization.Get(titleKey)}: {names}{left}", Hint = hint, Position = troubled[0].transform.position };
    }
}
