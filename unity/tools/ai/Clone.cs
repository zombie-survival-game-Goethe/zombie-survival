// ゲームの状態を丸ごとコピーする（先読み用）。GameData や ～Def（設定データ）は書き換わらないので共有する
using System; using System.Collections; using System.Collections.Generic; using System.Reflection; using System.Runtime.CompilerServices; using System.Runtime.Serialization;
public static class DeepClone {
  class RefEq : IEqualityComparer<object> { public new bool Equals(object a, object b) => ReferenceEquals(a, b); public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o); }
  static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, FieldInfo[]> fieldCache = new System.Collections.Concurrent.ConcurrentDictionary<Type, FieldInfo[]>();
  public static T Copy<T>(T o) => (T)Copy(o, new Dictionary<object, object>(new RefEq()));
  static bool Shared(Type t) => t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t.Name == "GameData" || t.Name.EndsWith("Def") || typeof(MemberInfo).IsAssignableFrom(t) || t == typeof(Type) || t.FullName.StartsWith("System.Collections.Generic.EqualityComparer") || t.FullName.StartsWith("System.Collections.Generic.Comparer") || t.FullName.Contains("GenericEqualityComparer") || t.FullName.Contains("ObjectEqualityComparer");
  static FieldInfo[] Fields(Type t) {
    if (fieldCache.TryGetValue(t, out var f)) return f;
    var list = new List<FieldInfo>();
    for (var x = t; x != null && x != typeof(object); x = x.BaseType) list.AddRange(x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
    return fieldCache[t] = list.ToArray();
  }
  static object Copy(object o, Dictionary<object, object> map) {
    if (o == null) return null;
    var t = o.GetType();
    if (Shared(t)) return o;
    if (map.TryGetValue(o, out var done)) return done;
    if (o is Delegate d) {
      if (d.GetInvocationList().Length > 1) throw new Exception("multicast");
      var tgt = Copy(d.Target, map);
      var nd = tgt == null ? Delegate.CreateDelegate(t, d.Method) : Delegate.CreateDelegate(t, tgt, d.Method);
      map[o] = nd; return nd;
    }
    if (t.IsArray) {
      var a = (Array)o; var na = Array.CreateInstance(t.GetElementType(), a.Length); map[o] = na;
      for (int i = 0; i < a.Length; i++) na.SetValue(Copy(a.GetValue(i), map), i);
      return na;
    }
    var c = FormatterServices.GetUninitializedObject(t); map[o] = c;
    foreach (var f in Fields(t)) f.SetValue(c, Copy(f.GetValue(o), map));
    return c;
  }
}
