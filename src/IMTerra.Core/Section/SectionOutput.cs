using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Secciones de proyecto ⇄ fichero .TRA modificado de el programa de referencia (spec 007, RF-8).</summary>
    public static class SectionTra
    {
        public static TraDocument ToDocument(IList<ProjectSection> sections, string axisPath, string surfacePath)
        {
            if (sections == null || sections.Count == 0) throw new ArgumentException("no hay secciones que exportar");
            var doc = new TraDocument();
            if (!string.IsNullOrEmpty(axisPath)) doc.SetEjePath(axisPath);
            if (!string.IsNullOrEmpty(surfacePath)) doc.SetSurfacePath(surfacePath);
            foreach (var s in sections)
            {
                var pr = new TraProfile { Pk = s.Pk };
                foreach (var p in s.Points) pr.Points.Add(new TraPoint { Offset = p.Offset, Elevation = p.Elevation, Layer = p.Code });
                doc.Profiles.Add(pr);
            }
            return doc;
        }

        public static void Write(IList<ProjectSection> sections, string path, string axisPath, string surfacePath, bool overwrite)
        {
            TraFile.Write(ToDocument(sections, axisPath, surfacePath), path, overwrite);
        }

        public static List<ProjectSection> FromDocument(TraDocument doc)
        {
            var res = new List<ProjectSection>();
            foreach (var pr in doc.Profiles)
            {
                var s = new ProjectSection { Pk = pr.Pk };
                foreach (var p in pr.Points) s.Points.Add(new SectionPoint { Offset = p.Offset, Elevation = p.Elevation, Code = p.Layer });
                res.Add(s);
            }
            return res;
        }
    }

    /// <summary>Línea 3D de un código a lo largo del eje (spec 007, RF-8).</summary>
    public sealed class SectionLine
    {
        public string Code;
        /// <summary>"I" izquierda, "D" derecha, "E" eje.</summary>
        public string Side;
        public readonly List<XYZ> Points = new List<XYZ>();
    }

    public static class SectionPlan
    {
        /// <summary>Posición en planta de un punto de la sección: eje + desplazamiento por la normal derecha.</summary>
        public static XYZ Place(AxisPoint p, double offset, double z)
        {
            double a = p.Azimuth * Math.PI / 200.0;
            return new XYZ(p.X + offset * Math.Cos(a), p.Y - offset * Math.Sin(a), z);
        }

        /// <summary>Polilíneas 3D por código y lado; se cortan donde un PK no tiene ese código. «80,99» alimenta las líneas 80 y 99.</summary>
        public static List<SectionLine> Lines(PlanAxis axis, IList<ProjectSection> sections)
        {
            var open = new Dictionary<string, SectionLine>();
            var res = new List<SectionLine>();
            foreach (var s in sections)
            {
                var p = AxisQuery.PointAt(axis, s.Pk);
                var seen = new HashSet<string>();
                foreach (var pt in s.Points)
                {
                    string side = Math.Abs(pt.Offset) < 1e-9 && pt.Code == "0" ? "E" : (pt.Offset < 0 ? "I" : "D");
                    foreach (string code in (pt.Code ?? "").Split(','))
                    {
                        string key = code + "|" + side;
                        if (!seen.Add(key)) continue;
                        SectionLine l;
                        if (!open.TryGetValue(key, out l)) { l = new SectionLine { Code = code, Side = side }; open[key] = l; res.Add(l); }
                        l.Points.Add(Place(p, pt.Offset, pt.Elevation));
                    }
                }
                var close = new List<string>();
                foreach (var k in open.Keys) if (!seen.Contains(k)) close.Add(k);
                foreach (var k in close) open.Remove(k);
            }
            return res;
        }
    }

    public static class SectionSurface
    {
        /// <summary>Superficie del proyecto: bandas de triángulos entre transversales consecutivas (se avanza por el punto de menor desplazamiento).</summary>
        public static Tin Build(PlanAxis axis, IList<ProjectSection> sections)
        {
            if (sections == null || sections.Count < 2) throw new ArgumentException("hacen falta al menos dos secciones");
            var xs = new List<double>(); var ys = new List<double>(); var zs = new List<double>();
            var tris = new List<int>();
            var rows = new List<int[]>();
            var offs = new List<List<double>>();
            foreach (var s in sections)
            {
                var p = AxisQuery.PointAt(axis, s.Pk);
                var row = new List<int>();
                var off = new List<double>();
                double lastOff = double.NaN, lastZ = double.NaN;
                foreach (var pt in s.Points)
                {
                    if (!double.IsNaN(lastOff) && Math.Abs(pt.Offset - lastOff) < 1e-6 && Math.Abs(pt.Elevation - lastZ) < 1e-6) continue;
                    var q = SectionPlan.Place(p, pt.Offset, pt.Elevation);
                    xs.Add(q.X); ys.Add(q.Y); zs.Add(q.Z);
                    row.Add(xs.Count - 1);
                    off.Add(pt.Offset);
                    lastOff = pt.Offset; lastZ = pt.Elevation;
                }
                rows.Add(row.ToArray());
                offs.Add(off);
            }
            for (int r = 0; r + 1 < rows.Count; r++)
            {
                var a = rows[r]; var b = rows[r + 1];
                var offA = offs[r]; var offB = offs[r + 1];
                int i = 0, j = 0;
                while (i < a.Length - 1 || j < b.Length - 1)
                {
                    bool advA;
                    if (i >= a.Length - 1) advA = false;
                    else if (j >= b.Length - 1) advA = true;
                    else advA = offA[i + 1] <= offB[j + 1];
                    if (advA) { AddTri(xs, ys, tris, a[i], a[i + 1], b[j]); i++; }
                    else { AddTri(xs, ys, tris, a[i], b[j + 1], b[j]); j++; }
                }
            }
            if (tris.Count == 0) throw new ArgumentException("las secciones no forman ninguna superficie");
            return new Tin(xs.ToArray(), ys.ToArray(), zs.ToArray(), tris.ToArray());
        }

        static void AddTri(List<double> xs, List<double> ys, List<int> tris, int a, int b, int c)
        {
            double area = (xs[b] - xs[a]) * (ys[c] - ys[a]) - (ys[b] - ys[a]) * (xs[c] - xs[a]);
            if (Math.Abs(area) < 1e-9) return;
            tris.Add(a); tris.Add(b); tris.Add(c);
        }
    }
}
