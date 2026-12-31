using UnityEngine;

// Провисающий кабель, по которому бежит вспышка тока
public class ChargeCable {
    private readonly LineRenderer _line;
    private readonly int _segments;
    private readonly float _sag, _speed, _pulseLength;
    private readonly Gradient _gradient = new();
    private readonly GradientColorKey[] _colors = { new(Color.black, 0f), new(Color.yellow, 0.5f), new(Color.black, 1f) };
    private readonly GradientAlphaKey[] _alphas = { new(1f, 0f) };
    private float _progress;

    public ChargeCable(LineRenderer line, int segments, float sag, float speed, float pulseLength) {
        _line = line;
        _segments = segments;
        _sag = sag;
        _speed = speed;
        _pulseLength = pulseLength;
        _progress = pulseLength * 0.5f;
    }

    public void Hide() {
        _line.positionCount = 0;
    }

    public void Draw(Vector3 start, Vector3 end) {
        _line.positionCount = _segments + 1;
        for (int i = 0; i <= _segments; i++) {
            float t = i / (float)_segments;
            _line.SetPosition(i, Vector3.Lerp(start, end, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * _sag));
        }

        _progress += Time.deltaTime * _speed;
        // Вспышка не выходит за концы кабеля, иначе он раздувается прямо у розетки
        if (_progress > 1f - _pulseLength * 0.5f) {
            _progress = _pulseLength * 0.5f;
        }

        Keyframe[] widths = _line.widthCurve.keys;
        for (int i = 0; i < _colors.Length; i++) {
            float time = _progress + (i - 1) * _pulseLength * 0.5f;
            _colors[i].time = time;
            widths[i + 1].time = time;
        }

        _gradient.SetKeys(_colors, _alphas);
        _line.widthCurve = new AnimationCurve(widths);
        _line.colorGradient = _gradient;
    }
}
