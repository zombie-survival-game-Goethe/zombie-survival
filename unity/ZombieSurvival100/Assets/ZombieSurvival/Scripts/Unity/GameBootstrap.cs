// Play を押すと自動でゲームが始まる（シーンに何も置かなくてよい）
using UnityEngine;
using UnityEngine.EventSystems;
using ZombieSurvival.Core;

namespace ZombieSurvival.UnityView
{
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindAnyObjectByType<GameController>() != null) return;

            var json = Resources.Load<TextAsset>("Data/gamedata");
            if (json == null) { Debug.LogError("Resources/Data/gamedata.json が見つかりません"); return; }
            UIKit.ResetCaches();
            UIKit.Font = Resources.Load<Font>("Fonts/DotGothic16-Regular");
            if (UIKit.Font == null) UIKit.Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Application.targetFrameRate = 60;
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; }

            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            var go = new GameObject("ZombieSurvival100");
            go.AddComponent<GameController>().Init(GameData.FromJson(json.text));
        }
    }
}
