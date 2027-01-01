using System.Collections.Generic;
using UnityEngine;

public class CareStation : MonoBehaviour, IWorkplace {
    private AI.Settler _settler, _caregiver;

    public Transform NearPos;
    public Transform CarePos;
    public Transform CaregiverPos;
    public bool IsFree => _settler == null;
    public Race SettlerRace => _settler.Data.names.Race;
    public bool IsFreeCaregiver => _caregiver == null;

    public bool CareSettlerReady = false;

    public void SetSettler(AI.Settler settler) {
        _settler = settler;
        settler.Data.targets.SitOnCareStation = this;
    }

    public void ReleaseCareSettler() {
        if (IsFree) {
            return;
        }

        CareSettlerReady = false;
        _settler.Data.targets.SitOnCareStation = null;
        _settler = null;
    }

    public IEnumerable<(Transform point, RaceFlags races)> GetWorkplaces() {
        yield return (NearPos, RaceFlags.Both);
        yield return (CaregiverPos, RaceFlags.Both);
    }

    public void AddCare() {
        // Подопечный мог уйти или погибнуть, пока за ним ухаживали
        if (IsFree) {
            return;
        }

        _settler.Data.needs.Value.CareData.currentCare += _settler.Data.needs.Value.CareData.onStationCareChange;
    }

    public void SetCaregiverSettler(AI.Settler settler) {
        _caregiver = settler;
    }

    public void ReleaseCaregiverSettler() {
        if (IsFreeCaregiver) {
            return;
        }

        _caregiver = null;
    }

    private void OnEnable() {
        ActiveObjects<CareStation>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<CareStation>.Remove(this);
    }
}