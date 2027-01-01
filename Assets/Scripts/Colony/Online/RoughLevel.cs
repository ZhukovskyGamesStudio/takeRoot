using UnityEngine;

// Вода и заряд меняются каждый кадр. Второму игроку они уходят, только когда изменились на заметную долю или дошли до края
public struct RoughLevel {
    private const float Step = 0.01f;

    private float? _sent;

    public bool TrySend(float level, float max) {
        bool isAtEdge = level <= 0f || level >= max;
        if (_sent.HasValue && (isAtEdge ? _sent.Value == level : Mathf.Abs(_sent.Value - level) < max * Step)) {
            return false;
        }

        _sent = level;
        return true;
    }
}
