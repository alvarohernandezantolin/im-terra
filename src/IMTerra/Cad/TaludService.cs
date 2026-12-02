using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>
    /// Calcular Talud en el dibujo (spec 052, RF-7 y RF-8): lee la polilínea, calcula con <c>IMTerra.Core.SlopeContact</c> y dibuja el contacto
    /// (<c>SUP-CONTACTOS</c>), las líneas de rotura (<c>SUP-TALUDES</c>) y los peines. No cambia la superficie ni la capa actual.
    /// </summary>
    public static class TaludService
    {
        public const string ContactLayer = "SUP-CONTACTOS", LinesLayer = "SUP-TALUDES";
        const short ContactColor = 6, LinesColor = 5;

        /// <summary>Vértices de la polilínea (arcos en tramos rectos) y si es cerrada; las cerradas sin el último vértice repetido.</summary>
        public static List<XYZ> ReadVertices(Transaction tr, ObjectId id, out bool closed)
        {
            var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
            if (c == null) throw new InvalidOperationException("Hay que designar una polilínea.");
            closed = c.Closed || c.StartPoint.DistanceTo(c.EndPoint) < 1e-6;
            var v = CadUtil.CurveVertices(c, 0.5);
            if (v.Count > 1 && Math.Abs(v[0].X - v[v.Count - 1].X) < 1e-9 && Math.Abs(v[0].Y - v[v.Count - 1].Y) < 1e-9) v.RemoveAt(v.Count - 1);
            return v;
        }

        /// <summary>Cotas del terreno bajo la polilínea (mínima, media y máxima) muestreadas cada metro; null si ningún punto cae en la superficie.</summary>
        public static double[] TerrainCotas(ISurface s, IList<XYZ> pts, bool closed)
        {
            double min = double.MaxValue, max = double.MinValue, sum = 0; int n = 0;
            int segs = closed ? pts.Count : pts.Count - 1;
            for (int i = 0; i < segs; i++)
            {
                var a = pts[i]; var b = pts[(i + 1) % pts.Count];
                double len = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                int k = Math.Max(1, (int)Math.Ceiling(len));
                for (int j = 0; j <= k; j++)
                {
                    double t = (double)j / k, z;
                    if (!s.TryGetZ(a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y), out z)) continue;
                    min = Math.Min(min, z); max = Math.Max(max, z); sum += z; n++;
                }
            }
            return n == 0 ? null : new[] { min, sum / n, max };
        }

        /// <summary>Lado de los taludes según el punto: en una abierta, a la izquierda o la derecha del tramo más cercano; en una cerrada, dentro o fuera.</summary>
        public static ContactSide SideOf(IList<XYZ> pts, bool closed, double x, double y)
        {
            if (closed)
            {
                bool inside = false;
                for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
                    if ((pts[i].Y > y) != (pts[j].Y > y) && x < (pts[j].X - pts[i].X) * (y - pts[i].Y) / (pts[j].Y - pts[i].Y) + pts[i].X) inside = !inside;
                return inside ? ContactSide.Inside : ContactSide.Outside;
            }
            double best = double.MaxValue, cross = 0;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                double dx = pts[i + 1].X - pts[i].X, dy = pts[i + 1].Y - pts[i].Y, l2 = dx * dx + dy * dy;
                if (l2 <= 0) continue;
                double t = Math.Max(0, Math.Min(1, ((x - pts[i].X) * dx + (y - pts[i].Y) * dy) / l2));
                double qx = pts[i].X + t * dx - x, qy = pts[i].Y + t * dy - y, d = qx * qx + qy * qy;
                if (d < best) { best = d; cross = dx * (y - pts[i].Y) - dy * (x - pts[i].X); }
            }
            return cross >= 0 ? ContactSide.Left : ContactSide.Right;
        }

        /// <summary>
        /// Dibuja el resultado en una sola transacción (un solo <c>U</c>): contacto, líneas de rotura y peines. Crea las capas que falten.
        /// Devuelve cuántos elementos de cada clase.
        /// </summary>
        public static void Draw(Database db, SlopeContactResult res, ContactOptions co, TaludSettings o, out int contacts, out int lines, out int combs)
        {
            contacts = lines = combs = 0;
            var comb = o.DrawCombs ? SlopeCombs.Build(res, co, new CombOptions { ShortCount = o.ShortCount, Spacing = o.Spacing, ShortLength = o.ShortLength, LongLength = o.LongLength }) : null;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                CadUtil.EnsureLayer(tr, db, ContactLayer, ContactColor);
                for (int i = 0; i < res.Chains.Count; i++)
                {
                    if (res.Chains[i].Count < 2) continue;
                    EarthworksService.AddPoly3d(tr, ms, ContactLayer, res.Chains[i], res.Closed[i]); contacts++;
                }
                if (o.DrawLines && res.Roturas.Count > 0)
                {
                    CadUtil.EnsureLayer(tr, db, LinesLayer, LinesColor);
                    foreach (var l in res.Roturas) { EarthworksService.AddPoly3d(tr, ms, LinesLayer, l, false); lines++; }
                }
                if (comb != null && comb.Count > 0)
                {
                    string layer = string.IsNullOrWhiteSpace(o.CombLayer) ? "SUP-TALUD-PEINES" : o.CombLayer.Trim();
                    CadUtil.EnsureLayer(tr, db, layer, 7);
                    foreach (var c in comb)
                    {
                        var ln = new Line(new Point3d(c.X1, c.Y1, o.Draw3D ? c.Z1 : 0), new Point3d(c.X2, c.Y2, o.Draw3D ? c.Z2 : 0))
                        {
                            Layer = layer,
                            ColorIndex = c.Rising ? o.CutColor : o.FillColor
                        };
                        ms.AppendEntity(ln); tr.AddNewlyCreatedDBObject(ln, true); combs++;
                    }
                }
                tr.Commit();
            }
        }
    }
}
