using System.Collections.Generic;
using System.Linq;

public class ResearchViewPresenter {
    private readonly ResearchPanelView _view;
    private readonly IResearchService _service;
    private readonly INetworkService _network;

    private Dictionary<Research, ResearchData> _initResearchData;

    public ResearchViewPresenter(ResearchPanelView view, IResearchService service, INetworkService network) {
        _view = view;
        _service = service;
        _network = network;
        _initResearchData = _service.GetInitResearchData();
        
        _view.InitData(_initResearchData, service.GetResearchData(), this);
    }

    public void SelectResearch(Research research) {
        _service.SelectResearch(research);
    }

    public bool HasStation => _service.HasStation;

    public Research GetSuggested() {
        Research current = _service.GetResearchData().CurrentResearch;
        if (current != Research.None) {
            return current;
        }

        ResearchBranch mine = _network.MyRace.Value == Race.Plants ? ResearchBranch.Plants : ResearchBranch.Robots;
        ResearchData first = _initResearchData.Values.Where(r => !r.IsDisabled && r.Researchable && !_service.IsResearched(r.Id))
            .OrderBy(r => r.Branch == mine ? 0 : r.Branch == ResearchBranch.Common ? 1 : 2).ThenBy(r => r.Cell.x).ThenBy(r => r.Cell.y).FirstOrDefault();
        return first?.Id ?? Research.None;
    }

    public ResearchData GetResearchData(Research research) {
        return _initResearchData[research];
    }
}