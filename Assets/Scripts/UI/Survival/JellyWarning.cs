using System.Collections.Generic;
using System.Linq;
using GameResources;

namespace Survival {
    // Студень не кладут рядом с растениями, и причины, почему его не несут, на экране не видно
    public class JellyWarning {
        private readonly IResourceManager _resources;
        private readonly IStorageService _storages;

        public JellyWarning(IWarningsService warnings, IResourceManager resources, IStorageService storages) {
            _resources = resources;
            _storages = storages;
            warnings.Add(NotificationType.Warning, GetHomeless);
        }

        // Велели отнести, а все ящики, где его можно хранить, стоят у растений
        private WarningData GetHomeless(List<AI.Settler> settlers) {
            Resource jelly = FindLying().FirstOrDefault(r => r.CommandTarget.Data.CurrentJob == JobType.Transport);
            bool isHomeless = jelly != null && _storages.Storages.Any(s => s.Accepts(jelly.Type)) && _storages.Storages.Where(s => s.Accepts(jelly.Type)).All(s => _storages.IsTaboo(jelly.Type, s));
            return !isHomeless ? null : new WarningData { Message = "Студень некуда положить", Position = jelly.transform.position };
        }

        private IEnumerable<Resource> FindLying() => _resources.ResourcesOnGround.Where(r => r != null && r.Type == ResourceType.ArtifactFrost);
    }
}
