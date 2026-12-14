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
        // Vista previa de Líneas Eléctricas (spec 064c): el terreno, los apoyos y la catenaria calculada con el núcleo (Catenary), con los puntos que no
        // cumplen la distancia mínima en rojo. La usan el cuadro de opciones (LonCatenaryOptions, sobre el terreno de muestra) y CatenaryForm (sobre el
        // terreno del perfil designado).

        /// <summary>Dibuja terreno, apoyos y catenaria ajustados a <paramref name="r"/> (con exageración vertical automática).</summary>
        internal static void DrawCatenary(Graphics g, Rectangle r, IList<LonPoint> terrain, CatenaryLine line, IList<CatenaryError> errors)
        {
            if (terrain == null || terrain.Count < 2) return;
            double pk0 = terrain[0].Pk, pk1 = terrain[terrain.Count - 1].Pk;
            var zs = terrain.Select(p => p.Elevation).Concat(line != null ? line.Supports.Select(s => s.Head).Concat(line.Points.Select(p => p.Z)) : Enumerable.Empty<double>()).ToList();
            double z0 = zs.Min(), z1 = zs.Max();
            if (z1 - z0 < 1) { z1 += 0.5; z0 -= 0.5; }
            float left = r.Left + 20, right = r.Right - 20, top = r.Top + 30, bottom = r.Bottom - 70;
            Func<double, double, PointF> M = (pk, z) => new PointF(left + (float)((pk - pk0) / Math.Max(1e-9, pk1 - pk0) * (right - left)), bottom - (float)((z - z0) / (z1 - z0) * (bottom - top)));
            using (var pen = new Pen(Color.FromArgb(120, 200, 120), 1.6f)) g.DrawLines(pen, terrain.Select(p => M(p.Pk, p.Elevation)).ToArray());
            if (line == null) return;
            using (var pen = new Pen(Color.Gold, 2f))
                foreach (var s in line.Supports)
                {
                    g.DrawLine(pen, M(s.Pk, s.Ground), M(s.Pk, s.Head));
                    LdText(g, s.Name, new PointF(M(s.Pk, s.Head).X - 4, M(s.Pk, s.Head).Y - 16), Color.Gold);
                }
            if (line.Points.Count > 1) g.DrawLines(Pens.White, line.Points.Select(p => M(p.Pk, p.Z)).ToArray());
            if (errors != null)
                using (var b = new SolidBrush(Color.FromArgb(235, 70, 70)))
                    foreach (var e in errors) { var q = M(e.Pk, e.ZCatenary); g.FillEllipse(b, q.X - 2, q.Y - 2, 4, 4); }
        }

        static void CatenaryPreview(Graphics g, Rectangle r, object opt)
        {
            Prepare(g, r);
            var o = (LonCatenaryOptions)opt;
            var terrain = Enumerable.Range(0, GrTerrainPk.Length).Select(i => new LonPoint { Pk = GrTerrainPk[i], Elevation = GrTerrainZ[i] * 1.0 + (GrTerrainZ[i] - 100) * 3 }).ToList();
            var doc = new CatenaryDoc { K = o.K, MinClearance = o.MinClearance, Insulator = o.Insulator };
            doc.Supports.Add(new CatenarySupport { Name = "1", Pk = 0, Height = o.Height });
            doc.Supports.Add(new CatenarySupport { Name = "2", Pk = 150, Height = o.Height * 0.9, Suspension = true });
            doc.Supports.Add(new CatenarySupport { Name = "3", Pk = 300, Height = o.Height * 1.1 });
            CatenaryLine line = null; List<CatenaryError> err = null;
            try { line = Catenary.Build(doc, terrain, Math.Max(o.Step, 0.5)); err = Catenary.Verify(line, terrain, o.MinClearance); } catch (ArgumentException) { }
            DrawCatenary(g, r, terrain, line, err);
            Info(g, r, false,
                "K " + o.K.ToString("0.###", CultureInfo.InvariantCulture) + "; distancia mínima " + o.MinClearance.ToString("0.###", CultureInfo.InvariantCulture) + " m; paso " + o.Step.ToString("0.###", CultureInfo.InvariantCulture) + " m",
                "Capas " + o.Layer + " y " + o.SupportLayer + " (color " + o.SupportColor + ")",
                err == null ? "" : err.Count == 0 ? "Se cumple el requisito de distancia mínima al terreno" : err.Count + " puntos por debajo de la distancia mínima (en rojo)");
            Note(g, r, "Cada vano es la catenaria K·cosh((PK − m)/K) + c entre las cabezas de sus apoyos (terreno + altura libre).");
        }
    }
}
