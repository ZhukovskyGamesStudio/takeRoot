using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using Unity.Netcode;
using UnityEngine;

public class TimeMachine : NetworkBehaviour, IWorkplace {
    [SerializeField]
    public List<Transform> InteractPos;

    [SerializeField]
    private Progress _progressBar;

    [SerializeField]
    private int _neededProgress = 100;

    [SerializeField]
    private float _chargingSpeed = 5;

    public Dictionary<Race, AI.Settler> Chargers;

    private float _progress;
    private Dictionary<Race, bool> _chargedRace;
    private ITimeScaleService _timeScaleService;
    private CommandTarget _commandTarget;

    public bool Charged => _progress >= _neededProgress;

    private void Start() {
        _commandTarget = GetComponent<CommandTarget>();
        Chargers = new Dictionary<Race, AI.Settler> {
            { Race.Plants, null },
            { Race.Robots, null }
        };

        _chargedRace = new Dictionary<Race, bool> {
            { Race.Plants, false },
            { Race.Robots, false }
        };

        _progressBar.ProgressData.Needed = _neededProgress;

        _timeScaleService = ServiceLocator.Container.Single<ITimeScaleService>();
        _timeScaleService.SetTimeMachine(this);
    }

    public IEnumerable<(Transform point, RaceFlags races)> GetWorkplaces() {
        yield return (InteractPos[0], RaceFlags.Robots);
        yield return (InteractPos[1], RaceFlags.Plants);
    }

    public void Charge(Race race) {
        _chargedRace[race] = true;

        foreach (KeyValuePair<Race, bool> kvp in _chargedRace) {
            if (!kvp.Value) return;
        }

        foreach (Race key in _chargedRace.Keys.ToArray()) {
            _chargedRace[key] = false;
        }

        SetProgress(_progress + _chargingSpeed);
        SetProgressClientRpc(_progress);

        if (Charged) {
            _commandTarget.SetPerform(true);
            SetPauseEnabledClientRpc(true);
        }
    }

    [ClientRpc]
    private void SetPauseEnabledClientRpc(bool isEnabled) {
        _timeScaleService.IsReadyForPause.Value = isEnabled;
    }

    public void Use() {
        _commandTarget.SetPerform(false);
        
        SetProgress(0);
        SetProgressClientRpc(_progress);
        SetPauseEnabledClientRpc(false);
    }

    [ClientRpc]
    private void SetProgressClientRpc(float value) {
        SetProgress(value);
    }

    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<TimeMachine>("time machine", m => m._timeScaleService != null, (writer, machine) => {
            writer.Write(machine._progress);
            writer.Write(machine._timeScaleService.IsReadyForPause.Value);
        }, (reader, machine) => {
            machine.SetProgress(reader.ReadSingle());
            machine._timeScaleService.IsReadyForPause.Value = reader.ReadBoolean();
        });
    }

    private void SetProgress(float value) {
        _progress = value;
        _progressBar.ProgressData.Progress.Value = Mathf.RoundToInt(_progress);
    }
}