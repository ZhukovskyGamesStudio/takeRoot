using System.Collections.Generic;
using System.Linq;

namespace Survival {
    // Разбирает файл справочника. Правила записаны в начале Russian.txt
    public static class GuideText {
        public class Entry {
            public string Id, Title;
            public bool IsSection;
            public List<string> Pictures = new(), Keys = new(), Links = new();
            public string Text = string.Empty;
        }

        public static List<Entry> Parse(string file) {
            List<Entry> entries = new();
            foreach (string raw in file.Split('\n')) {
                string line = raw.Trim('\r', ' ', '\uFEFF');
                if (line.StartsWith("//")) {
                    continue;
                }

                if (line.StartsWith("#")) {
                    string[] header = SplitList(line.TrimStart('#'), '|');
                    entries.Add(new Entry { Id = header[0], Title = header.Length > 1 ? header[1] : null, IsSection = !line.StartsWith("##") });
                } else if (entries.Count > 0) {
                    AddLine(entries[^1], line);
                }
            }

            foreach (Entry entry in entries) {
                entry.Text = entry.Text.Trim('\n');
            }

            return entries;
        }

        private static void AddLine(Entry entry, string line) {
            if (line.StartsWith("картинка:")) {
                entry.Pictures.AddRange(GetList(line));
            } else if (line.StartsWith("открывается:")) {
                entry.Keys.AddRange(GetList(line));
            } else if (line.StartsWith("ссылки:")) {
                entry.Links.AddRange(GetList(line));
            } else {
                entry.Text += line + "\n";
            }
        }

        private static string[] GetList(string line) => SplitList(line.Substring(line.IndexOf(':') + 1), ',');

        private static string[] SplitList(string line, char separator) => line.Split(separator).Select(p => p.Trim()).Where(p => p.Length > 0).ToArray();
    }
}
