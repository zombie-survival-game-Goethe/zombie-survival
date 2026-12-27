// テスト用：このパソコンでコンパイルを確かめるためだけの、Unity の部品の「形だけ」の代用品
using System;
namespace UnityEngine { public struct Rect { public static Rect MinMaxRect(float a,float b,float c,float d)=>default(Rect); public float xMin,yMin,xMax,yMax,width,height; public Vector2 center; }
  public class Object { public string name; public static void Destroy(Object o){} public static T FindAnyObjectByType<T>() where T:Object=>null; public static implicit operator bool(Object o)=>o!=null; }
  public class Component : Object { public Transform transform=>null; public GameObject gameObject=>null; public T GetComponent<T>()=>default(T); public T GetComponentInChildren<T>()=>default(T); public T GetComponentInParent<T>()=>default(T); public T[] GetComponentsInChildren<T>()=>null; }
  public class Behaviour : Component { public bool enabled; }
  public class MonoBehaviour : Behaviour { }
  public class GameObject : Object { public GameObject(string n, params Type[] t){} public T AddComponent<T>() where T:Component=>null; public T GetComponent<T>()=>default(T); public Transform transform=>null; public void SetActive(bool b){} public bool activeInHierarchy, activeSelf; }
  public class Transform : Component { public void SetParent(Transform p,bool w){} public Transform parent; public int childCount=>0; public Transform GetChild(int i)=>null; public void SetSiblingIndex(int i){} public int GetSiblingIndex()=>0; public void SetAsLastSibling(){} public Quaternion localRotation; public Vector3 localScale; public Vector3 localPosition; public Vector3 InverseTransformPoint(Vector3 p)=>p; }
  public class RectTransform : Transform { public Vector2 anchorMin,anchorMax,pivot,anchoredPosition,sizeDelta,offsetMin,offsetMax; public void GetWorldCorners(Vector3[] c){} }
  public struct Vector2 { public float x,y; public Vector2(float x,float y){this.x=x;this.y=y;} public static Vector2 zero, one; public static Vector2 operator+(Vector2 a,Vector2 b)=>a; public static Vector2 operator-(Vector2 a,Vector2 b)=>a; public static Vector2 operator*(Vector2 a,float b)=>a; public static Vector2 operator/(Vector2 a,float b)=>a; public static Vector2 operator*(float b,Vector2 a)=>a; public Vector2 normalized=>this; public static Vector2 Lerp(Vector2 a,Vector2 b,float t)=>a; public static float Distance(Vector2 a,Vector2 b)=>0; }
  public struct Vector3 { public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;} public static Vector3 one; public static Vector3 operator*(Vector3 a,float b)=>a; public float x,y,z; public static Vector3 operator+(Vector3 a,Vector3 b)=>a; public static Vector3 operator/(Vector3 a,float b)=>a; }
  public struct Quaternion { public static Quaternion identity; public static Quaternion Euler(float x,float y,float z)=>default(Quaternion); public static Quaternion operator*(Quaternion a,Quaternion b)=>a; }
  public struct Color { public float r,g,b,a; public Color(float r,float g,float b,float a=1){this.r=r;this.g=g;this.b=b;this.a=a;} public static Color white,black,red; public static Color Lerp(Color a,Color b,float t)=>a; }
  public struct Color32 { public byte r,g,b,a; public Color32(byte r,byte g,byte b,byte a){this.r=r;this.g=g;this.b=b;this.a=a;} }
  public static class ColorUtility { public static bool TryParseHtmlString(string s,out Color c){c=default(Color);return true;} }
  public enum FilterMode{Point,Bilinear} public enum TextureWrapMode{Clamp} public enum TextureFormat{RGBA32}
  public class Texture : Object { public int width,height; public FilterMode filterMode; public TextureWrapMode wrapMode; public virtual bool isReadable=>true; }
  public class Texture2D : Texture { public Texture2D(int w,int h,TextureFormat f,bool m){} public Color32[] GetPixels32()=>null; public void SetPixels32(Color32[] p){} public void Apply(){} }
  public class TextAsset : Object { public string text; } public class Font : Object {}
  public static class Resources { public static T Load<T>(string p) where T:Object=>null; public static T GetBuiltinResource<T>(string p) where T:Object=>null; }
  public static class Mathf { public const float PI=3.14f; public static float Sin(float f)=>f; public static float Cos(float f)=>f; public static float Abs(float f)=>f; public static float Sqrt(float f)=>f; public static float Clamp01(float f)=>f; public static float Clamp(float f,float a,float b)=>f; public static int Clamp(int f,int a,int b)=>f; public static float Lerp(float a,float b,float t)=>a; public static float Pow(float a,float b)=>a; public static float Round(float f)=>f; public static int RoundToInt(float f)=>0; public static float Min(float a,float b)=>a; public static int Min(int a,int b)=>a; public static int FloorToInt(float f)=>0; public static float Floor(float f)=>f; public static float Exp(float f)=>f; public static float Max(float a,float b)=>a; public const float Rad2Deg=57.3f; public static float MoveTowards(float a,float b,float d)=>a; public static float Atan2(float y,float x)=>0; }
  public enum KeyCode{Space,Tab,Escape,R,F8,F9,F10,Q,E} public static class Input { public static bool GetKeyDown(KeyCode k)=>false; public static bool GetMouseButtonDown(int b)=>false; }
  public static class Random { public static Vector2 insideUnitCircle; public static float value; public static float Range(float a,float b)=>a; }
  public static class Time { public static float time, deltaTime; }
  public static class Application { public static int targetFrameRate; public static void Quit(){} public static void Quit(int c){} }
  public enum CameraClearFlags{SolidColor} public class Camera : Behaviour { public static Camera main; public CameraClearFlags clearFlags; public Color backgroundColor; }
  public static class PlayerPrefs { public static int GetInt(string k,int d)=>d; public static void SetInt(string k,int v){} }
  public static class Debug { public static void LogError(object o){} }
  public enum RuntimeInitializeLoadType{AfterSceneLoad} public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t){} }
  public class AudioClip : Object { public static AudioClip Create(string n,int l,int c,int f,bool s)=>null; public bool SetData(float[] d,int o)=>true; }
  public class AudioSource : Behaviour { public bool playOnAwake; public void PlayOneShot(AudioClip c,float v){} }
  public enum TextAnchor{UpperLeft,UpperCenter,MiddleLeft,MiddleCenter,MiddleRight,LowerLeft,UpperRight,LowerCenter,LowerRight} public enum HorizontalWrapMode{Wrap} public enum VerticalWrapMode{Truncate,Overflow}
  public enum RenderMode{ScreenSpaceOverlay} public class Canvas : Behaviour { public RenderMode renderMode; public float scaleFactor; }
  public struct Vector2Int { public int x,y; public Vector2Int(int x,int y){this.x=x;this.y=y;} public static Vector2Int operator-(Vector2Int a,Vector2Int b)=>a; }
  public static class RectTransformUtility { public static bool RectangleContainsScreenPoint(RectTransform r,Vector2 p,Camera c)=>false; public static bool ScreenPointToLocalPointInRectangle(RectTransform r, Vector2 p, Camera c, out Vector2 lp){lp=p;return true;} }
}
namespace UnityEngine.Events { public class UnityEvent { public void AddListener(Action a){} } }
namespace UnityEngine.EventSystems { public interface IPointerEnterHandler { void OnPointerEnter(PointerEventData e); } public interface IPointerExitHandler { void OnPointerExit(PointerEventData e); }
  public class UIBehaviour : MonoBehaviour {} public class BaseEventData {} public class PointerEventData : BaseEventData { public UnityEngine.Vector2 pressPosition; public Vector2 position, delta; public Camera pressEventCamera; }
  public interface IBeginDragHandler { void OnBeginDrag(PointerEventData e); } public interface IDragHandler { void OnDrag(PointerEventData e); } public interface IEndDragHandler { void OnEndDrag(PointerEventData e); }
  public interface IPointerDownHandler { void OnPointerDown(PointerEventData e); }
  public class EventSystem : UIBehaviour { public static EventSystem current; public void SetSelectedGameObject(GameObject g){} }
  public class StandaloneInputModule : UIBehaviour {}
}
namespace UnityEngine.UI {
  using UnityEngine.EventSystems;
  public class Graphic : UIBehaviour { public Color color; public bool raycastTarget; public RectTransform rectTransform=>null; }
  public class MaskableGraphic : Graphic {}
  public class Image : MaskableGraphic {} public class RawImage : MaskableGraphic { public Texture texture; }
  public class Text : MaskableGraphic { public Font font; public int fontSize, resizeTextMinSize, resizeTextMaxSize; public TextAnchor alignment; public bool supportRichText, resizeTextForBestFit; public HorizontalWrapMode horizontalOverflow; public VerticalWrapMode verticalOverflow; public string text; }
  public class Shadow : UIBehaviour { public Color effectColor; public Vector2 effectDistance; public bool useGraphicAlpha; } public class Outline : Shadow {}
  public struct ColorBlock { public Color normalColor,highlightedColor,pressedColor,disabledColor; public float colorMultiplier; }
  public class Selectable : UIBehaviour { public ColorBlock colors; public bool interactable; }
  public class Button : Selectable { public class ButtonClickedEvent : UnityEngine.Events.UnityEvent {} public ButtonClickedEvent onClick; }
  public class CanvasScaler : UIBehaviour { public enum ScaleMode{ScaleWithScreenSize} public enum ScreenMatchMode{Expand} public ScaleMode uiScaleMode; public Vector2 referenceResolution; public ScreenMatchMode screenMatchMode; }
  public class GraphicRaycaster : UIBehaviour {} public class RectMask2D : UIBehaviour {}
  public class LayoutGroup : UIBehaviour { public TextAnchor childAlignment; }
  public class HorizontalLayoutGroup : LayoutGroup { public float spacing; public bool childControlWidth, childControlHeight, childForceExpandWidth; }
  public class GridLayoutGroup : LayoutGroup { public enum Constraint{FixedColumnCount} public Vector2 cellSize, spacing; public Constraint constraint; public int constraintCount; }
}
namespace UnityEngine.InputSystem {
  public class KeyControl { public bool wasPressedThisFrame; } public class Keyboard { public static Keyboard current; public KeyControl spaceKey, tabKey, escapeKey, rKey, f8Key, f9Key, f10Key, qKey, eKey; } public class ButtonControl { public bool wasPressedThisFrame; } public class Mouse { public static Mouse current; public ButtonControl rightButton; }
}
namespace UnityEngine.InputSystem.UI { public class InputSystemUIInputModule : UnityEngine.EventSystems.UIBehaviour {} }
namespace UnityEditor {
  public enum TextureImporterType{Default} public enum TextureImporterNPOTScale{None} public enum TextureImporterCompression{Uncompressed}
  public class AssetImporter : UnityEngine.Object {}
  public class TextureImporter : AssetImporter { public TextureImporterType textureType; public TextureImporterNPOTScale npotScale; public bool mipmapEnabled, alphaIsTransparency, isReadable; public UnityEngine.FilterMode filterMode; public UnityEngine.TextureWrapMode wrapMode; public TextureImporterCompression textureCompression; public int maxTextureSize; }
  public class AssetPostprocessor { public string assetPath; public AssetImporter assetImporter; }
}
