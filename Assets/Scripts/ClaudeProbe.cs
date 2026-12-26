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
        new System.Threading.Thread(() => { System.Threading.Thread.Sleep(75000); File.AppendAllText(Dir + "/probe.txt", "WATCHDOG\n"); System.Diagnostics.Process.GetCurrentProcess().Kill(); }) { IsBackground = true }.Start();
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
        LevelGeneration.LevelSelection.SelectStreet(7); typeof(MenuEntryPoint).GetMethod("StartSolo", F).Invoke(MenuEntryPoint.Instance, null);
        float t0 = Time.realtimeSinceStartup;
        yield return new WaitUntil(() => Ready || Time.realtimeSinceStartup - t0 > 15);
        yield return W(3);
        var plan = (LevelGeneration.StreetPlan)G(G(S<ILevelGenerationService>(), "_street"), "_plan"); var ts = S<IIngameTimeService>(); var fog = S<IFogOfWarService>(); float len = S<IConfigsProvider>().IngameTimeConfig.IngameDayInMinutes * 60;
        foreach (var f in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(q => q.name == "FogView")) f.enabled = false;
        var opened = (Dictionary<Race, HashSet<Vector2Int>>)G(fog, "_openedCellsD"); foreach (var r in opened.Keys.ToList()) foreach (var h in plan.Houses) opened[r].UnionWith(h.Plan.Rooms.SelectMany(q => q.Cells).Select(c => c + h.Position)); typeof(FogOfWarService).GetMethod("RedrawFog", F).Invoke(fog, null);
        var hs = plan.Houses.OrderByDescending(h => h.IsStreetOnNorth).ThenBy(h => h.Area.x).ToList(); var pick = new[] { hs[1], hs[5], hs[8], hs[3] };
        foreach (var (n, t) in new[] { ("d", .5f), ("n", .95f) }) { ts.SetTime(1, len * t); yield return W(1); for (int i = 0; i < pick.Length; i++) Shot(n + i, pick[i].Area.center + Vector2.up * 2, 12); }
        Log("alive " + All.Length);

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
        if (at != null) { cam.transform.position = new Vector3(at.Value.x, at.Value.y, p0.z); cam.orthographicSize = size; }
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