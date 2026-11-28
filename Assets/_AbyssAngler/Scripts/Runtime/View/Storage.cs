// 存档：PlayerPrefs 里一段 JSON（字典 / 数组 / 数字 / 字符串的最小实现，逻辑层的 IStorage 存取的是对象）
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace AbyssAngler
{
    public class PrefsStorage : IStorage
    {
        public object Get(string key) { var s = PlayerPrefs.GetString(key, ""); if (string.IsNullOrEmpty(s)) return null; try { return MiniJson.Parse(s); } catch { return null; } }
        public void Set(string key, object value) { PlayerPrefs.SetString(key, value == null ? "" : MiniJson.Write(value)); PlayerPrefs.Save(); }
    }

    public static class MiniJson
    {
        public static string Write(object o) { var sb = new StringBuilder(); W(sb, o); return sb.ToString(); }
        static void W(StringBuilder b, object o)
        {
            switch (o)
            {
                case null: b.Append("null"); break;
                case string s: b.Append('"'); foreach (var c in s) { if (c == '"' || c == '\\') b.Append('\\').Append(c); else if (c < 32) b.Append("\\u").Append(((int)c).ToString("x4")); else b.Append(c); } b.Append('"'); break;
                case bool x: b.Append(x ? "true" : "false"); break;
                case IDictionary d: { b.Append('{'); bool f = true; foreach (DictionaryEntry kv in d) { if (!f) b.Append(','); f = false; W(b, kv.Key.ToString()); b.Append(':'); W(b, kv.Value); } b.Append('}'); break; }
                case IEnumerable e: { b.Append('['); bool f = true; foreach (var v in e) { if (!f) b.Append(','); f = false; W(b, v); } b.Append(']'); break; }
                case IFormattable n: b.Append(n.ToString(null, CultureInfo.InvariantCulture)); break;
                default: W(b, o.ToString()); break;
            }
        }
        public static object Parse(string s) { int i = 0; return P(s, ref i); }
        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object P(string s, ref int i)
        {
            Ws(s, ref i);
            switch (s[i])
            {
                case '{': { var d = new Dictionary<string, object>(); i++; Ws(s, ref i); if (s[i] == '}') { i++; return d; } while (true) { Ws(s, ref i); var k = (string)P(s, ref i); Ws(s, ref i); i++; d[k] = P(s, ref i); Ws(s, ref i); if (s[i++] == '}') return d; } }
                case '[': { var l = new List<object>(); i++; Ws(s, ref i); if (s[i] == ']') { i++; return l; } while (true) { l.Add(P(s, ref i)); Ws(s, ref i); if (s[i++] == ']') return l; } }
                case '"': { var b = new StringBuilder(); i++; while (s[i] != '"') { if (s[i] == '\\') { i++; if (s[i] == 'u') { b.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 5; continue; } b.Append(s[i] == 'n' ? '\n' : s[i] == 't' ? '\t' : s[i]); i++; } else b.Append(s[i++]); } i++; return b.ToString(); }
                case 't': i += 4; return true; case 'f': i += 5; return false; case 'n': i += 4; return null;
                default: { int a = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++; var t = s.Substring(a, i - a); if (long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)) return n > int.MaxValue || n < int.MinValue ? (object)n : (int)n; return double.Parse(t, CultureInfo.InvariantCulture); }
            }
        }
    }
}
