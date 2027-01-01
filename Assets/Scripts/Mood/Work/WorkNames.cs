namespace Survival {
    public static class WorkNames {
        public static string GetNameKey(this WorkType work) {
            return work switch {
                WorkType.Orders => "приказы",
                WorkType.Repair => "починка",
                WorkType.Utilities => "вода и ток",
                WorkType.Research => "исследования",
                WorkType.Craft => "станки",
                WorkType.Farm => "грядки",
                WorkType.Build => "стройка",
                WorkType.Haul => "переноска",
                WorkType.Care => "уход",
                WorkType.Clean => "уборка",
                _ => work.ToString()
            };
        }
    }
}
