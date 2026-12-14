using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using static IMTerra.Core.AxisConvertUtil;

namespace IMTerra.Core
{
    /// <summary>
    /// Eje en LandXML 1.0 (spec 062c, RF-2 y RF-3; §80.2, oráculo <c>c01</c>). Escribe como <i>Convertir Ejes</i> de el programa de referencia (Y antes que X,
    /// direcciones = azimut en gon, <c>Line</c>/<c>Curve</c>/<c>Spiral</c>), salvo <c>Application</c>, que es IM-Terra (P-4). Lee también los de otros
    /// programas: <c>Alignment</c> dentro o fuera de <c>Alignments</c>, y los azimuts se calculan con la geometría y no con <c>dir</c>, que cada programa
    /// refiere a su manera (el editor de el programa de referencia, <c>e02</c>, usa otro origen).
    /// </summary>
    public static class LandXmlAxis
    {
        const string Ns = "http://www.landxml.org/schema/LandXML-1.0";

        // ------------------------------------------------------------------ escritura

        public static string ToText(EjeDocument doc, string name, DateTime now)
        {
            var segs = Segments(doc);
            var first = doc.Elements[0]; var last = doc.Elements[doc.Elements.Count - 1];
            var v = typeof(LandXmlAxis).Assembly.GetName().Version;
            var sb = new StringBuilder();
            Action<int, string> L = (tabs, s) => sb.Append('\t', tabs).Append(s).Append("\r\n");
            L(0, "<?xml version=\"1.0\"?>");
            L(0, "<LandXML xmlns=\"" + Ns + "\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:schemaLocation=\"" + Ns + " " + Ns + "/LandXML-1.0.xsd\" version=\"1.0\" date=\""
                + now.ToString("yyyy-MM-dd", Inv) + "\" time=\"" + now.ToString("HH:mm:ss", Inv) + "\">");
            L(1, "<Project name=\"Proyecto\"/>");
            L(1, "<Units>");
            L(2, "<Metric areaUnit=\"squareMeter\" linearUnit=\"meter\" volumeUnit=\"cubicMeter\" temperatureUnit=\"celsius\" pressureUnit=\"mmHG\" angularUnit=\"grads\" directionUnit=\"grads\"/>");
            L(1, "</Units>");
            L(1, "<Application name=\"IM-Terra\" version=\"" + v.Major + "." + v.Minor + "." + Math.Max(0, v.Build) + "\" manufacturer=\"INGEMISUR SL e IMGA SLP\"/>");
            L(1, "<Alignments>");
            L(2, "<Alignment name=\"" + Esc(name) + "\" staStart=\"" + F(first.Pk, 3) + "\" length=\"" + F(last.Pk - first.Pk, 3) + "\">");
            L(3, "<CoordGeom>");
            foreach (var s in segs)
            {
                var e = s.Element; var n0 = s.Start; var n1 = s.End;
                if (e.Kind == AxisKind.Line)
                {
                    L(4, "<Line staStart=\"" + F(n0.Pk, 6) + "\" length=\"" + F(s.Length, 6) + "\" dir=\"" + F(n0.Azimuth, 8) + "\">");
                    L(5, "<Start>" + P(n0.X, n0.Y) + "</Start>");
                    L(5, "<End>" + P(n1.X, n1.Y) + "</End>");
                    L(4, "</Line>");
                }
                else if (e.Kind == AxisKind.Arc)
                {
                    double cx, cy; e.Center(out cx, out cy);
                    L(4, "<Curve rot=\"" + Rot(e.Radius) + "\" radius=\"" + F(Math.Abs(e.Radius), 6) + "\" staStart=\"" + F(n0.Pk, 6) + "\" length=\"" + F(s.Length, 6)
                        + "\" crvType=\"arc\" chord=\"" + F(Dist(n0.X, n0.Y, n1.X, n1.Y), 8) + "\" dirStart=\"" + F(n0.Azimuth, 8) + "\" dirEnd=\"" + F(n1.Azimuth, 8) + "\">");
                    L(5, "<Start>" + P(n0.X, n0.Y) + "</Start>");
                    L(5, "<Center>" + P(cx, cy) + "</Center>");
                    L(5, "<End>" + P(n1.X, n1.Y) + "</End>");
                    L(4, "</Curve>");
                }
                else
                {
                    double r0, r1; EndRadii(e, out r0, out r1);
                    double px, py;
                    if (!Intersect(n0.X, n0.Y, n0.Azimuth, n1.X, n1.Y, n1.Azimuth, out px, out py)) { px = (n0.X + n1.X) / 2; py = (n0.Y + n1.Y) / 2; }
                    double t0 = Dist(n0.X, n0.Y, px, py), t1 = Dist(n1.X, n1.Y, px, py);
                    bool startFlatter = Math.Abs(K(r0)) < Math.Abs(K(r1));
                    if (!e.IsBetweenRadii)
                    {
                        // tangentes larga y corta de la clotoide exacta (como el programa de referencia): X − Y/tg τ y Y/sen τ
                        double lx, ly; ClothoidMath.Local(e.ClothoidA, s.Length, out lx, out ly);
                        double tau = ClothoidMath.Theta(e.ClothoidA, s.Length);
                        double tl = lx - ly / Math.Tan(tau), ts = ly / Math.Sin(tau);
                        if (startFlatter) { t0 = tl; t1 = ts; } else { t0 = ts; t1 = tl; }
                    }
                    L(4, "<Spiral staStart=\"" + F(n0.Pk, 6) + "\" radiusStart=\"" + Rad(r0) + "\" radiusEnd=\"" + Rad(r1) + "\" rot=\"" + Rot(e.Radius) + "\" spiType=\"clothoid\" length=\""
                        + F(s.Length, 6) + "\" tanLong=\"" + F(startFlatter ? t0 : t1, 8) + "\" tanShort=\"" + F(startFlatter ? t1 : t0, 8) + "\">");
                    L(5, "<Start>" + P(n0.X, n0.Y) + "</Start>");
                    L(5, "<PI>" + P(px, py) + "</PI>");
                    L(5, "<End>" + P(n1.X, n1.Y) + "</End>");
                    L(4, "</Spiral>");
                }
            }
            L(3, "</CoordGeom>");
            L(2, "</Alignment>");
            L(1, "</Alignments>");
            L(0, "</LandXML>");
            return sb.ToString();
        }

