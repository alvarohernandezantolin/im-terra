using System;
using System.Collections.Generic;
using System.Text;
using static IMTerra.Core.AxisConvertUtil;

namespace IMTerra.Core
{
    /// <summary>
    /// Clip PLT (<c>.asc</c>; spec 062c, §80.2, oráculo <c>c02</c>): <c>*PLT1</c>, el nombre y una fila por nodo «PK, X, Y, acimut, R, A» en la que el
    /// radio y la A son los del elemento que <b>acaba</b> en ese nodo (en la primera fila, 0 y 0), con el signo del cero del .EJE: una clotoide que
    /// acaba en recta escribe «-0.000000» si el nodo lo dice así (P-2; Paso 0 bis). Anchos %15.6f, %13.6f, %13.6f, %11.6f, %12.6f y %12.6f.
    /// </summary>
    public static class ClipPltAxis
    {
        public static string ToText(EjeDocument doc, string name)
        {
            var sb = new StringBuilder();
            sb.Append("*PLT1\r\n").Append(name).Append("\r\n");
            var n = doc.Elements;
            for (int i = 0; i < n.Count; i++)
            {
                double r = 0, a = 0;
                if (i > 0)
                {
                    r = n[i - 1].Radius; a = n[i - 1].ClothoidParameter;
                }
                sb.Append(F(n[i].Pk, 6, 15)).Append(", ").Append(F(n[i].X, 6, 13)).Append(", ").Append(F(n[i].Y, 6, 13)).Append(", ")
                  .Append(F(n[i].Azimuth, 6, 11)).Append(", ").Append(F(r, 6, 12)).Append(", ").Append(F(a, 6, 12)).Append("\r\n");
            }
            return sb.ToString();
        }

        public static EjeDocument Parse(string text, string fileName)
        {
            var lines = Lines(text, fileName);
            if (!lines[0].Value.TrimStart().StartsWith("*PLT", StringComparison.OrdinalIgnoreCase))
                throw new RoadFormatException(fileName, lines[0].Key, "no es un fichero Clip PLT (falta la cabecera *PLT1)");
            var doc = new EjeDocument { FileName = fileName };
            var ra = new List<double[]>();
            for (int k = 2; k < lines.Count; k++)
            {
                int ln = lines[k].Key;
                var t = lines[k].Value.Split(',');
                if (t.Length != 6) throw new RoadFormatException(fileName, ln, "fila de Clip PLT con " + t.Length + " campos en lugar de 6");
                doc.Elements.Add(new EjeElement { Pk = Num(t[0], fileName, ln, "PK"), X = Num(t[1], fileName, ln, "X"), Y = Num(t[2], fileName, ln, "Y"), Azimuth = Num(t[3], fileName, ln, "acimut"), Line = ln });
                ra.Add(new[] { Num(t[4], fileName, ln, "radio"), Num(t[5], fileName, ln, "parámetro") });
            }
            // el radio y la A de cada fila son del elemento que acaba en ella: van al nodo anterior
            for (int i = 0; i + 1 < doc.Elements.Count; i++) { doc.Elements[i].Radius = ra[i + 1][0]; doc.Elements[i].ClothoidParameter = ra[i + 1][1]; }
            return doc;
        }
    }

