using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Сборка из командной строки: -executeMethod BuildScript.BuildWindows [-buildOutput папка]
public static class BuildScript {
    private const string DefaultOutput = "Builds/Windows";
    private const string SteamAppIdFile = "steam_appid.txt";

    public static void BuildWindows() {
        string output = GetArgument("-buildOutput") ?? DefaultOutput;
        BuildPlayerOptions options = new() {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = Path.Combine(output, "TakeRoot.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;
        Debug.Log($"Build {summary.result}: {summary.outputPath}, {summary.totalErrors} errors, {summary.totalTime.TotalSeconds:0} s");
        if (summary.result != BuildResult.Succeeded) {
            EditorApplication.Exit(1);
            return;
        }

        // Без этого файла Steam перезапускает игру через свой клиент
        File.Copy(SteamAppIdFile, Path.Combine(output, SteamAppIdFile), true);
    }

    private static string GetArgument(string name) {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
