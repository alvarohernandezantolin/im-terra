using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Lector JSON mínimo y común a todos los entornos .NET (net46 y net8.0), para no depender de
    /// <c>JavaScriptSerializer</c> (sólo .NET Framework) ni de paquetes. Devuelve objetos como
    /// <see cref="Dictionary{TKey,TValue}"/>, arreglos como <c>object[]</c>, números como <c>double</c>,
    /// y <c>string</c>, <c>bool</c> o <c>null</c>. Lanza <see cref="InvalidDataException"/> si el texto no es JSON válido.
    /// </summary>
    public static class MiniJson
    {
        public static object Parse(string json)
        {
            if (json == null) throw new InvalidDataException("JSON vacío.");
            int i = 0;
            var v = Value(json, ref i);
            Skip(json, ref i);
            if (i != json.Length) throw Err(json, i, "texto después del valor");
            return v;
        }

        /// <summary>Objeto JSON de primer nivel como diccionario.</summary>
        public static Dictionary<string, object> ParseObject(string json)
            => Parse(json) as Dictionary<string, object> ?? throw new InvalidDataException("Se esperaba un objeto JSON.");

        static Exception Err(string s, int i, string what) => new InvalidDataException("JSON no válido en la posición " + i + ": " + what + ".");

        static void Skip(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n' || s[i] == '﻿')) i++;
        }

        static object Value(string s, ref int i)
        {
            Skip(s, ref i);
            if (i >= s.Length) throw Err(s, i, "fin inesperado");
            char c = s[i];
            if (c == '{') return Obj(s, ref i);
            if (c == '[') return Arr(s, ref i);
            if (c == '"') return Str(s, ref i);
            if (Lit(s, ref i, "true")) return true;
            if (Lit(s, ref i, "false")) return false;
            if (Lit(s, ref i, "null")) return null;
            return Num(s, ref i);
        }

        static bool Lit(string s, ref int i, string w)
        {
            if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false;
            i += w.Length;
            return true;
        }

        static Dictionary<string, object> Obj(string s, ref int i)
        {
            var d = new Dictionary<string, object>();
            i++;
            Skip(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return d; }
            while (true)
            {
                Skip(s, ref i);
                if (i >= s.Length || s[i] != '"') throw Err(s, i, "se esperaba el nombre de una propiedad");
                string k = Str(s, ref i);
                Skip(s, ref i);
                if (i >= s.Length || s[i] != ':') throw Err(s, i, "se esperaba «:»");
                i++;
                d[k] = Value(s, ref i);
                Skip(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; return d; }
                throw Err(s, i, "se esperaba «,» o «}»");
            }
        }

        static object[] Arr(string s, ref int i)
        {
            var l = new List<object>();
            i++;
            Skip(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return l.ToArray(); }
            while (true)
            {
                l.Add(Value(s, ref i));
                Skip(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; return l.ToArray(); }
                throw Err(s, i, "se esperaba «,» o «]»");
            }
        }

        static string Str(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++; // comilla de apertura
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp))
                            throw Err(s, i, "secuencia \\u no válida");
                        sb.Append((char)cp);
                        i += 4;
                        break;
                    default: throw Err(s, i, "escape no válido");
                }
            }
            throw Err(s, i, "cadena sin cerrar");
        }

        static object Num(string s, ref int i)
        {
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (i == st || !double.TryParse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                throw Err(s, st, "valor no válido");
            return d;
        }
    }
}
