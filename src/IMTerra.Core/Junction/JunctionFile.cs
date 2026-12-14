using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Datos con que se creó una bocina (spec 032d): segmentos del vial principal y del secundario (rutas relativas a la carpeta de la bocina), puntos de tangencia y enganches,
    /// lado y alineación. Se guardan junto al segmento (<c>&lt;nombre&gt;.ITENL</c>, texto «clave=valor») para que los pasos siguientes (rasante, transversales, sección…) no los pidan otra vez.
    /// </summary>
    public sealed class JunctionFile
    {
        public string MainSegment = "", SecondarySegment = "";
        public double MainPk, MainOffset, SecondaryPk, SecondaryOffset;
        public bool LeftSide;
        public JunctionType Type = JunctionType.LineCurveLine;
        public double Radius = 20, A1 = 10, A2 = 10;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.######", Inv); }

        public static string Path(string segmentPath) { return System.IO.Path.ChangeExtension(segmentPath, ".ITENL"); }

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.Append("# Bocina de interseccion de IM-Terra\r\n");
            sb.Append("principal=").Append(MainSegment).Append("\r\n");
            sb.Append("secundario=").Append(SecondarySegment).Append("\r\n");
            sb.Append("pk_principal=").Append(F(MainPk)).Append("\r\n");
            sb.Append("enganche_principal=").Append(F(MainOffset)).Append("\r\n");
            sb.Append("pk_secundario=").Append(F(SecondaryPk)).Append("\r\n");
            sb.Append("enganche_secundario=").Append(F(SecondaryOffset)).Append("\r\n");
            sb.Append("lado=").Append(LeftSide ? "izquierda" : "derecha").Append("\r\n");
            sb.Append("tipo=").Append(Type == JunctionType.LineCurveLine ? "rcr" : Type == JunctionType.ClothoidCurveClothoid ? "ccc" : "designado").Append("\r\n");
            sb.Append("radio=").Append(F(Radius)).Append("\r\n");
            sb.Append("a_entrada=").Append(F(A1)).Append("\r\n");
            sb.Append("a_salida=").Append(F(A2)).Append("\r\n");
            return sb.ToString();
        }

        public static JunctionFile Parse(string text)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int ln = 0;
            foreach (string raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                ln++;
                string l = raw.Trim();
                if (l.Length == 0 || l[0] == '#') continue;
                int eq = l.IndexOf('=');
                if (eq <= 0) throw new FormatException("Línea " + ln + " no válida en la bocina: «" + l + "».");
                d[l.Substring(0, eq).Trim()] = l.Substring(eq + 1).Trim();
            }
            Func<string, string> get = k => { string v; if (!d.TryGetValue(k, out v)) throw new FormatException("Falta «" + k + "» en la bocina."); return v; };
            Func<string, double> num = k =>
            {
                double v;
                if (!double.TryParse(get(k).Replace(',', '.'), NumberStyles.Float, Inv, out v) || double.IsNaN(v) || double.IsInfinity(v)) throw new FormatException("Valor no válido en «" + k + "».");
                return v;
            };
            var f = new JunctionFile { MainSegment = get("principal"), SecondarySegment = get("secundario"), MainPk = num("pk_principal"), MainOffset = num("enganche_principal"), SecondaryPk = num("pk_secundario"), SecondaryOffset = num("enganche_secundario"), Radius = num("radio"), A1 = num("a_entrada"), A2 = num("a_salida") };
            string side = get("lado").ToLowerInvariant();
            if (side != "izquierda" && side != "derecha") throw new FormatException("El lado de la bocina debe ser «izquierda» o «derecha».");
            f.LeftSide = side == "izquierda";
            string t = get("tipo").ToLowerInvariant();
            if (t == "rcr") f.Type = JunctionType.LineCurveLine; else if (t == "ccc") f.Type = JunctionType.ClothoidCurveClothoid; else if (t == "designado") f.Type = JunctionType.Designated; else throw new FormatException("El tipo de bocina debe ser «rcr», «ccc» o «designado».");
            return f;
        }

        public static JunctionFile Read(string segmentPath)
        {
            string p = Path(segmentPath);
            if (!File.Exists(p)) throw new FileNotFoundException("La bocina no tiene el fichero de datos de la intersección: " + p + " (créela con ITENLACECREAR).", p);
            return Parse(File.ReadAllText(p, Encoding.UTF8));
        }

        public void Write(string segmentPath) { File.WriteAllText(Path(segmentPath), ToText(), new UTF8Encoding(false)); }
    }
}
