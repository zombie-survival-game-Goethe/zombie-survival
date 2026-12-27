using UnityEditor;
using UnityEngine;
using ZombieSurvival.UnityView;

namespace ZombieSurvival.EditorTools
{
    // 遊んでいる間（Play中）に使うテスト用メニュー。キーが効かない時もマウスで押せる
    public static class DebugMenu
    {
        static GameController Ctl => Application.isPlaying ? Object.FindFirstObjectByType<GameController>() : null;

        [MenuItem("ZombieSurvival/テスト：エンディングを見る")]
        static void Ending() { Ctl?.ShowEnding(); }

        [MenuItem("ZombieSurvival/テスト：次のセーフルームへ")]
        static void Shelter() { Ctl?.DebugShelter(); }

        [MenuItem("ZombieSurvival/テスト：ロケットランチャーを持つ")]
        static void Rocket() { Ctl?.DebugGive("rocket_launcher"); }

        [MenuItem("ZombieSurvival/テスト：作業台の材料をもらう")]
        static void Kit() { Ctl?.DebugKit(); }

        [MenuItem("ZombieSurvival/テスト：演出を順番に見る")]
        static void Cue() { Ctl?.DebugNextCue(); }
    }
}
