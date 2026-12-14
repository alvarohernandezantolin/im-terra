using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Salidas de un listado de replanteo (spec 027a, RF-9): tabla para la ventana, texto con las columnas fijas de el programa de referencia, CSV y fichero de puntos `.PUN`.
    /// El texto no lleva cabecera, con fin de línea CRLF: <c>PK(10) RET(8) X(11) Y(11) Z(8) Az(8, 4 dec.) Dist(8) Código</c> [APP §57].
    /// </summary>
    public static class StakeListing
    {
        const string Eol = "\r\n";

        static string N(double v, int width, int dec)
        {
            string s = ListingTable.Cell(double.IsNaN(v) ? 0 : v, dec, false);
            return s.PadLeft(width);
        }

        static string Az(double gon, StakeTable t, int dec, int width) { return N(Staking.Convert(gon, t.Unit), width, dec); }

        /// <summary>Texto con las columnas de el programa de referencia; sin bases lleva solo coordenadas (no se replican las dos columnas al origen de el programa de referencia, D-4).</summary>
        public static string Text(StakeTable t)
        {
            if (t == null) throw new ArgumentNullException("t");
            var sb = new StringBuilder();
            foreach (var r in t.Rows)
            {
                if (t.Kind == StakeTableKind.PkOffset)
                {
                    // «Listado completo»: PK(8) RET X(11) Y(11) Z(8) azimut(8, 3 dec.) radio(8) código
                    sb.Append(N(r.Pk, 8, 3)).Append(' ').Append(N(r.Offset, 0, 3)).Append(' ').Append(N(r.X, 11, 3)).Append(' ').Append(N(r.Y, 11, 3)).Append(' ').Append(N(r.Z, 8, 3)).Append(' ')
                      .Append(Az(r.Azimuth, t, 3, 8)).Append(' ').Append(N(r.Radius, 8, 3)).Append(' ').Append(r.Code).Append(Eol);
                    continue;
                }
                sb.Append(N(r.Pk, 10, 3)).Append(' ').Append(N(r.Offset, 8, 3)).Append(' ').Append(N(r.X, 11, 3)).Append(' ').Append(N(r.Y, 11, 3)).Append(' ').Append(N(r.Z, 8, 3));
                if (t.Kind == StakeTableKind.SegmentPlatform)
                {
                    // PK RET X Y Zrasante pendiente Zterreno código (sin la cota roja, como el programa de referencia)
                    sb.Append(' ').Append(N(r.Slope, 8, 4)).Append(' ').Append(N(r.GroundZ, 8, 3)).Append(' ').Append(r.Code).Append(Eol);
                    continue;
                }
                if (t.Kind == StakeTableKind.SegmentLines && r.Reading == null) sb.Append(' ').Append(N(0, 8, 4)).Append(' ').Append(N(0, 8, 3));
                if (r.Reading != null)
                {
                    sb.Append(' ').Append(Az(r.Reading.Az1, t, 4, 8)).Append(' ').Append(N(r.Reading.Dist1, 8, 3));
                    if (t.Frame.HasSecond) sb.Append(' ').Append(Az(r.Reading.Az2, t, 4, 8)).Append(' ').Append(N(r.Reading.Dist2, 8, 3));
                }
                sb.Append(' ').Append(r.Code).Append(Eol);
            }
            return sb.ToString();
        }

        /// <summary>Fichero de puntos `.PUN` (renumerado desde 1): <c>n  X Y Z nombre,código</c> con el código de la fila (Código = «nombre,código» en puntos).</summary>
        public static string Pun(StakeTable t)
        {
            if (t == null) throw new ArgumentNullException("t");
            var sb = new StringBuilder();
            int n = 1;
            foreach (var r in t.Rows)
            {
                string code = t.Kind == StakeTableKind.PointsOnAxis ? r.Name : t.Kind == StakeTableKind.AxisPoints ? "" : r.Code;
                sb.Append(n++.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(N(r.X, 11, 3)).Append(' ').Append(N(r.Y, 11, 3)).Append(' ').Append(N(r.Z, 8, 3));
                if (code.Length > 0) sb.Append(' ').Append(code);
                sb.Append(Eol);
            }
            return sb.ToString();
        }

        static string Sym(StakeTable t) { return "(" + Staking.UnitSymbol(t.Unit) + ")"; }

        /// <summary>Encabezados de columna de la ventana y el CSV.</summary>
        public static List<string> Headers(StakeTable t)
        {
            var h = new List<string>();
            bool axis = t.Kind != StakeTableKind.Points;
            if (axis) { h.Add("P.K."); h.Add("RET"); }
            h.Add("Coord. X"); h.Add("Coord. Y");
            if (t.Kind == StakeTableKind.SegmentPlatform) { h.Add("Z.Rasante"); h.Add("Z.Terreno"); h.Add("Cota Roja"); h.Add("Pendiente"); h.Add("Código"); return h; }
            h.Add("Coord. Z");
            if (t.Kind == StakeTableKind.PkOffset) { h.Add("Azimut " + Sym(t)); h.Add("Radio"); }
            else if (t.HasFrame)
            {
                if (!t.Frame.HasSecond) { h.Add("Azimut " + Sym(t)); h.Add("Distancia"); }
                else
                {
                    string a = t.Frame.Method == StakeMethod.ZeroReciprocal ? "C.H " : "Az ";
                    h.Add(a + "1 " + Sym(t)); h.Add("Dist. 1"); h.Add(a + "2 " + Sym(t)); h.Add("Dist. 2");
                }
            }
            h.Add("Código");
            return h;
        }

        /// <summary>Líneas que describen las bases del listado (estación, referencia, azimut y distancia entre ellas y, en cero recíproco, C.H).</summary>
        public static List<string> FrameLines(StakeTable t)
        {
            var l = new List<string>();
            var f = t.Frame;
            if (f == null) return l;
            var inv = CultureInfo.InvariantCulture;
            l.Add("Estación " + f.Station.Name + " (" + f.Station.X.ToString("0.000", inv) + ", " + f.Station.Y.ToString("0.000", inv) + ")");
            if (f.Reference != null)
            {
                string s = "Referencia " + f.Reference.Name + " (" + f.Reference.X.ToString("0.000", inv) + ", " + f.Reference.Y.ToString("0.000", inv) + ")";
                if (!double.IsNaN(f.HeaderAzimuth)) s += ", azimut " + Staking.Convert(f.HeaderAzimuth, t.Unit).ToString("0.0000", inv) + " " + Staking.UnitSymbol(t.Unit) + ", distancia " + f.HeaderDistance.ToString("0.000", inv);
                l.Add(s);
                if (f.Method == StakeMethod.ZeroReciprocal && !double.IsNaN(f.ZeroReading)) l.Add("C.H " + Staking.Convert(f.ZeroReading, t.Unit).ToString("0.0000", inv) + " " + Staking.UnitSymbol(t.Unit));
            }
            return l;
        }

        /// <summary>Tabla para la ventana y las rutinas comunes de listados.</summary>
        public static ListingTable Table(StakeTable t)
        {
            if (t == null) throw new ArgumentNullException("t");
            string title = "LISTADO DE REPLANTEO";
            var fl = FrameLines(t);
            if (fl.Count > 0) title += " — " + string.Join("; ", fl);
            var tab = new ListingTable(title);
            var h = Headers(t);
            for (int i = 0; i < h.Count; i++)
            {
                bool last = i == h.Count - 1;
                int dec = last ? -1 : (h[i].StartsWith("Az", StringComparison.Ordinal) || h[i].StartsWith("C.H", StringComparison.Ordinal) ? 4 : 3);
                tab.Columns.Add(new ListingColumn(h[i], last ? ListingAlign.Left : ListingAlign.Right, dec));
            }
            foreach (var r in t.Rows)
            {
                var v = new List<object>();
                if (t.Kind != StakeTableKind.Points) { v.Add(r.Pk); v.Add(r.Offset); }
                v.Add(r.X); v.Add(r.Y); v.Add(double.IsNaN(r.Z) ? 0.0 : r.Z);
                if (t.Kind == StakeTableKind.SegmentPlatform)
                {
                    bool g = !double.IsNaN(r.GroundZ) && !double.IsNaN(r.Z);
                    v.Add(g ? (object)r.GroundZ : ""); v.Add(g ? (object)(r.Z - r.GroundZ) : ""); v.Add(r.Slope);
                }
                if (t.Kind == StakeTableKind.PkOffset) { v.Add(Staking.Convert(r.Azimuth, t.Unit)); v.Add(r.Radius); }
                else if (r.Reading != null)
                {
                    v.Add(Staking.Convert(r.Reading.Az1, t.Unit)); v.Add(r.Reading.Dist1);
                    if (t.Frame.HasSecond) { v.Add(Staking.Convert(r.Reading.Az2, t.Unit)); v.Add(r.Reading.Dist2); }
                }
                v.Add(r.Code);
                tab.AddRow(v.ToArray());
            }
            return tab;
        }

        /// <summary>CSV con «;», las líneas de las bases al principio, la cabecera y una fila por punto.</summary>
        public static string Csv(StakeTable t)
        {
            if (t == null) throw new ArgumentNullException("t");
            var tab = Table(t);
            var sb = new StringBuilder();
            foreach (string l in FrameLines(t)) sb.Append(l.Replace(';', ',')).Append(Eol);
            var cols = new List<string>();
            foreach (var c in tab.Columns) cols.Add(c.Header);
            sb.Append(string.Join(";", cols)).Append(Eol);
            foreach (var row in tab.Format(false)) sb.Append(string.Join(";", row)).Append(Eol);
            return sb.ToString();
        }
    }
}
