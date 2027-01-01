using System.Collections.Generic;
using UnityEngine;

public class Bed : MonoBehaviour, IWorkplace {
    private AI.Settler _settler;

    [field: SerializeField]
    public Race Race { get; private set; }

    public Transform SleepPos;
    public Transform NearPos; //??
    public bool IsFree => _settler == null;

    public void SetSettler(AI.Settler settler) {
        _settler = settler;
        settler.Data.targets.Bed = this;
    }

    public IEnumerable<(Transform point, RaceFlags races)> GetWorkplaces() {
        yield return (NearPos, Race == Race.Plants ? RaceFlags.Plants : RaceFlags.Robots);
    }

    public void ReleaseBed() {
        if (IsFree) {
            return;
        }

        _settler.Data.targets.Bed = null;
        _settler = null;
    }

    private void OnEnable() {
        ActiveObjects<Bed>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<Bed>.Remove(this);
    }
}