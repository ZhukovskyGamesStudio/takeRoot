using System.Collections.Generic;

namespace Survival {
    public class GuideSection {
        public string Id;
        public string Title;
        public readonly List<GuidePage> Pages = new();
    }
}
