using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// Build helpers:
///  • macOS: the team radio needs the microphone, so the app's Info.plist gets
///    NSMicrophoneUsageDescription, and the app is re-signed (ad hoc) afterwards.
///  • Menu "Kart Wars/Build for friends (Mac + Windows)" exports both players
///    into Builds/ and zips them, ready to share.
public class KartBuildTools : IPostprocessBuildWithReport
{
    public int callbackOrder => 100;
    const string MicReason = "Kart Wars uses the microphone for the team radio (push-to-talk voice chat with your friends).";

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneOSX) return;
        string app = report.summary.outputPath;
        string plist = Path.Combine(app, "Contents/Info.plist");
        if (!File.Exists(plist)) return;
        string text = File.ReadAllText(plist);
        if (!text.Contains("NSMicrophoneUsageDescription"))
        {
            Run("/usr/libexec/PlistBuddy", $"-c \"Add :NSMicrophoneUsageDescription string '{MicReason}'\" \"{plist}\"");
            Run("/usr/bin/codesign", $"--force --deep -s - \"{app}\"");
        }
    }

    static void Run(string exe, string args)
    {
        try
        {
            var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true });
            p.WaitForExit(60000);
            if (p.ExitCode != 0) UnityEngine.Debug.LogWarning($"[KartBuild] {Path.GetFileName(exe)} exited {p.ExitCode}: {p.StandardError.ReadToEnd()}");
        }
        catch (System.Exception e) { UnityEngine.Debug.LogWarning("[KartBuild] " + e.Message); }
    }

    const string Scene = "Assets/CartoonTracksPack1/Track1/Demo Scenes/complete_track_demo.unity";

    [MenuItem("Kart Wars/Build for friends (Mac + Windows)")]
    public static void BuildForFriends() => BuildAll(Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds")));

    public static string BuildAll(string outDir)
    {
        Directory.CreateDirectory(outDir);
        PlayerSettings.productName = "Kart Wars";
        PlayerSettings.runInBackground = true;
        var log = new System.Text.StringBuilder();

        var mac = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { Scene }, target = BuildTarget.StandaloneOSX,
            locationPathName = Path.Combine(outDir, "Mac/KartWars.app"), options = BuildOptions.None
        });
        log.AppendLine("Mac: " + mac.summary.result + " " + mac.summary.totalErrors + " errors");

        var win = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { Scene }, target = BuildTarget.StandaloneWindows64,
            locationPathName = Path.Combine(outDir, "Windows/KartWars.exe"), options = BuildOptions.None
        });
        log.AppendLine("Windows: " + win.summary.result + " " + win.summary.totalErrors + " errors");

        // Player guide next to each game
        string guide = Path.Combine(outDir, "COMO_JUGAR.txt");
        if (File.Exists(guide))
        {
            if (mac.summary.result == BuildResult.Succeeded) File.Copy(guide, Path.Combine(outDir, "Mac/COMO_JUGAR.txt"), true);
            if (win.summary.result == BuildResult.Succeeded) File.Copy(guide, Path.Combine(outDir, "Windows/COMO_JUGAR.txt"), true);
        }
        // Zips: the Mac one keeps the app's symlinks (zip -y) and carries the guide
        if (mac.summary.result == BuildResult.Succeeded)
        {
            File.Delete(Path.Combine(outDir, "KartWars-Mac.zip"));
            Run("/bin/sh", $"-c \"cd '{Path.Combine(outDir, "Mac")}' && /usr/bin/zip -qry ../KartWars-Mac.zip KartWars.app COMO_JUGAR.txt -x '*.DS_Store'\"");
        }
        if (win.summary.result == BuildResult.Succeeded)
        {
            // Debug symbols are not needed by players
            foreach (var d in Directory.GetDirectories(Path.Combine(outDir, "Windows"), "*BackUpThisFolder*")) Directory.Delete(d, true);
            File.Delete(Path.Combine(outDir, "KartWars-Windows.zip"));
            Run("/usr/bin/ditto", $"-c -k --norsrc --keepParent \"{Path.Combine(outDir, "Windows")}\" \"{Path.Combine(outDir, "KartWars-Windows.zip")}\"");
        }
        UnityEngine.Debug.Log("[KartBuild] " + log);
        return log.ToString();
    }
}
