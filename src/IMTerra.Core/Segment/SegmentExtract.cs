using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>
    /// Extraer un tramo de un segmento entre dos PK conservando el PK original (spec 032a, RF-6, D-3).
    /// Los componentes recortados se escriben en la subcarpeta <c>outFolder/nombre</c> y el nuevo <c>.ITSEG</c> en <c>outFolder</c>,
    /// con rutas relativas (el programa de referencia guarda rutas absolutas y por eso el segmento extraído no se puede mover, §38).
    /// </summary>
    public static class SegmentExtract
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        const double Tol = 1e-9;

        /// <summary>
        /// Recorta <paramref name="seg"/> entre <paramref name="pkStart"/> y <paramref name="pkEnd"/> y escribe el resultado.
        /// </summary>
        /// <param name="folder">Carpeta del segmento de origen (de sus rutas relativas).</param>
        /// <param name="outFolder">Carpeta donde se escribe <c>newName.ITSEG</c>; los componentes van a la subcarpeta <c>newName</c>.</param>
        /// <param name="newName">Nombre del segmento extraído (nombre de la subcarpeta y de los ficheros).</param>
        /// <exception cref="ArgumentException">PK inicial ≥ final, intervalo fuera del eje o nombre vacío.</exception>
        /// <exception cref="InvalidOperationException">El segmento no tiene eje o longitudinal, o falta su fichero.</exception>
        public static RoadSegment Extract(RoadSegment seg, string folder, double pkStart, double pkEnd, string outFolder, string newName)
        {
            if (string.IsNullOrWhiteSpace(newName) || newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ArgumentException("El nombre del segmento extraído no es válido.");
            if (double.IsNaN(pkStart) || double.IsNaN(pkEnd) || double.IsInfinity(pkStart) || double.IsInfinity(pkEnd)) throw new ArgumentException("PK no finito.");
            if (!(pkStart < pkEnd)) throw new ArgumentException("El PK inicial debe ser menor que el final.");
            string why;
            if (!seg.IsValid(out why)) throw new InvalidOperationException(why);
            var d = SegmentFiles.Load(seg, folder);
            if (d.Axis == null || d.Lon == null) throw new InvalidOperationException("Falta el fichero del eje o de la longitudinal.");
            if (pkStart < d.Axis.StartPk - 1e-6 || pkEnd > d.Axis.EndPk + 1e-6)
                throw new ArgumentException("El tramo [" + pkStart.ToString("0.###", Inv) + ", " + pkEnd.ToString("0.###", Inv) + "] sale del eje ["
                    + d.Axis.StartPk.ToString("0.###", Inv) + ", " + d.Axis.EndPk.ToString("0.###", Inv) + "].");
            pkStart = Math.Max(pkStart, d.Axis.StartPk);
            pkEnd = Math.Min(pkEnd, d.Axis.EndPk);

            string sub = Path.Combine(outFolder, newName);
            Directory.CreateDirectory(sub);
            var res = new RoadSegment { Name = newName };
            DateTime now;
            Action<SegmentComponentKind, string, double, double> add = (kind, file, p0, p1) =>
            {
                string full = Path.Combine(sub, file);
                res.Components.Add(new SegmentComponent
                {
                    Kind = kind, RelativePath = newName + "/" + file, PkStart = p0, PkEnd = p1, SavedUtc = File.GetLastWriteTimeUtc(full)
                });
            };
            now = DateTime.UtcNow;

            // Eje
            var axis = AxisEdit.Trim(d.Axis, pkStart, pkEnd);
            AxisEje.Write(axis, Path.Combine(sub, newName + ".EJE"), true);
            add(SegmentComponentKind.Eje, newName + ".EJE", axis.StartPk, axis.EndPk);

            // Longitudinal: puntos dentro del tramo y los extremos interpolados
            var lon = new LonDocument { FileName = newName + ".LON" };
            lon.HeaderLines.AddRange(d.Lon.HeaderLines);
            lon.SetEjePath(newName + ".EJE");
            lon.Points.AddRange(CutLon(d.Lon.Points, pkStart, pkEnd));
            LonFile.Write(lon, Path.Combine(sub, newName + ".LON"), true);
            add(SegmentComponentKind.Longitudinal, newName + ".LON", pkStart, pkEnd);

            // Transversales
            if (d.Tra != null)
            {
                var tra = new TraDocument { FileName = newName + ".TRA" };
                tra.HeaderLines.AddRange(d.Tra.HeaderLines);
                tra.SetEjePath(newName + ".EJE");
                foreach (var p in d.Tra.Profiles) if (p.Pk >= pkStart - Tol && p.Pk <= pkEnd + Tol) tra.Profiles.Add(p);
                if (tra.Profiles.Count > 0)
                {
                    TraFile.Write(tra, Path.Combine(sub, newName + ".TRA"), true);
                    add(SegmentComponentKind.Transversales, newName + ".TRA", tra.Profiles[0].Pk, tra.Profiles[tra.Profiles.Count - 1].Pk);
                }
            }

            // Rasante
            if (d.Grade != null)
            {
                var g = CutGrade(d.Grade, pkStart, pkEnd);
                RasFile.Write(GradeRas.ToDocument(g), Path.Combine(sub, newName + ".RAS"), true);
                add(SegmentComponentKind.Rasante, newName + ".RAS", g.StartPk, g.EndPk);
            }

            // Peraltes y sobreanchos: filas dentro del tramo y, si el límite cae dentro del fichero, una fila interpolada
            if (d.Per != null && d.Per.Rows.Count > 0)
            {
                var per = new PerDocument { FileName = newName + ".PER" };
                var sp = new SectionParameters { Per = d.Per };
                double first = d.Per.Rows[0].Pk, last = d.Per.Rows[d.Per.Rows.Count - 1].Pk;
                if (pkEnd >= first - Tol && pkStart <= last + Tol)
                {
                    if (pkStart > first + Tol && !HasPk(d.Per.Rows, pkStart)) per.Rows.Add(new PerRow { Pk = pkStart, Left = sp.LeftPercent(pkStart), Right = sp.RightPercent(pkStart) });
                    foreach (var r in d.Per.Rows) if (r.Pk >= pkStart - Tol && r.Pk <= pkEnd + Tol) per.Rows.Add(r);
                    if (pkEnd < last - Tol && !HasPk(d.Per.Rows, pkEnd)) per.Rows.Add(new PerRow { Pk = pkEnd, Left = sp.LeftPercent(pkEnd), Right = sp.RightPercent(pkEnd) });
                    PerFile.Write(per, Path.Combine(sub, newName + ".PER"), true);
                    add(SegmentComponentKind.Peraltes, newName + ".PER", per.Rows[0].Pk, per.Rows[per.Rows.Count - 1].Pk);
                }
            }
            if (d.Sob != null && d.Sob.Rows.Count > 0)
            {
                var sob = new SobDocument { FileName = newName + ".SOB" };
                var sp = new SectionParameters { Sob = d.Sob };
                double first = d.Sob.Rows[0].Pk, last = d.Sob.Rows[d.Sob.Rows.Count - 1].Pk;
                if (pkEnd >= first - Tol && pkStart <= last + Tol)
                {
                    if (pkStart > first + Tol && !HasPk(d.Sob.Rows, pkStart)) sob.Rows.Add(new SobRow { Pk = pkStart, Left = sp.LeftWidening(pkStart), Right = sp.RightWidening(pkStart) });
                    foreach (var r in d.Sob.Rows) if (r.Pk >= pkStart - Tol && r.Pk <= pkEnd + Tol) sob.Rows.Add(r);
                    if (pkEnd < last - Tol && !HasPk(d.Sob.Rows, pkEnd)) sob.Rows.Add(new SobRow { Pk = pkEnd, Left = sp.LeftWidening(pkEnd), Right = sp.RightWidening(pkEnd) });
                    SobFile.Write(sob, Path.Combine(sub, newName + ".SOB"), true);
                    add(SegmentComponentKind.Sobreanchos, newName + ".SOB", sob.Rows[0].Pk, sob.Rows[sob.Rows.Count - 1].Pk);
                }
            }

            // Sección tipo: se copia tal cual
            var secComp = seg.Find(SegmentComponentKind.Seccion);
            if (secComp != null && d.Section != null)
            {
                SectionFile.Write(Path.Combine(sub, newName + ".ITSEC"), d.Section);
                add(SegmentComponentKind.Seccion, newName + ".ITSEC", pkStart, pkEnd);
            }

            SegmentText.Write(Path.Combine(outFolder, newName + ".ITSEG"), res);
            return res;
        }

        static bool HasPk(IList<PerRow> rows, double pk) { foreach (var r in rows) if (Math.Abs(r.Pk - pk) <= Tol) return true; return false; }
        static bool HasPk(IList<SobRow> rows, double pk) { foreach (var r in rows) if (Math.Abs(r.Pk - pk) <= Tol) return true; return false; }

        /// <summary>Puntos de la longitudinal en [pk0, pk1] con los dos extremos interpolados linealmente si no coinciden con un punto.</summary>
        public static List<LonPoint> CutLon(IList<LonPoint> pts, double pk0, double pk1)
        {
            var res = new List<LonPoint>();
            if (pts.Count == 0) return res;
            if (pts[0].Pk > pk0 + Tol) pk0 = pts[0].Pk; // no se extrapola
            if (pts[pts.Count - 1].Pk < pk1 - Tol) pk1 = pts[pts.Count - 1].Pk;
            if (!(pk1 > pk0)) { res.Add(new LonPoint { Pk = pk0, Elevation = Interp(pts, pk0), Comment = RefProgram.Code }); return res; }
            if (!HasPoint(pts, pk0)) res.Add(new LonPoint { Pk = pk0, Elevation = Interp(pts, pk0), Comment = RefProgram.Code });
            foreach (var p in pts) if (p.Pk >= pk0 - Tol && p.Pk <= pk1 + Tol) res.Add(p);
            if (!HasPoint(pts, pk1)) res.Add(new LonPoint { Pk = pk1, Elevation = Interp(pts, pk1), Comment = RefProgram.Code });
            return res;
        }

        static bool HasPoint(IList<LonPoint> pts, double pk) { foreach (var p in pts) if (Math.Abs(p.Pk - pk) <= Tol) return true; return false; }

        static double Interp(IList<LonPoint> pts, double pk)
        {
            for (int i = 0; i + 1 < pts.Count; i++)
                if (pk >= pts[i].Pk - Tol && pk <= pts[i + 1].Pk + Tol)
                {
                    double dx = pts[i + 1].Pk - pts[i].Pk;
                    return dx <= 0 ? pts[i].Elevation : pts[i].Elevation + (pts[i + 1].Elevation - pts[i].Elevation) * (pk - pts[i].Pk) / dx;
                }
            return pts[pts.Count - 1].Elevation;
        }

        /// <summary>
        /// Recorta la rasante a [pk0, pk1] reproduciendo la cota original en cada PK: vértices nuevos en los dos límites (cota exacta)
        /// y, si un acuerdo queda cortado, su tramo interior pasa a ser un acuerdo propio con el mismo Kv, cuyo vértice está en el punto
        /// medio entre sus tangencias (propiedad de la parábola) y cuya tangente es la mitad de su longitud.
        /// </summary>
        public static GradeLine CutGrade(GradeLine line, double pk0, double pk1)
        {
            if (!(pk0 < pk1)) throw new ArgumentException("El PK inicial debe ser menor que el final.");
            if (pk0 < line.StartPk - 1e-6 || pk1 > line.EndPk + 1e-6) throw new ArgumentException("El tramo sale de la rasante [" + line.StartPk.ToString("0.###", Inv) + ", " + line.EndPk.ToString("0.###", Inv) + "].");
            pk0 = Math.Max(pk0, line.StartPk); pk1 = Math.Min(pk1, line.EndPk);
            var res = new GradeLine { Name = line.Name };
            double z0, s0, z1, s1;
            GradeQuery.Eval(line, pk0, out z0, out s0);
            GradeQuery.Eval(line, pk1, out z1, out s1);
            res.Vertices.Add(new GradeVertex(pk0, z0));
            var vs = line.Vertices;
            for (int i = 1; i < vs.Count - 1; i++)
            {
                var v = vs[i];
                bool curve = v.Curve != GradeCurve.None && v.Parameter != 0 && v.Tangent > 0;
                double c0 = curve ? v.Pk - v.Tangent : v.Pk, c1 = curve ? v.Pk + v.Tangent : v.Pk;
                if (c1 <= pk0 + Tol || c0 >= pk1 - Tol) continue; // fuera del tramo
                if (!curve)
                {
                    if (v.Pk > pk0 + Tol && v.Pk < pk1 - Tol) res.Vertices.Add(v.Clone());
                    continue;
                }
                if (c0 >= pk0 - Tol && c1 <= pk1 + Tol) { res.Vertices.Add(v.Clone()); continue; } // el acuerdo cabe entero
                // Acuerdo cortado: tramo interior [a, b] con el mismo Kv
                double a = Math.Max(c0, pk0), b = Math.Min(c1, pk1);
                double za, sa;
                GradeQuery.Eval(line, a, out za, out sa);
                double t = (b - a) / 2;
                var nv = new GradeVertex((a + b) / 2, za + sa * t) { Curve = v.Curve, Parameter = v.Parameter, Tangent = t, Sag = GradeCurves.SagFromTangent(t, v.Parameter) };
                if (nv.Pk > pk0 + Tol && nv.Pk < pk1 - Tol) res.Vertices.Add(nv);
            }
            res.Vertices.Add(new GradeVertex(pk1, z1));
            return res;
        }
    }
}
