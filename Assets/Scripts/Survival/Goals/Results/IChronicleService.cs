using System.Collections.Generic;

namespace Survival {
    // Летопись партии: что пережили и когда. Любая система может добавить свою строку
    public interface IChronicleService : IService {
        IReadOnlyList<ChronicleLine> Lines { get; }

        // Русский ключ
        void Record(string key, params object[] args);
    }
}
