using System;
using System.Collections.Generic;

public interface IBuildingService : IService {
	public IReadOnlyList<BuildingBlueprint> Blueprints { get; }
	// Держит ли чертёж в курсоре этот игрок. У второго он свой
	public bool IsPlacing { get; }
	public BuildingBlueprint GetBuildingBlueprintWithTransportJob(Func<BuildingBlueprint, bool> isSuitable);
	public BuildingBlueprint GetBuildingBlueprintWithBuildJob(Func<BuildingBlueprint, bool> isSuitable);
	public void CreateBuildingBlueprint(string buildingName, Race placedByRace);
	public void StartPlacing(BuildingBlueprint blueprint);
	public void PlaceBlueprint(BuildingBlueprint blueprint);
	public void CancelBlueprint(BuildingBlueprint blueprint);
	public void Build(BuildingBlueprint blueprint);
}