    /// <summary>
    /// Ferrovial (<c>.ODB</c>, CSV; spec 062c, §80.2, oráculo <c>c06</c>): una fila por nodo «PK,X,Y,acimut,R inicial,A,R final,tipo» del elemento que
    /// empieza en él (<c>circ</c>, <c>clot</c>, <c>rect</c>); el último nodo, <c>0,0,0,rect</c>. 4 decimales y el acimut con 5.
    /// </summary>
    public static class FerrovialAxis
    {
        public static string ToText(EjeDocument doc)
        {
            var sb = new StringBuilder();
            foreach (var s in Segments(doc))
            {
                var e = s.Element; var n = s.Start;
                sb.Append(F(n.Pk, 4)).Append(',').Append(F(n.X, 4)).Append(',').Append(F(n.Y, 4)).Append(',').Append(F(n.Azimuth, 5)).Append(',');
                if (e.Kind == AxisKind.Line) sb.Append("0,0,0,rect");
                else if (e.Kind == AxisKind.Arc) sb.Append(F(e.Radius, 4)).Append(",0,").Append(F(e.Radius, 4)).Append(",circ");
                else
                {
                    double r0, r1; EndRadii(e, out r0, out r1);
                    sb.Append(F(r0, 4)).Append(',').Append(F(e.ClothoidA, 4)).Append(',').Append(F(r1, 4)).Append(",clot");
                }
                sb.Append("\r\n");
            }
            var last = doc.Elements[doc.Elements.Count - 1];
            sb.Append(F(last.Pk, 4)).Append(',').Append(F(last.X, 4)).Append(',').Append(F(last.Y, 4)).Append(',').Append(F(last.Azimuth, 5)).Append(",0,0,0,rect\r\n");
            return sb.ToString();
        }

        public static EjeDocument Parse(string text, string fileName)
        {
            var doc = new EjeDocument { FileName = fileName };
            foreach (var l in Lines(text, fileName))
            {
                int ln = l.Key;
                var t = l.Value.Split(',');
                if (t.Length != 8) throw new RoadFormatException(fileName, ln, "fila de Ferrovial con " + t.Length + " campos en lugar de 8");
                var node = new EjeElement { Pk = Num(t[0], fileName, ln, "PK"), X = Num(t[1], fileName, ln, "X"), Y = Num(t[2], fileName, ln, "Y"), Azimuth = Num(t[3], fileName, ln, "acimut"), Line = ln };
                string type = t[7].Trim().ToLowerInvariant();
                if (type == "circ") node.Radius = Num(t[6], fileName, ln, "radio final");
                else if (type == "clot") { node.ClothoidParameter = Num(t[5], fileName, ln, "parámetro"); node.Radius = Num(t[6], fileName, ln, "radio final"); }
                else if (type != "rect") throw new RoadFormatException(fileName, ln, "tipo de elemento desconocido: «" + t[7].Trim() + "» (circ, clot o rect)");
                doc.Elements.Add(node);
            }
            return doc;
        }
    }

    /// <summary>
    /// Inroads (<c>.asc</c>; spec 062c, §80.2, oráculo <c>c03</c>): cabecera <c>*Alineación:&lt;fichero&gt;</c>, <c>*</c> y <c>{ TYPE STATION …</c>, y una fila
    /// por nodo LIN/SPI/CIR con la estación «0+000.000», el radio de la curva, X, Y, la dirección (gon) y la longitud de la clotoide. D-4: una curva en el
    /// PK inicial se escribe CIR (el programa de referencia la escribe LIN) y, al leer, la A de la clotoide se calcula con su longitud y los radios contiguos (el programa de referencia pone la
    /// longitud en lugar de la A).
    /// </summary>
    public static class InroadsAxis
    {
        public static string ToText(EjeDocument doc, string path)
        {
            var sb = new StringBuilder();
            sb.Append("*Alineación:").Append(path).Append("\r\n*\r\n{ TYPE STATION RADIUS X_CRD Y_CRD DIRECTION SPI_LENGTH\r\n");
            foreach (var s in Segments(doc))
            {
                var e = s.Element;
                string type = e.Kind == AxisKind.Line ? "LIN" : e.Kind == AxisKind.Arc ? "CIR" : "SPI";
                Row(sb, type, s.Start, e.Kind == AxisKind.Arc ? e.Radius : 0, e.Kind == AxisKind.Clothoid ? s.Length : 0);
            }
            Row(sb, "LIN", doc.Elements[doc.Elements.Count - 1], 0, 0);
            return sb.ToString();
        }

        static void Row(StringBuilder sb, string type, EjeElement n, double radius, double spiral)
        {
            sb.Append(type).Append(Station(n.Pk).PadLeft(16)).Append(F(radius, 3, 16)).Append(F(n.X, 4, 16)).Append(F(n.Y, 4, 16)).Append(F(n.Azimuth, 4, 16)).Append(F(spiral, 3, 16)).Append("\r\n");
        }

