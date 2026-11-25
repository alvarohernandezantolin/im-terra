using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace IMTerra.UI
{
    public static partial class Previews
    {
        // Vista previa de los comandos de rasante (spec 006c): un perfil de muestra (terreno gris), la rasante con sus acuerdos, las tangentes, la cota roja
        // sombreada y la pendiente máxima. Se calcula con el mismo núcleo que el comando (GradeBuild, GradeQuery, GradeEdit, GradeCheck).

        static readonly double[] GrPk = { 0, 100, 200, 300 }, GrZ = { 100, 102, 99, 101 };
        static readonly double[] GrTerrainPk = { 0, 40, 80, 120, 160, 200, 240, 280, 300 }, GrTerrainZ = { 100.5, 99.5, 101.2, 103, 101.5, 98.2, 99.6, 100.8, 100.2 };

        static readonly List<ProfilePoint> GrTerrain = GrTerrainPk.Select((p, i) => new ProfilePoint { Dist = p, Z = GrTerrainZ[i] }).ToList();

        static string GrN(double v, int dec = 1) { return v.ToString("0." + new string('#', dec), CultureInfo.InvariantCulture); }

        static PointF GrMap(Rectangle r, double pk, double z)
        {
            float w = r.Width - 50, h = r.Height - 130;
            double k = Math.Min(w / 300.0, h / 9.0);
            float ox = r.Left + 25 + (float)((w - 300 * k) / 2), oy = r.Top + 80 + (float)(h * 0.5 + 100.5 * k);
            return new PointF(ox + (float)(pk * k), oy - (float)(z * k));
        }

        static void GradePreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            double kv = 2000; bool circ = false, auto = false, curves = true; double maxSlope = 12; string note = "";
            double interval = 0; bool vertices = true, tangents = true, red = true;
            var info = new List<string>();
            GradeLine line;
            if (opt is GradeDefineOptions d)
            {
                curves = d.WithCurves; kv = d.Parameter; circ = d.Kind == GradeCurveKind.Circular; auto = d.Automatic; maxSlope = d.MaxSlope;
                note = "Los vértices de la polilínea se convierten con el marco del perfil (origen, cota de referencia, exageración).";
            }
            else if (opt is GradeEditOptions e) note = "Operación: " + e.Operation + ". Se aplica al vértice más cercano al PK dado y se redibuja.";
            else if (opt is GradeListOptions l) { interval = l.Interval; vertices = l.Vertices; tangents = l.Tangents; red = l.WithTerrain; note = "Filas: vértices, tangentes e intervalo; con terreno, cota roja (terraplén +, desmonte −)."; }
            else if (opt is GradeImportOptions) note = "Rasante de un .RAS con sus acuerdos P (parabólico) o C (circular).";
            else if (opt is GradeExportOptions) note = "Una línea por vértice: PK, cota, Kv o radio, tangente, flecha y letra de tipo.";
            else if (opt is GradeTerrainOptions t) { curves = false; note = "Un vértice por punto del terreno, con un desplazamiento de cota de " + GrN(t.Offset) + " m."; }
            else { curves = false; note = "Rótulos de PK y cota a lo largo del eje, en planta."; }

            try
            {
                if (opt is GradeTerrainOptions to)
                    line = GradeBuild.FromTerrain(GrTerrainPk.Select((p, i) => new ProfilePoint { Dist = p, Z = GrTerrainZ[i] }).ToList(), 0, to.Offset);
                else
                    line = GradeBuild.FromVertices(GrPk, GrZ, curves ? kv : 0, circ, curves && auto);
                if (opt is GradeEditOptions eo)
                {
                    var probe = new GradeEditOptions { Operation = eo.Operation, Pk = eo.Pk, Elevation = eo.Elevation, NewPk = eo.NewPk, Kind = eo.Kind, Basis = eo.Basis, Value = eo.Value, Delta = eo.Delta };
                    try { line = IMTerra.Commands.GradeCommands.ApplyEdit(line, probe); } catch (ArgumentException ex) { info.Add(ex.Message); }
                }
            }
            catch (ArgumentException ex) { Info(g, r, false, ex.Message); Note(g, r, note); return; }

            // terreno
            using (var pen = new Pen(Color.FromArgb(120, 130, 140), 1.2f))
                g.DrawLines(pen, Enumerable.Range(0, GrTerrainPk.Length).Select(i => GrMap(r, GrTerrainPk[i], GrTerrainZ[i])).ToArray());

            // rasante muestreada y cota roja
            List<double> pks, zs;
            GradeQuery.Sample(line, 1, out pks, out zs);
            if (pks.Count > 1)
            {
                if (red && !(opt is GradeTerrainOptions))
                {
                    using (var up = new SolidBrush(Color.FromArgb(50, 220, 80, 80))) using (var dn = new SolidBrush(Color.FromArgb(50, 80, 140, 230)))
                        for (int i = 0; i + 1 < pks.Count; i++)
                        {
                            double t0 = Alignment.ZAt(GrTerrain, pks[i]), t1 = Alignment.ZAt(GrTerrain, pks[i + 1]);
                            if (double.IsNaN(t0) || double.IsNaN(t1)) continue;
                            var q = new[] { GrMap(r, pks[i], t0), GrMap(r, pks[i + 1], t1), GrMap(r, pks[i + 1], zs[i + 1]), GrMap(r, pks[i], zs[i]) };
                            g.FillPolygon(zs[i] > t0 ? up : dn, q);
                        }
                }
                using (var pen = new Pen(Color.FromArgb(235, 70, 70), 2.2f))
                    g.DrawLines(pen, Enumerable.Range(0, pks.Count).Select(i => GrMap(r, pks[i], zs[i])).ToArray());
            }
            // vértices, tangentes y rótulos
            using (var f = new Font("Segoe UI", 8f)) using (var br = new SolidBrush(Color.FromArgb(240, 200, 60))) using (var pen = new Pen(Color.FromArgb(140, 240, 200, 60), 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
            {
                for (int i = 0; i < line.Vertices.Count; i++)
                {
                    var v = line.Vertices[i];
                    var p = GrMap(r, v.Pk, v.Elevation);
                    if (tangents && v.Curve != GradeCurve.None && v.Tangent > 0)
                    {
                        g.DrawLine(pen, GrMap(r, v.Pk - v.Tangent, GradeQuery.ElevationAt(line, v.Pk - v.Tangent)), p);
                        g.DrawLine(pen, p, GrMap(r, v.Pk + v.Tangent, GradeQuery.ElevationAt(line, v.Pk + v.Tangent)));
                    }
                    if (vertices) { g.FillEllipse(br, p.X - 3, p.Y - 3, 6, 6); g.DrawString(GrN(v.Pk, 0) + " / " + GrN(v.Elevation, 2), f, br, p.X - 18, p.Y - 20); }
                }
                if (interval > 0)
                    for (double pk = 0; pk <= 300 + 1e-9; pk += Math.Max(5, interval))
                    {
                        double z = GradeQuery.ElevationAt(line, pk);
                        if (double.IsNaN(z)) continue;
                        var p = GrMap(r, pk, z);
                        g.DrawLine(Pens.LightGray, p.X, p.Y - 3, p.X, p.Y + 3);
                    }
            }
            info.Add("Rasante de muestra: " + line.Vertices.Count + " vértices, PK " + GrN(line.StartPk, 0) + " a " + GrN(line.EndPk, 0));
            foreach (var v in line.Vertices.Where(v => v.Curve != GradeCurve.None))
                info.Add((v.Curve == GradeCurve.Circular ? "R " : "Kv ") + GrN(v.Parameter, 0) + "  T " + GrN(v.Tangent, 2) + "  F " + GrN(v.Sag, 3));
            var iss = GradeCheck.Check(line, maxSlope);
            if (iss.Count > 0) info.Add(iss.Count + " avisos: " + iss[0].Message);
            Info(g, r, false, info.ToArray());
            Note(g, r, note);
        }
    }
}
