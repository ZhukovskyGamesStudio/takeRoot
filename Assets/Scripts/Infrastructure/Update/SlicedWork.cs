using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;

// Долгая работа по кускам: за кадр делается столько шагов, сколько влезает в отведённое время.
// Шагом может быть и другой IEnumerator
public class SlicedWork {
    private readonly Stack<IEnumerator> _steps = new();
    private readonly Stopwatch _watch = new();

    public bool IsBusy => _steps.Count > 0;

    // Незаконченная прошлая работа бросается
    public void Start(IEnumerator work) {
        _steps.Clear();
        _steps.Push(work);
    }

    public void Run(float milliseconds) {
        _watch.Restart();
        while (IsBusy && _watch.Elapsed.TotalMilliseconds < milliseconds) {
            Step();
        }
    }

    public void Finish() {
        while (IsBusy) {
            Step();
        }
    }

    private void Step() {
        IEnumerator current = _steps.Peek();
        if (!current.MoveNext()) {
            _steps.Pop();
        } else if (current.Current is IEnumerator inner) {
            _steps.Push(inner);
        }
    }
}
