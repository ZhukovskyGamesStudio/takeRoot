using System.Collections.Generic;
using System.Linq;
using GameResources;
using UnityEngine;

namespace Survival {
    // Студень остужает комнату сильнее, чем греет печка, а по самой комнате причину не угадать
    public class JellyWarning {
        private readonly ArtifactService _artifacts;
        private readonly IResourceManager _resources;
        private readonly IStorageService _storages;

        public JellyWarning(IWarningsService warnings, ArtifactService artifacts, IResourceManager resources, IStorageService storages) {
            _artifacts = artifacts;
            _resources = resources;
            _storages = storages;
            warnings.Add(NotificationType.Warning, GetChilling);
            warnings.Add(NotificationType.Warning, GetHomeless);
        }

        private WarningData GetChilling(List<AI.Settler> settlers) {
            Vector2? place = _storages.Storages.Where(s => s.GetAmount(ResourceType.ArtifactFrost) > 0).Select(s => (Vector2?)s.transform.position)
                .Concat(FindLying().Select(r => (Vector2?)r.transform.position)).FirstOrDefault(p => _artifacts.IsChilling(ResourceType.ArtifactFrost, Vector2Int.RoundToInt(p.Value)));
            return place == null ? null : new WarningData {
                Message = Localization.Get("Студень студит комнату растений"), Hint = "Поставьте ящик там, где растения не спят, а этот разберите: студень перенесут", Position = place
            };
        }

        // Велели отнести, а все ящики стоят у растений
        private WarningData GetHomeless(List<AI.Settler> settlers) {
            Resource jelly = FindLying().FirstOrDefault(r => r.CommandTarget.Data.CurrentJob == JobType.Transport);
            bool isHomeless = jelly != null && _storages.Storages.Count > 0 && _storages.Storages.All(s => _storages.IsTaboo(jelly.Type, s));
            return !isHomeless ? null : new WarningData {
                Message = Localization.Get("Студень некуда положить"), Hint = "Рядом с растениями он опасен. Поставьте ящик в комнате роботов или в подвале", Position = jelly.transform.position
            };
        }

        private IEnumerable<Resource> FindLying() => _resources.ResourcesOnGround.Where(r => r != null && r.Type == ResourceType.ArtifactFrost);
    }
}