        /// <summary>Estación «km+mmm.mmm».</summary>
        public static string Station(double pk)
        {
            string sign = pk < 0 ? "-" : "";
            double r = Math.Round(Math.Abs(pk) * 1000) / 1000;
            long km = (long)Math.Floor(r / 1000 + 1e-12);
            double m = r - km * 1000;
            if (m < 0) m = 0;
            return sign + km.ToString(Inv) + "+" + F(m, 3).PadLeft(7, '0');
        }

        static double ParseStation(string s, string file, int ln)
        {
            int p = s.IndexOf('+');
            if (p < 0) return Num(s, file, ln, "estación");
            bool neg = s.TrimStart().StartsWith("-");
            double km = Math.Abs(Num(s.Substring(0, p), file, ln, "estación (km)")), m = Num(s.Substring(p + 1), file, ln, "estación (m)");
            return (neg ? -1 : 1) * (km * 1000 + m);
        }

        sealed class Row_ { public string Type; public double Pk, R, X, Y, Az, L; public int Line; }

        public static EjeDocument Parse(string text, string fileName)
        {
            var rows = new List<Row_>();
            foreach (var l in Lines(text, fileName))
            {
                string s = l.Value.Trim();
                if (s.StartsWith("*") || s.StartsWith("{")) continue;
                var t = s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (t.Length != 7) throw new RoadFormatException(fileName, l.Key, "fila de Inroads con " + t.Length + " campos en lugar de 7");
                string type = t[0].ToUpperInvariant();
                if (type != "LIN" && type != "CIR" && type != "SPI") throw new RoadFormatException(fileName, l.Key, "tipo de elemento desconocido: «" + t[0] + "» (LIN, CIR o SPI)");
                rows.Add(new Row_ { Type = type, Pk = ParseStation(t[1], fileName, l.Key), R = Num(t[2], fileName, l.Key, "radio"), X = Num(t[3], fileName, l.Key, "X"), Y = Num(t[4], fileName, l.Key, "Y"), Az = Num(t[5], fileName, l.Key, "dirección"), L = Num(t[6], fileName, l.Key, "longitud de clotoide"), Line = l.Key });
            }
            if (rows.Count == 0) throw new RoadFormatException(fileName, 0, "el fichero no tiene filas de eje");
            var doc = new EjeDocument { FileName = fileName };
            double endR = 0; // radio con signo al final del elemento anterior
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var node = new EjeElement { Pk = r.Pk, X = r.X, Y = r.Y, Azimuth = r.Az, Line = r.Line };
                if (i + 1 < rows.Count)
                {
                    if (r.Type == "CIR")
                    {
                        if (r.R == 0) throw new RoadFormatException(fileName, r.Line, "curva de radio 0");
                        node.Radius = r.R; endR = r.R;
                    }
                    else if (r.Type == "SPI")
                    {
                        double len = r.L > 0 ? r.L : rows[i + 1].Pk - r.Pk;
                        var next = rows[i + 1]; double r1;
                        if (i + 2 == rows.Count) r1 = 0; // el eje acaba en la clotoide: a recta
                        else if (next.Type == "CIR") r1 = next.R;
                        else if (next.Type == "LIN") r1 = 0;
                        else
                        {
                            // clotoide seguida de clotoide: la curvatura final sale del giro, Δθ = L·(k0 + k1)/2
                            double dth = AxisMath.GonToRad(AxisMath.DiffGon(next.Az, r.Az));
                            double k0 = endR == 0 ? 0 : 1 / endR, k1 = 2 * dth / len - k0;
                            r1 = Math.Abs(k1) < 1e-9 ? 0 : 1 / k1;
                        }
                        node.ClothoidParameter = ClothoidA(len, endR, r1);
                        node.Radius = r1; endR = r1;
                    }
                    else endR = 0;
                }
                doc.Elements.Add(node);
            }
            return doc;
        }
    }

    /// <summary>
    /// Topograph (<c>.TGH</c>; spec 062c, §80.2, oráculo <c>c04</c>): una fila por elemento «TIPO código PK X Y acimut longitud radio 0 A» y la última
    /// <c>LIN 0</c> en el final. Códigos: 1 recta, 3 curva a derechas, 6 a izquierdas, 4 clotoide de salida a derechas, 5 de entrada a izquierdas, 7 de
    /// salida a izquierdas y 2 de entrada a derechas (visto en el Paso 0 bis con N4). En una clotoide, el radio es el de su extremo más curvo.
    /// D-4: una curva en el PK inicial se escribe ARC (el programa de referencia la escribe LIN y pierde la clotoide siguiente).
    /// </summary>
    public static class TopographAxis
    {
        public static string ToText(EjeDocument doc)
        {
            var sb = new StringBuilder();
            foreach (var s in Segments(doc))
            {
                var e = s.Element; var n = s.Start;
                if (e.Kind == AxisKind.Line) Row(sb, "LIN", 1, n, s.Length, 0, 0);
                else if (e.Kind == AxisKind.Arc) Row(sb, "ARC", e.Radius > 0 ? 3 : 6, n, s.Length, e.Radius, 0);
                else Row(sb, "ESP", e.Entering ? (e.Radius > 0 ? 2 : 5) : (e.Radius > 0 ? 4 : 7), n, s.Length, e.Radius, e.ClothoidA);
            }
            Row(sb, "LIN", 0, doc.Elements[doc.Elements.Count - 1], 0, 0, 0);
            return sb.ToString();
        }

        static void Row(StringBuilder sb, string type, int code, EjeElement n, double len, double r, double a)
        {
            sb.Append(type).Append(code.ToString(Inv).PadLeft(3)).Append(F(n.Pk, 3, 16)).Append(F(n.X, 3, 16)).Append(F(n.Y, 3, 16)).Append(F(n.Azimuth, 4, 16))
              .Append(F(len, 3, 16)).Append(F(r, 3, 16)).Append(F(0, 3, 16)).Append(F(a, 3, 16)).Append("\r\n");
        }

        public static EjeDocument Parse(string text, string fileName)
        {
            var doc = new EjeDocument { FileName = fileName };
            bool ended = false;
            foreach (var l in Lines(text, fileName))
            {
                int ln = l.Key;
                if (ended) throw new RoadFormatException(fileName, ln, "fila tras el final del eje (LIN 0)");
                var t = l.Value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (t.Length != 10) throw new RoadFormatException(fileName, ln, "fila de Topograph con " + t.Length + " campos en lugar de 10");
                string type = t[0].ToUpperInvariant();
                int code; if (!int.TryParse(t[1], out code)) throw new RoadFormatException(fileName, ln, "código no numérico: «" + t[1] + "»");
                var node = new EjeElement { Pk = Num(t[2], fileName, ln, "PK"), X = Num(t[3], fileName, ln, "X"), Y = Num(t[4], fileName, ln, "Y"), Azimuth = Num(t[5], fileName, ln, "acimut"), Line = ln };
                double len = Num(t[6], fileName, ln, "longitud"), r = Num(t[7], fileName, ln, "radio"), a = Num(t[9], fileName, ln, "parámetro");
                if (code == 0) ended = true;
                else if (type == "LIN" && code == 1) { }
                else if (type == "ARC" && (code == 3 || code == 6)) node.Radius = r;
                else if (type == "ESP" && (code == 2 || code == 4 || code == 5 || code == 7))
                {
                    node.ClothoidParameter = a;
                    if (code == 2 || code == 5) node.Radius = r;
                    else
                    {
                        // de salida: acaba en recta si L = A²/R (con los decimales del fichero); si no, entre dos radios
                        double plain = r == 0 ? 0 : a * a / Math.Abs(r);
                        node.Radius = Math.Abs(len - plain) <= 0.005 + 1e-4 * len ? 0 : AxisElement.Radius2From(r, len, a);
                    }
                }
                else throw new RoadFormatException(fileName, ln, "tipo y código desconocidos: " + t[0] + " " + t[1]);
                doc.Elements.Add(node);
            }
            return doc;
        }
    }

    /// <summary>
    /// Tritón/FastSurvey/SurvCE (<c>.CL</c>; spec 062c, §80.2, oráculo <c>c05</c>, P-1): filas «0,PK,tipo,Y,X[,…]»: <c>PC</c> al inicio de cada curva, <c>R</c>
    /// con su centro y su ángulo central en grados empaquetados D.MMSS (+ a izquierdas), <c>PT</c> al final de la curva, <c>L</c> al final de cada recta,
    /// <c>SP</c> al final de cada clotoide con su radio final (|R|; si acaba en recta, el 0 del nodo con su signo), la dirección al inicio en radianes (ángulo matemático) y
    /// el sentido (1 a izquierdas, -1 a derechas), y <c>0,0,L,0,0</c> de cierre. Un eje que empieza en recta o en clotoide escribe antes una fila <c>L</c>
    /// con el punto inicial (visto en el Paso 0 bis con Solera y N4).
    /// </summary>
    public static class TritonAxis
    {
        public static string ToText(EjeDocument doc)
        {
            var sb = new StringBuilder();
            var segs = Segments(doc);
            if (segs[0].Element.Kind != AxisKind.Arc) Row(sb, segs[0].Start.Pk, "L", segs[0].Start.X, segs[0].Start.Y, null);
            foreach (var s in segs)
            {
                var e = s.Element; var n0 = s.Start; var n1 = s.End;
                if (e.Kind == AxisKind.Line) Row(sb, n1.Pk, "L", n1.X, n1.Y, null);
                else if (e.Kind == AxisKind.Arc)
                {
                    double cx, cy; e.Center(out cx, out cy);
                    double deg = s.Length / Math.Abs(e.Radius) * 180 / Math.PI;
                    Row(sb, n0.Pk, "PC", n0.X, n0.Y, null);
                    sb.Append("0,").Append(F(-Math.Sign(e.Radius) * Dms(deg), 16)).Append(",R,").Append(F(cy, 6)).Append(',').Append(F(cx, 6)).Append("\r\n");
                    Row(sb, n1.Pk, "PT", n1.X, n1.Y, null);
                }
                else
                {
                    double r0, r1; EndRadii(e, out r0, out r1);
                    string extra = (r1 == 0 ? F(n0.Radius, 5) : F(Math.Abs(r1), 5)) + "," + F(AzimuthToMathRad(n0.Azimuth), 8) + "," + (e.Radius < 0 ? "1.0" : "-1.0");
                    Row(sb, n1.Pk, "SP", n1.X, n1.Y, extra);
                }
            }
            sb.Append("0,0,L,0,0\r\n");
            return sb.ToString();
        }

        static void Row(StringBuilder sb, double pk, string type, double x, double y, string extra)
        {
            sb.Append("0,").Append(F(pk, 4)).Append(',').Append(type).Append(',').Append(F(y, 6)).Append(',').Append(F(x, 6));
            if (extra != null) sb.Append(',').Append(extra);
            sb.Append("\r\n");
        }

        /// <summary>Grados decimales a D.MMSSsss (grados, minutos y segundos empaquetados).</summary>
        public static double Dms(double deg)
        {
            double a = Math.Abs(deg);
            double d = Math.Floor(a), mf = (a - d) * 60, m = Math.Floor(mf), sec = (mf - m) * 60;
            if (sec >= 60 - 1e-9) { sec = 0; m += 1; }
            if (m >= 60) { m = 0; d += 1; }
            return Math.Sign(deg) * (d + m / 100 + sec / 10000);
        }

        public static EjeDocument Parse(string text, string fileName)
        {
            var doc = new EjeDocument { FileName = fileName };
            bool started = false, inArc = false;
            double pk = 0, x = 0, y = 0, endR = 0, az = double.NaN, arcPk = 0, arcX = 0, arcY = 0, cx = 0, cy = 0, side = 0; bool hasCenter = false;
            int arcLine = 0;
            foreach (var l in Lines(text, fileName))
            {
                int ln = l.Key;
                var t = l.Value.Split(',');
                if (t.Length < 5) throw new RoadFormatException(fileName, ln, "fila de Tritón con " + t.Length + " campos (al menos 5)");
                string type = t[2].Trim().ToUpperInvariant();
                double v = Num(t[1], fileName, ln, "PK"), py = Num(t[3], fileName, ln, "Y"), px = Num(t[4], fileName, ln, "X");
                if (type == "L" && v == 0 && py == 0 && px == 0 && started) break; // cierre
                if (!started)
                {
                    started = true; pk = v; x = px; y = py;
                    if (type == "L" || type == "PT") continue;
                }
                if (type == "PC")
                {
                    if (inArc) throw new RoadFormatException(fileName, ln, "PC sin el PT de la curva anterior");
                    if (Dist(px, py, x, y) > 0.002) throw new RoadFormatException(fileName, ln, "el PC no coincide con el final del elemento anterior");
                    inArc = true; hasCenter = false; arcPk = v; arcX = px; arcY = py; arcLine = ln;
                }
                else if (type == "R")
                {
                    if (!inArc) throw new RoadFormatException(fileName, ln, "R fuera de una curva");
                    cx = px; cy = py; hasCenter = true; side = v > 0 ? -1 : 1;
                }
                else if (type == "PT")
                {
                    if (!inArc || !hasCenter) throw new RoadFormatException(fileName, ln, "PT sin PC y R");
                    double len = v - arcPk;
                    double r = (Dist(cx, cy, arcX, arcY) + Dist(cx, cy, px, py)) / 2;
                    double chordAz = AxisMath.AzimuthGon(px - arcX, py - arcY), half = AxisMath.RadToGon(len / (2 * r));
                    doc.Elements.Add(new EjeElement { Pk = arcPk, X = arcX, Y = arcY, Azimuth = AxisMath.NormGon(chordAz - side * half), Radius = side * r, Line = arcLine });
                    az = AxisMath.NormGon(chordAz + side * half); endR = side * r;
                    pk = v; x = px; y = py; inArc = false;
                }
                else if (type == "L")
                {
                    if (inArc) throw new RoadFormatException(fileName, ln, "L dentro de una curva");
                    if (v - pk > 1e-9)
                    {
                        double a = AxisMath.AzimuthGon(px - x, py - y);
                        doc.Elements.Add(new EjeElement { Pk = pk, X = x, Y = y, Azimuth = a, Line = ln });
                        az = a; endR = 0;
                    }
                    pk = v; x = px; y = py;
                }
                else if (type == "SP")
                {
                    if (inArc) throw new RoadFormatException(fileName, ln, "SP dentro de una curva");
                    if (t.Length < 8) throw new RoadFormatException(fileName, ln, "fila SP sin radio, dirección y sentido");
                    double len = v - pk;
                    double r1abs = Math.Abs(Num(t[5], fileName, ln, "radio")), dir = Num(t[6], fileName, ln, "dirección"), sense = Num(t[7], fileName, ln, "sentido");
                    double s = sense > 0 ? -1 : 1;
                    double r1 = r1abs == 0 ? 0 : s * r1abs;
                    double a0 = MathRadToAzimuth(dir);
                    double k0 = endR == 0 ? 0 : Math.Abs(1 / endR), k1 = r1 == 0 ? 0 : Math.Abs(1 / r1);
                    doc.Elements.Add(new EjeElement { Pk = pk, X = x, Y = y, Azimuth = a0, ClothoidParameter = ClothoidA(len, endR, r1), Radius = r1, Line = ln });
                    az = AxisMath.NormGon(a0 + s * AxisMath.RadToGon(len * (k0 + k1) / 2)); endR = r1;
                    pk = v; x = px; y = py;
                }
                else throw new RoadFormatException(fileName, ln, "tipo de fila desconocido: «" + t[2].Trim() + "» (PC, R, PT, L o SP)");
            }
            if (inArc) throw new RoadFormatException(fileName, arcLine, "curva sin PT");
            if (doc.Elements.Count == 0) throw new RoadFormatException(fileName, 0, "el fichero no contiene ningún tramo de eje");
            doc.Elements.Add(EndNode(pk, x, y, az));
            return doc;
        }
    }
}
