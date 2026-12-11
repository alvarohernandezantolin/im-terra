using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Un grupo de entidades añadidas a un perfil dibujado (terreno incorporado, proyecciones, rótulos, bloques, textos), por manejador.</summary>
    public sealed class ProfileLinkExtra
    {
        /// <summary>«TERRENO», «PROYPUN», «PROYPOL», «PLANTA», «ROTULO», «BLOQUE» o «TEXTO».</summary>
        public string Kind = "";
        public string Name = "";
        public List<string> Handles = new List<string>();
    }

    /// <summary>
    /// Vínculo de un perfil longitudinal dibujado con su origen (spec 064b, RF-1; D-9): nombre, <c>.LON</c>, eje y superficie, marco, longitud, opciones de
    /// dibujo y las entidades que lo forman (las del dibujo y las añadidas después), por manejador en hexadecimal. Se guarda como texto en un
    /// <c>Xrecord</c> del dibujo, como el de las matrices de transversales (<see cref="CrossLink"/>).
    /// </summary>
    public sealed class ProfileLink
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public string Name = "", LonPath = "", AxisPath = "", SurfacePath = "";
        /// <summary>Segmento de vial (<c>.ITSEG</c>) del perfil compuesto que dibuja <c>ITSEGPERFILES</c> (spec 064d, D-24); vacío en los demás.</summary>
        public string SegmentPath = "";
        public ProfileFrame Frame = new ProfileFrame();
        public double Length;
        /// <summary>Opciones de dibujo (<c>LongProfileOptions</c> en XML) para volver a dibujar el perfil en el mismo sitio.</summary>
        public string OptionsXml = "";
        /// <summary>Entidades del dibujo del perfil (terreno, guitarra, ordenadas, textos…).</summary>
        public List<string> Base = new List<string>();
        public List<ProfileLinkExtra> Extras = new List<ProfileLinkExtra>();

        /// <summary>PK final del perfil.</summary>
        public double PkEnd { get { return Frame.Pk0 + Length; } }

        public IEnumerable<string> AllHandles() { return Base.Concat(Extras.SelectMany(e => e.Handles)); }

        static string Enc(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? "")); }
        static string Dec(string s) { return string.IsNullOrEmpty(s) ? "" : Encoding.UTF8.GetString(Convert.FromBase64String(s)); }
        static string R(double v) { return v.ToString("R", Inv); }
        static double D(string s) { return double.Parse(s, NumberStyles.Float, Inv); }

        /// <summary>Texto del vínculo: una línea «clave=valor» por dato; los textos libres en Base64.</summary>
        public string ToText()
        {
            var sb = new StringBuilder();
            sb.Append("VERSION=1\n");
            sb.Append("NAME=").Append(Enc(Name)).Append('\n');
            sb.Append("LON=").Append(Enc(LonPath)).Append('\n');
            sb.Append("AXIS=").Append(Enc(AxisPath)).Append('\n');
            sb.Append("SURFACE=").Append(Enc(SurfacePath)).Append('\n');
            if (!string.IsNullOrEmpty(SegmentPath)) sb.Append("SEGMENT=").Append(Enc(SegmentPath)).Append('\n');
            sb.Append("FRAME=").Append(string.Join(";", new[] { Frame.OriginX, Frame.OriginY, Frame.Datum, Frame.Exaggeration, Frame.Pk0 }.Select(R))).Append('\n');
            sb.Append("LENGTH=").Append(R(Length)).Append('\n');
            sb.Append("OPTIONS=").Append(Enc(OptionsXml)).Append('\n');
            sb.Append("BASE=").Append(string.Join(";", Base)).Append('\n');
            foreach (var e in Extras) sb.Append("EXTRA=").Append(e.Kind).Append('|').Append(Enc(e.Name)).Append('|').Append(string.Join(";", e.Handles)).Append('\n');
            return sb.ToString();
        }

        public static ProfileLink Parse(string text)
        {
            var l = new ProfileLink();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                switch (k)
                {
                    case "NAME": l.Name = Dec(v); break;
                    case "LON": l.LonPath = Dec(v); break;
                    case "AXIS": l.AxisPath = Dec(v); break;
                    case "SURFACE": l.SurfacePath = Dec(v); break;
                    case "SEGMENT": l.SegmentPath = Dec(v); break;
                    case "FRAME":
                        var f = v.Split(';');
                        if (f.Length >= 5) l.Frame = new ProfileFrame { OriginX = D(f[0]), OriginY = D(f[1]), Datum = D(f[2]), Exaggeration = D(f[3]), Pk0 = D(f[4]) };
                        break;
                    case "LENGTH": l.Length = D(v); break;
                    case "OPTIONS": l.OptionsXml = Dec(v); break;
                    case "BASE": l.Base = Split(v); break;
                    case "EXTRA":
                        var p = v.Split('|');
                        if (p.Length >= 3) l.Extras.Add(new ProfileLinkExtra { Kind = p[0], Name = Dec(p[1]), Handles = Split(p[2]) });
                        break;
                }
            }
            return l;
        }

        static List<string> Split(string v) { return v.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList(); }
    }
}
