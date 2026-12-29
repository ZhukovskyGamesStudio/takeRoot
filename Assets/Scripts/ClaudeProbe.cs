#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBase.Services;
using UnityEngine;
using UnityEngine.UI;
using LevelGeneration;

public class ClaudeProbe : MonoBehaviour {
    public static string Dir => System.Environment.GetEnvironmentVariable("CLAUDE_PROBE");
    public static void Run() {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/LoadingScene.unity");
        UnityEditor.EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot() {
        if (string.IsNullOrEmpty(Dir)) return;
        GameObject go = new("ClaudeProbe"); DontDestroyOnLoad(go); go.AddComponent<ClaudeProbe>();
        new System.Threading.Thread(() => { System.Threading.Thread.Sleep(200000); File.AppendAllText(Dir + "/probe.txt", "WATCHDOG\n"); System.Diagnostics.Process.GetCurrentProcess().Kill(); }) { IsBackground = true }.Start();
    }
    static void Log(string s) => File.AppendAllText(Dir + "/probe.txt", s + "\n");
    IEnumerator Start() {
        Application.logMessageReceived += (m, st, t) => { if (t == LogType.Exception || t == LogType.Error) Log($"[{t}] {m} {st.Split('\n').FirstOrDefault()}"); };
        IEnumerator r = Scenario();
        while (true) {
            object cur;
            try { if (!r.MoveNext()) break; cur = r.Current; } catch (System.Exception e) { Log("PROBE FAIL " + e); break; }
            yield return cur;
        }
        Log("DONE"); UnityEditor.EditorApplication.Exit(0);
    }
    const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
    static T S<T>() where T : IService => ServiceLocator.Container.Single<T>();
    static WaitForSecondsRealtime W(float t) => new(t);
    static AI.Settler[] All => FindObjectsByType<AI.Settler>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
    static bool Ready => All.Length > 0 && All.All(s => !string.IsNullOrEmpty(s.Data.names.Name)) && FindAnyObjectByType<CoreEntryPoint>() != null;
    static string Res() => string.Join(", ", FindObjectsByType<GameResources.Resource>(FindObjectsSortMode.None).Select(r => $"{r.Type}x{r.Amount}@{(Vector2)r.transform.position}"));

    IEnumerator Scenario() {
        yield return W(1);
        var swL = System.Diagnostics.Stopwatch.StartNew(); MenuEntryPoint.Instance.PlayCell(1, new Vector2Int(25, 27));
        float t0 = Time.realtimeSinceStartup;
        yield return new WaitUntil(() => Ready || Time.realtimeSinceStartup - t0 > 60);
        yield return W(3);
        var bld = G(S<ILevelGenerationService>(), "_district"); var plan = (DistrictPlan)G(bld, "_plan"); var ut = ((DistrictBuilder)bld).Utilities; yield return W(1); var net = ut.Networks;
        void Night(float p) => S<IIngameTimeService>().SetTime(1, S<IConfigsProvider>().IngameTimeConfig.IngameDayInMinutes * 60 * p); Night(.5f);
        var fog = S<IFogOfWarService>(); void Open(RectInt a) { foreach (Race r in new[] { Race.Robots, Race.Plants }) { var d = (System.Collections.Generic.Dictionary<Race, System.Collections.Generic.HashSet<Vector2Int>>)G(fog, "_openedCellsD"); foreach (var c in a.GetCells()) d[r].Add(c); } ((System.Collections.Generic.HashSet<Vector2Int>)G(fog, "_visibleCells")).Clear(); fog.GetType().GetField("_areBlockingViewsOutdated", F).SetValue(fog, true); }
        var fogs = FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(q => q.name == "FogView").ToList();
        Log("nodes " + string.Join(", ", net.Nodes.GroupBy(n => n.Type + "/" + n.Kind).Select(g => g.Key + " " + g.Count()))); Log("lines " + string.Join(", ", net.Lines.GroupBy(l => l.Kind).Select(g => g.Key + " " + g.Count())));
        foreach (var g in plan.Houses.GroupBy(x => x.Plan.Scheme)) { string s = g.Key + " x" + g.Count() + ":"; foreach (NetworkKind k in System.Enum.GetValues(typeof(NetworkKind))) { int has = g.Count(x => ut.GetInlet(x, k) != null); if (has > 0) s += $" {k} {g.Count(x => ut.GetInlet(x, k) != null && ut.Watch(x, k).Value)}/{has}"; } Log(s); }
        S<IPlayerSwitchService>().Switch(); yield return W(1); var view = Object.FindFirstObjectByType<OverlaysView>(); Vector2 door = Vector2.one * 150;
        var picks = plan.Houses.Where(x => x.Plan.Scheme is HouseScheme.School or HouseScheme.Kindergarten or HouseScheme.Supermarket or HouseScheme.Shop or HouseScheme.HeatPoint or HouseScheme.Garages or HouseScheme.Transformer).GroupBy(x => x.Plan.Scheme).Select(g => g.First()).ToList(); foreach (var x in picks) Open(new RectInt(x.Position - new Vector2Int(8, 14), x.Plan.Size + new Vector2Int(16, 20))); yield return W(3);
        foreach (var x in picks) { float z = Mathf.Clamp(Mathf.Max(x.Plan.Size.y * .5f + 4, x.Plan.Size.x * .3f + 2), 7, 34); Vector2 c = x.Area.center + Vector2.up; door = new(c.x, x.Area.yMin); Shot(x.Plan.Scheme + "_plain", c, z); foreach (var (type, tg) in view.Toggles.OrderBy(q => (int)q.Key).Select(q => (q.Key, q.Value)).ToList()) { if (x.Plan.Scheme is HouseScheme.Garages or HouseScheme.Transformer && type != OverlayType.Electricity) continue; tg.isOn = true; yield return W(.6f); Shot(x.Plan.Scheme + "_" + type, c, z); tg.isOn = false; yield return null; } }
        foreach (var f in fogs) f.enabled = false; foreach (var g in net.Nodes.Where(n => n.Type is NetworkNodeType.HeatPoint or NetworkNodeType.GasPoint or NetworkNodeType.Transformer or NetworkNodeType.Pole or NetworkNodeType.Hydrant).GroupBy(n => n.Type + "_" + n.Kind)) { int i = 0; foreach (var n in g.Take(3)) Shot("spot_" + g.Key + i++, n.Position + Vector2.up * 3, 10); } foreach (var n in new[] { "HydrantSign", "GasCabinet", "TransformerKiosk", "HighVoltageTower", "MidVoltagePole" }) { var o = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(q => q.name.StartsWith(n)); Log(n + " " + (o != null ? o.position.ToString() : "none")); if (o != null) Shot("obj_" + n, (Vector2)o.position + Vector2.up * (n == "HighVoltageTower" ? 15 : 3), n == "HighVoltageTower" ? 22 : 8); } foreach (var f in fogs) f.enabled = true;
        Night(.02f); yield return W(1);
        List<IHouseSwitch> Of(Component c) => ((IEnumerable<IHouseSwitch>)c.GetType().GetProperties(F).First(q => typeof(IEnumerable<IHouseSwitch>).IsAssignableFrom(q.PropertyType)).GetValue(c))?.ToList() ?? new List<IHouseSwitch>();
        int Lit() => FindObjectsByType<LightSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length; var panels = FindObjectsByType<SwitchPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>().Concat(FindObjectsByType<HouseTap>(FindObjectsInactive.Include, FindObjectsSortMode.None)).ToList(); Log("panels " + string.Join(", ", panels.GroupBy(p => p.name).Select(g => g.Key + " x" + g.Count() + " empty " + g.Count(p => Of(p).Count == 0) + " [" + string.Join("; ", Of(g.First()).Take(6).Select(s => string.Format(s.NameKey, s.Number) + "=" + s.StateKey)) + "]")));
        foreach (var g in net.Nodes.Where(n => n.HasSwitch).GroupBy(n => n.Type)) Log("switch nodes " + g.Key + " " + g.Count());
        int Fed(NetworkKind k) => plan.Houses.Count(x => ut.GetInlet(x, k) != null && ut.Watch(x, k).Value); Shot("night_on", door, 45);
        foreach (var name in new[] { "TransformerKiosk", "TransformerCabinet", "HeatExchanger", "PumpGroup", "GasCabinet", "Manhole", "HeatChamber" }) { var p = panels.Where(x => x.name.StartsWith(name) && Of(x).Count > 0).OrderBy(x => ((Vector2)x.transform.position - door).sqrMagnitude).FirstOrDefault(); if (p == null) { Log("no " + name); continue; } var sws = Of(p); string St() => $"power {Fed(NetworkKind.LowVoltage)} heat {Fed(NetworkKind.Heat)} hot {Fed(NetworkKind.HotWater)} cold {Fed(NetworkKind.ColdWater)} gas {Fed(NetworkKind.Gas)} lit {Lit()}"; string before = St(); foreach (var s in sws) s.Switch(); yield return W(.7f); Log($"{name} [{string.Join(";", sws.Select(s => s.NameKey))}]: {before} -> {St()}"); if (name.StartsWith("Transformer")) Shot("night_off", door, 45); foreach (var s in sws) s.Switch(); yield return W(.7f); Log("  back " + St()); }

    }

    class FakeInput : IInputService {
        public Vector2 pos; public KeyCode key; public int keyFrame, lmb, rmb; public Rect? sel;
        public bool GetMouseButtonDown(UnityEngine.InputSystem.LowLevel.MouseButton b) => Time.frameCount == (b == UnityEngine.InputSystem.LowLevel.MouseButton.Left ? lmb : b == UnityEngine.InputSystem.LowLevel.MouseButton.Right ? rmb : -1);
        public bool GetMouseButtonUp(UnityEngine.InputSystem.LowLevel.MouseButton b) => false;
        public Vector2 GetScreenMousePosition() => Vector2.zero; public Vector2 GetWorldMousePosition() => pos;
        public bool GetKeyDown(KeyCode k) => k == key && Time.frameCount == keyFrame;
        public System.Action<Rect> OnSelectionEnd { get; set; } public Rect? CurrentSelection => sel; public bool IsPointerOverUi() => false;
        public void Key(KeyCode k) { key = k; keyFrame = Time.frameCount + 1; }
        public void Left(Vector2 p) { pos = p; lmb = Time.frameCount + 1; }
        public void Right(Vector2 p) { pos = p; rmb = Time.frameCount + 1; }
    }
    static object G(object o, string f) { for (var t = o.GetType(); t != null; t = t.BaseType) { var i = t.GetField(f, F); if (i != null) return i.GetValue(o); } return null; }
    static void Put(object o, string f, object v) => o.GetType().GetField(f, F).SetValue(o, v);
    static void Shot(string name, Vector2? at = null, float size = 0) {
        Camera cam = Camera.main; Vector3 p0 = cam.transform.position; float s0 = cam.orthographicSize;
        if (at != null) { cam.transform.position = new Vector3(at.Value.x, at.Value.y, p0.z); cam.orthographicSize = size; var os = ServiceLocator.Container.Single<IOverlayService>(); if (os != null && os.Current != OverlayType.None) os.ChangeOverlayTo(os.Current); }
        Canvas[] cs = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        if (at != null) cs = new Canvas[0];
        RenderTexture rt = new(1600, 900, 24); RenderTexture prev = cam.targetTexture; cam.targetTexture = rt;
        foreach (Canvas c in cs) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1; c.sortingOrder += 5000; }
        Canvas.ForceUpdateCanvases(); cam.Render(); RenderTexture.active = rt;
        Texture2D t = new(1600, 900, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); t.Apply();
        File.WriteAllBytes($"{Dir}/{name}.png", t.EncodeToPNG());
        foreach (Canvas c in cs) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder -= 5000; }
        cam.targetTexture = prev; RenderTexture.active = null; cam.transform.position = p0; cam.orthographicSize = s0;
    }
}
#endif