        static double K(double r) { return r == 0 ? 0 : 1 / r; }
        static string Rot(double signedRadius) { return signedRadius < 0 ? "ccw" : "cw"; }
        static string Rad(double r) { return r == 0 ? "INF" : F(Math.Abs(r), 6); }
        static string P(double x, double y) { return F(y, 6) + " " + F(x, 6); }
        static string Esc(string s) { return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;"); }

        // ------------------------------------------------------------------ lectura

        public static List<string> AlignmentNames(string path)
        {
            return Alignments(Load(path, null), path).Select(a => (string)a.Attribute("name") ?? "").ToList();
        }

        public static EjeDocument Read(string path, int index) { return FromXml(Load(path, null), path, index); }

        public static EjeDocument Parse(string text, string fileName, int index) { return FromXml(Load(fileName, text), fileName, index); }

        static XDocument Load(string path, string text)
        {
            try
            {
                if (text != null) return XDocument.Parse(text, LoadOptions.SetLineInfo);
                using (var st = File.OpenRead(path)) return XDocument.Load(st, LoadOptions.SetLineInfo);
            }
            catch (XmlException ex) { throw new RoadFormatException(path, ex.LineNumber, "el fichero no es un XML válido: " + ex.Message); }
        }

        static int LineOf(XObject x) { var li = (IXmlLineInfo)x; return li.HasLineInfo() ? li.LineNumber : 0; }

        static List<XElement> Alignments(XDocument x, string file)
        {
            foreach (var u in x.Descendants().Where(e => e.Name.LocalName == "Units"))
            {
                foreach (var m in u.Elements())
                {
                    string lin = (string)m.Attribute("linearUnit");
                    if (m.Name.LocalName == "Imperial" || (lin != null && lin != "meter"))
                        throw new RoadFormatException(file, LineOf(m), "el LandXML no está en metros (" + m.Name.LocalName + (lin != null ? ", " + lin : "") + "); solo se leen ejes en metros");
                }
            }
            var list = x.Descendants().Where(e => e.Name.LocalName == "Alignment").ToList();
            if (list.Count == 0) throw new RoadFormatException(file, 0, "el LandXML no contiene ninguna alineación (Alignment)");
            return list;
        }

        static EjeDocument FromXml(XDocument x, string file, int index)
        {
            var list = Alignments(x, file);
            if (index < 0 || index >= list.Count) throw new ArgumentOutOfRangeException("index", "el LandXML tiene " + list.Count + " alineaciones");
            var al = list[index];
            var geom = al.Elements().FirstOrDefault(e => e.Name.LocalName == "CoordGeom");
            if (geom == null) throw new RoadFormatException(file, LineOf(al), "la alineación no tiene geometría (CoordGeom)");
            var doc = new EjeDocument { FileName = file };
            double pk = Attr(al, "staStart", file, 0);
            double ex = 0, ey = 0, eaz = 0; bool any = false;
            foreach (var g in geom.Elements())
            {
                string kind = g.Name.LocalName; int ln = LineOf(g);
                if (kind != "Line" && kind != "Curve" && kind != "Spiral")
                    throw new RoadFormatException(file, ln, "elemento de geometría no soportado: " + kind + " (se leen Line, Curve y Spiral)");
                double x0, y0, x1, y1;
                Point(g, "Start", file, out x0, out y0); Point(g, "End", file, out x1, out y1);
                double st = Attr(g, "staStart", file, double.NaN);
                if (!double.IsNaN(st)) pk = st;
                var node = new EjeElement { Pk = pk, X = x0, Y = y0, Line = ln };
                double len, az1;
                if (kind == "Line")
                {
                    len = Attr(g, "length", file, Dist(x0, y0, x1, y1));
                    node.Azimuth = AxisMath.AzimuthGon(x1 - x0, y1 - y0); az1 = node.Azimuth;
                }
                else if (kind == "Curve")
                {
                    string rot = (string)g.Attribute("rot");
                    double cx, cy; bool hasC = TryPoint(g, "Center", file, out cx, out cy);
                    double r = Math.Abs(Attr(g, "radius", file, hasC ? Dist(cx, cy, x0, y0) : double.NaN));
                    if (double.IsNaN(r) || r <= 0) throw new RoadFormatException(file, ln, "curva sin radio");
                    double side;
                    if (rot == "cw") side = 1; else if (rot == "ccw") side = -1;
                    else if (hasC) side = (x1 - x0) * (cy - y0) - (y1 - y0) * (cx - x0) < 0 ? 1 : -1;
                    else throw new RoadFormatException(file, ln, "curva sin sentido (rot) ni centro");
                    len = Attr(g, "length", file, double.NaN);
                    if (double.IsNaN(len))
                    {
                        if (!hasC) throw new RoadFormatException(file, ln, "curva sin longitud ni centro");
                        double a0 = Math.Atan2(y0 - cy, x0 - cx), a1 = Math.Atan2(y1 - cy, x1 - cx);
                        double sweep = side > 0 ? a0 - a1 : a1 - a0; // a derechas el ángulo matemático decrece
                        while (sweep <= 0) sweep += 2 * Math.PI;
                        len = sweep * r;
                    }
                    // azimut de la cuerda ± medio ángulo: no depende del centro, que cada programa redondea distinto
                    double chordAz = AxisMath.AzimuthGon(x1 - x0, y1 - y0);
                    double half = AxisMath.RadToGon(len / (2 * r));
                    node.Azimuth = AxisMath.NormGon(chordAz - side * half);
                    az1 = AxisMath.NormGon(chordAz + side * half);
                    node.Radius = side * r;
                }
                else
                {
                    string type = (string)g.Attribute("spiType");
                    if (type != null && type != "clothoid") throw new RoadFormatException(file, ln, "espiral de tipo «" + type + "»: solo se leen clotoides (clothoid)");
                    len = Attr(g, "length", file, double.NaN);
                    if (double.IsNaN(len) || len <= 0) throw new RoadFormatException(file, ln, "espiral sin longitud");
                    string rot = (string)g.Attribute("rot");
                    if (rot != "cw" && rot != "ccw") throw new RoadFormatException(file, ln, "espiral sin sentido (rot)");
                    double side = rot == "cw" ? 1 : -1;
                    double r0 = SpiralRadius(g, "radiusStart", file) * side, r1 = SpiralRadius(g, "radiusEnd", file) * side;
                    if (r0 == 0 && r1 == 0) throw new RoadFormatException(file, ln, "espiral con los dos radios infinitos");
                    double px, py;
                    if (TryPoint(g, "PI", file, out px, out py))
                    {
                        node.Azimuth = AxisMath.AzimuthGon(px - x0, py - y0); az1 = AxisMath.AzimuthGon(x1 - px, y1 - py);
                    }
                    else
                    {
                        if (!any) throw new RoadFormatException(file, ln, "espiral sin PI al principio del eje: no se puede saber su dirección");
                        node.Azimuth = eaz;
                        az1 = AxisMath.NormGon(eaz + side * AxisMath.RadToGon(len * (Math.Abs(K(r0)) + Math.Abs(K(r1))) / 2));
                    }
                    node.ClothoidParameter = ClothoidA(len, r0, r1);
                    node.Radius = r1;
                }
                doc.Elements.Add(node);
                pk += len; ex = x1; ey = y1; eaz = az1; any = true;
            }
            if (!any) throw new RoadFormatException(file, LineOf(geom), "la alineación no tiene elementos");
            doc.Elements.Add(EndNode(pk, ex, ey, eaz));
            return doc;
        }

        static double SpiralRadius(XElement g, string attr, string file)
        {
            string s = (string)g.Attribute(attr);
            if (s == null || s.Trim().Length == 0 || s.Trim().Equals("INF", StringComparison.OrdinalIgnoreCase)) return 0;
            double r = Math.Abs(Num(s, file, LineOf(g), attr));
            return r == 0 || r > 1e12 ? 0 : r;
        }

        static double Attr(XElement e, string name, string file, double def)
        {
            var a = e.Attribute(name);
            return a == null || a.Value.Trim().Length == 0 ? def : Num(a.Value, file, LineOf(e), name);
        }

        static bool TryPoint(XElement g, string name, string file, out double x, out double y)
        {
            x = y = 0;
            var p = g.Elements().FirstOrDefault(e => e.Name.LocalName == name);
            if (p == null) return false;
            var t = p.Value.Split(new[] { ' ', '\t', '\r', '\n', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length < 2) throw new RoadFormatException(file, LineOf(p), "punto " + name + " sin dos coordenadas");
            y = Num(t[0], file, LineOf(p), name + " (Y)"); x = Num(t[1], file, LineOf(p), name + " (X)");
            return true;
        }

        static void Point(XElement g, string name, string file, out double x, out double y)
        {
            if (!TryPoint(g, name, file, out x, out y)) throw new RoadFormatException(file, LineOf(g), g.Name.LocalName + " sin punto " + name);
        }
    }
}
