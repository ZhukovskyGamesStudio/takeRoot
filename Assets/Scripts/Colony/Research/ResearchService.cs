using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class ResearchService : IResearchService {
    private const string StateKey = "research", SelectKey = "select research";

    private readonly ISharingService _sharing;
    private ResearchSaveData _researchSaveData;
    private ResearchConfig _researchConfig;
    private List<ResearchStation> _researchStations = new List<ResearchStation>();

    private Dictionary<Research, ResearchData> _researchData;

    public Action OnResearchFinished { get; set; }
    public bool HasStation => _researchStations.Count > 0;

    public ResearchService(IConfigsProvider configsProvider, ISharingService sharing) {
        _sharing = sharing;
        _researchConfig = configsProvider.Get<ResearchConfig>();

        CreateMockResearchData();
        LoadResearchData();
        UpdateResearchable();

        _sharing.Share(StateKey, WriteState, ReadState);
        _sharing.Answer(SelectKey, (_, reader) => StartResearch((Research)reader.ReadInt32()));
    }

    private void WriteState(SharedWriter writer) {
        writer.Write((int)_researchSaveData.CurrentResearch);
        foreach (ResearchData research in _researchConfig.Researches) {
            writer.Write(_researchSaveData.ResearchProgress[research.Id]);
        }
    }

    private void ReadState(SharedReader reader) {
        // Сам выбор идёт сетевой переменной и может чуть отстать, столы без него покажут прошлое исследование
        if ((Research)reader.ReadInt32() != _researchSaveData.CurrentResearch) {
            reader.MarkIncomplete();
        }

        bool isFinished = false;
        foreach (ResearchData research in _researchConfig.Researches) {
            bool wasResearched = IsResearched(research.Id);
            _researchSaveData.ResearchProgress[research.Id] = reader.ReadInt32();
            isFinished |= !wasResearched && IsResearched(research.Id);
        }

        UpdateResearchable();
        UpdateStationsData();
        if (isFinished) {
            OnResearchFinished?.Invoke();
        }
    }

    public bool IsResearched(Research research) {
        return _researchData[research].Price == _researchSaveData.ResearchProgress[research];
    }

    private void CreateMockResearchData() {
        //тут можешь создавать рандомные параметры для теста
        _researchSaveData = new ResearchSaveData();
    }

    private void LoadResearchData() {
        _researchData = new Dictionary<Research, ResearchData>();

        foreach (ResearchData research in _researchConfig.Researches) {
            _researchData[research.Id] = research;
        }
    }

    public Dictionary<Research, ResearchData> GetInitResearchData() {
        return _researchData;
    }

    public ResearchSaveData GetResearchData() {
        return _researchSaveData;
    }

    public void SelectResearch(Research research) => _sharing.Ask(SelectKey, w => w.Write((int)research));

    private void StartResearch(Research research) {
        if (_researchSaveData.ResearchProgress[research] == _researchData[research].Price) return;
        if (!_researchData[research].Researchable) return;
        NetworkDataHolder.Instance.ResearchNetworkData.SelectResearch(research);
        UpdateStationsData();
    }

    public void AddResearchPoints(int points) {
        if (_researchSaveData.CurrentResearch == Research.None) {
            return;
        }

        Research currentResearch = _researchSaveData.CurrentResearch;
        int resultPoints = _researchSaveData.ResearchProgress[currentResearch] + points;

        if (resultPoints > _researchData[currentResearch].Price) {
            resultPoints = _researchData[currentResearch].Price;
        }

        _researchSaveData.ResearchProgress[currentResearch] = resultPoints;
        if (resultPoints == _researchData[currentResearch].Price) {
            NetworkDataHolder.Instance.ResearchNetworkData.SelectResearch(Research.None);
            UpdateResearchable();
            OnResearchFinished?.Invoke();
        }

        UpdateStationsData();
    }

    private void UpdateResearchable() {
        foreach (ResearchData research in _researchConfig.Researches) {
            research.Researchable = true;
            foreach (Research requirement in research.Requirements) {
                int progress = _researchSaveData.ResearchProgress[requirement];
                int price = _researchData[requirement].Price;

                if (progress != price) {
                    research.Researchable = false;
                    break;
                }
            }
        }
    }

    public void RegisterResearchStation(ResearchStation researchStation) {
        _researchStations.Add(researchStation);
    }

    public void UnregisterResearchStation(ResearchStation researchStation) {
        _researchStations.Remove(researchStation);
    }

    public ResearchStation GetResearchStationWithResearch(Race race) {
        Race other = race == Race.Plants ? Race.Robots : Race.Plants;
        // Сначала к тому столу, где уже ждут
        return _researchStations.Where(r => r.HasResearch && r.GetResearcher(race) == null).OrderByDescending(r => r.GetResearcher(other) != null).FirstOrDefault();
    }

    private void UpdateStationsData() {
        foreach (ResearchStation station in _researchStations) {
            station.SetResearchData();
        }
    }

    public void UnlockAllResearches() {
        foreach (var (type, data) in _researchData) {
            SelectResearch(type);
            AddResearchPoints(data.Price);
        }
    }
}