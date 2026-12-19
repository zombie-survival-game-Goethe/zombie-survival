using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ZombieSurvival.EditorTools
{
    // メニュー「ZombieSurvival > Windows版をビルド」で、配布用のフォルダとzipを作る
    public static class BuildWindows
    {
        const string Product = "ZOMBIE SURVIVAL 100";
        const string ExeName = "ZombieSurvival100";

        [MenuItem("ZombieSurvival/Windows版をビルド")]
        public static void Build()
        {
            string project = Path.GetDirectoryName(Application.dataPath);          // E:\smobie_survival\ZombieSurvival100
            string root = Path.Combine(Path.GetDirectoryName(project), "Builds"); // E:\smobie_survival\Builds
            string outDir = Path.Combine(root, ExeName);
            string zip = Path.Combine(root, ExeName + "_Windows.zip");
            string log = Path.Combine(root, "build_log.txt");
            Directory.CreateDirectory(root);
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            if (File.Exists(zip)) File.Delete(zip);

            PlayerSettings.companyName = "KiryuMorimoto";
            PlayerSettings.productName = Product;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
            // IL2CPP は Visual Studio の C++ ツールが要るので、配布テスト用は Mono で書き出す
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            string scene = EditorSceneManager.GetActiveScene().path;
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = Path.Combine(outDir, ExeName + ".exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            var sum = report.summary;
            string text = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\nresult={sum.result}\nerrors={sum.totalErrors}\nsizeMB={sum.totalSize / 1048576.0:F1}\nsec={sum.totalTime.TotalSeconds:F0}\nout={outDir}\n";

            if (sum.result == BuildResult.Succeeded)
            {
                // デバッグ用フォルダは配布に要らないので消す
                foreach (var d in Directory.GetDirectories(outDir, "*DoNotShip*")) Directory.Delete(d, true);
                File.WriteAllText(Path.Combine(outDir, "遊び方.txt"),
                    "ZOMBIE SURVIVAL 100\r\n制作：キリュウ・森本翼\r\n\r\n" +
                    "ZombieSurvival100.exe をダブルクリックで起動します。\r\n" +
                    "「WindowsによってPCが保護されました」と出たら「詳細情報」→「実行」を押してください。\r\n\r\n" +
                    "操作：マウスでボタンを押す／Tab：カバン／Space：照準ミニゲームで撃つ\r\n" +
                    "Esc：タイトルに戻る（タイトルの「終了」でゲームを閉じます）\r\n" +
                    "Alt+Enter：全画面とウィンドウの切り替え\r\n");
                try
                {
                    var p = Process.Start(new ProcessStartInfo("powershell.exe",
                        $"-NoProfile -Command \"Compress-Archive -Path '{outDir}' -DestinationPath '{zip}' -Force\"")
                    { CreateNoWindow = true, UseShellExecute = false });
                    p.WaitForExit(180000);
                    text += File.Exists(zip) ? $"zip={zip}\nzipMB={new FileInfo(zip).Length / 1048576.0:F1}\n" : "zip=FAILED\n";
                }
                catch (Exception e) { text += "zip=FAILED " + e.Message + "\n"; }
            }
            else
            {
                foreach (var step in report.steps)
                    foreach (var m in step.messages)
                        if (m.type == LogType.Error || m.type == LogType.Exception) text += "ERR " + m.content + "\n";
            }
            File.WriteAllText(log, text);
            UnityEngine.Debug.Log("[BuildWindows]\n" + text);
            if (sum.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(zip);
        }
    }
}
