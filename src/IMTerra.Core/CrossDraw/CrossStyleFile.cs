using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Estilo de representación del dibujo de transversales (spec 034b, RF-6): fichero de texto propio <c>.ITTDB</c> (UTF-8 sin BOM, CRLF, una línea
    /// <c>clave=valor</c> por opción, con la versión en la primera). No lee ni escribe el <c>.TDB</c> de el programa de referencia (binario no deducido) [D-4].
    /// </summary>
    public static class CrossStyleFile
    {
        public const string Header = "ITTDB 1";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static IEnumerable<FieldInfo> Fields() { return typeof(CrossDrawOptions).GetFields(BindingFlags.Public | BindingFlags.Instance); }

        public static string ToText(CrossDrawOptions o)
        {
            var sb = new StringBuilder();
            sb.Append(Header).Append("\r\n");
            foreach (var f in Fields())
            {
                object v = f.GetValue(o);
                string s = v is bool ? ((bool)v ? "1" : "0") : v is double ? ((double)v).ToString("R", Inv) : v is Enum ? v.ToString() : Convert.ToString(v, Inv);
                sb.Append(f.Name).Append('=').Append((s ?? "").Replace("\r", "\r").Replace("\n", "\n")).Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>Opciones de un estilo; las claves ausentes o desconocidas se ignoran (versión futura) y las ausentes quedan por defecto.</summary>
        public static CrossDrawOptions Parse(string text)
        {
            var lines = (text ?? "").Replace("\r\n", "\n").Split('\n');
            if (lines.Length == 0 || !lines[0].StartsWith("ITTDB", StringComparison.Ordinal)) throw new FormatException("No es un estilo de transversales (.ITTDB): falta la cabecera «ITTDB».");
            var o = new CrossDrawOptions();
            var map = Fields().ToDictionary(f => f.Name, StringComparer.Ordinal);
            foreach (string raw in lines.Skip(1))
            {
                int i = raw.IndexOf('=');
                if (i <= 0) continue;
                FieldInfo f;
                if (!map.TryGetValue(raw.Substring(0, i), out f)) continue;
                string s = raw.Substring(i + 1).Replace("\n", "\n").Replace("\r", "\r");
                try
                {
                    if (f.FieldType == typeof(bool)) f.SetValue(o, s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (f.FieldType == typeof(int)) f.SetValue(o, int.Parse(s, Inv));
                    else if (f.FieldType == typeof(double)) f.SetValue(o, double.Parse(s, Inv));
                    else if (f.FieldType == typeof(string)) f.SetValue(o, s);
                    else if (f.FieldType.IsEnum) f.SetValue(o, Enum.Parse(f.FieldType, s));
                }
                catch (FormatException) { throw new FormatException("Valor no válido en el estilo: «" + raw + "»."); }
                catch (ArgumentException) { throw new FormatException("Valor no válido en el estilo: «" + raw + "»."); }
            }
            return o;
        }

        public static void Write(string path, CrossDrawOptions o) { File.WriteAllText(path, ToText(o), new UTF8Encoding(false)); }

        public static CrossDrawOptions Read(string path) { return Parse(File.ReadAllText(path, Encoding.UTF8)); }
    }
}
