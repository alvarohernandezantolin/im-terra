using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Polilínea del dibujo leída como <see cref="CurveLine"/> del núcleo.</summary>
    public sealed class CadCurve
    {
        public ObjectId Id;
        public CurveLine Line;
    }

    /// <summary>
    /// Servicios CAD de la edición de curvas (spec 022b): leer polilíneas (arcos discretizados), escribir el resultado en su sitio o sustituyendo/añadiendo entidades
    /// con las propiedades de la original, todo dentro de la transacción del comando (un solo deshacer).
    /// </summary>
    public static class CurveService
    {
        /// <summary>Paso de discretización de los tramos curvos (m) al leer.</summary>
        public const double ArcStep = 1.0;

        /// <summary>Polilíneas designadas. Null si se cancela o no hay ninguna.</summary>
        public static ObjectId[] Pick(string prompt)
        {
            var ids = Prompts.Select(prompt, "LWPOLYLINE,POLYLINE");
            if (ids == null || ids.Length == 0) { CadUtil.Msg("** No se ha designado ninguna polilínea."); return null; }
            return ids;
        }

        /// <summary>Lee las polilíneas con al menos dos vértices; devuelve cuántas entidades se han ignorado.</summary>
        public static List<CadCurve> Read(Transaction tr, IEnumerable<ObjectId> ids, out int skipped)
        {
            var res = new List<CadCurve>();
            skipped = 0;
            foreach (var id in ids)
            {
                var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                if (!(c is Polyline || c is Polyline2d || c is Polyline3d)) { skipped++; continue; }
                var pts = CadUtil.CurveVertices(c, ArcStep);
                if (c.Closed && pts.Count > 1 && Math.Abs(pts[0].X - pts[pts.Count - 1].X) < 1e-9 && Math.Abs(pts[0].Y - pts[pts.Count - 1].Y) < 1e-9) pts.RemoveAt(pts.Count - 1);
                if (pts.Count < 2) { skipped++; continue; }
                res.Add(new CadCurve { Id = id, Line = new CurveLine(pts, c.Closed, c.Layer) });
            }
            return res;
        }

        static bool IsFlat(CurveLine l, out double z)
        {
            z = l.Pts[0].Z;
            foreach (var p in l.Pts) if (Math.Abs(p.Z - z) > 1e-9) return false;
            return true;
        }

        /// <summary>Crea la polilínea en el espacio modelo: 2D con elevación si todos los vértices tienen la misma cota; 3D en otro caso. Copia capa, color, tipo y grosor de la plantilla.</summary>
        public static ObjectId Create(Transaction tr, BlockTableRecord ms, CurveLine l, Entity template)
        {
            Entity e;
            if (IsFlat(l, out double z))
            {
                var pl = new Polyline(l.Count);
                for (int i = 0; i < l.Count; i++) pl.AddVertexAt(i, new Point2d(l.Pts[i].X, l.Pts[i].Y), 0, 0, 0);
                pl.Closed = l.Closed; pl.Elevation = z;
                e = pl;
            }
            else e = new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(l.Pts.Select(CadUtil.P).ToArray()), l.Closed);
            e.Layer = !string.IsNullOrEmpty(l.Layer) ? l.Layer : (template != null ? template.Layer : "0");
            if (template != null)
            {
                e.Color = template.Color; e.Linetype = template.Linetype; e.LineWeight = template.LineWeight; e.LinetypeScale = template.LinetypeScale;
            }
            return CadUtil.Add(tr, ms, e);
        }

        /// <summary>Reescribe en su sitio una LWPOLYLINE con el resultado plano. Falso si no se puede (otro tipo de entidad o con cotas distintas).</summary>
        static bool TryInPlace(Transaction tr, ObjectId id, CurveLine l)
        {
            if (!IsFlat(l, out double z)) return false;
            var pl = tr.GetObject(id, OpenMode.ForRead) as Polyline;
            if (pl == null) return false;
            pl.UpgradeOpen();
            // BricsCAD no admite quitar todos los vértices (eDegenerateGeometry): primero se añaden los nuevos y después se quitan los antiguos
            int old = pl.NumberOfVertices;
            for (int i = 0; i < l.Count; i++) pl.AddVertexAt(old + i, new Point2d(l.Pts[i].X, l.Pts[i].Y), 0, 0, 0);
            for (int i = old - 1; i >= 0; i--) pl.RemoveVertexAt(i);
            pl.Closed = l.Closed; pl.Elevation = z;
            return true;
        }

        static void Erase(Transaction tr, ObjectId id)
        {
            var e = (Entity)tr.GetObject(id, OpenMode.ForWrite);
            e.Erase();
        }

        /// <summary>Operación uno a uno: cada polilínea se sustituye por el resultado de <paramref name="f"/> (en su sitio si se puede). Devuelve cuántas cambian.</summary>
        public static int Update(Transaction tr, Database db, IList<CadCurve> src, Func<CurveLine, CurveLine> f, bool keep)
        {
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
            int n = 0;
            foreach (var s in src)
            {
                var res = f(s.Line);
                if (res == null || res.Count < 2) continue;
                res.Layer = s.Line.Layer;
                var template = (Entity)tr.GetObject(s.Id, OpenMode.ForRead);
                if (keep) { Create(tr, ms, res, template); n++; continue; }
                if (TryInPlace(tr, s.Id, res)) { n++; continue; }
                Create(tr, ms, res, template);
                Erase(tr, s.Id);
                n++;
            }
            return n;
        }

        /// <summary>Operación de varias a varias (unir, partir, recortar): se borran las originales (salvo con «conservar») y se crean los resultados con las propiedades de la original de su capa.</summary>
        public static int Replace(Transaction tr, Database db, IList<CadCurve> src, IEnumerable<CurveLine> results, bool keep)
        {
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
            var templates = src.ToDictionary(s => s.Id, s => (Entity)tr.GetObject(s.Id, OpenMode.ForRead));
            // las polilíneas que el cálculo devuelve idénticas no se tocan (conservan su identificador y sus datos)
            var untouched = new Dictionary<string, Stack<CadCurve>>();
            foreach (var s in src)
            {
                string k = Signature(s.Line);
                if (!untouched.TryGetValue(k, out var st)) untouched[k] = st = new Stack<CadCurve>();
                st.Push(s);
            }
            int n = 0;
            foreach (var r in results)
            {
                if (r.Count < 2) continue;
                if (untouched.TryGetValue(Signature(r), out var same) && same.Count > 0) { same.Pop(); continue; }
                var t = src.FirstOrDefault(s => string.Equals(s.Line.Layer, r.Layer, StringComparison.OrdinalIgnoreCase)) ?? src[0];
                Create(tr, ms, r, templates[t.Id]);
                n++;
            }
            if (!keep) foreach (var st in untouched.Values) foreach (var s in st) Erase(tr, s.Id);   // las originales que ya no están en el resultado
            return n;
        }

        static string Signature(CurveLine l)
        {
            double sum = 0;
            foreach (var p in l.Pts) sum += p.X * 1.3 + p.Y * 1.7 + p.Z * 1.9;
            var a = l.Pts[0]; var b = l.Pts[l.Count - 1];
            return string.Join("|", l.Count, l.Closed, l.Layer, a.X.ToString("R"), a.Y.ToString("R"), a.Z.ToString("R"), b.X.ToString("R"), b.Y.ToString("R"), b.Z.ToString("R"), sum.ToString("R"));
        }

        /// <summary>Círculos rojos de marca (capa CV-ERRORES) en los puntos dados.</summary>
        public static void Mark(Transaction tr, Database db, IList<XYZ> marks, double radius)
        {
            if (marks.Count == 0) return;
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
            CadUtil.EnsureLayer(tr, db, "CV-ERRORES", 1);
            foreach (var m in marks)
                CadUtil.Add(tr, ms, new Circle(new Point3d(m.X, m.Y, m.Z), Vector3d.ZAxis, radius) { Layer = "CV-ERRORES" });
        }

        /// <summary>Aviso cuando el dibujo tiene etiquetas de cota que la edición no mueve.</summary>
        public static string LabelsNote(string labelLayer)
        {
            try
            {
                var r = CadUtil.Ed.SelectAll(new SelectionFilter(new[] { new TypedValue((int)DxfCode.LayerName, labelLayer) }));
                if (r.Status == PromptStatus.OK && r.Value.Count > 0)
                    return "Aviso: las etiquetas de la capa " + labelLayer + " no se mueven con la edición; vuelva a etiquetar las curvas si hace falta.";
            }
            catch { }
            return null;
        }

        /// <summary>Vértice de la polilínea más cercano al punto (en planta) dentro de la distancia dada; -1 si no hay.</summary>
        public static int NearestVertex(CurveLine l, Point3d p, double maxDist)
        {
            int best = -1; double bd = maxDist;
            for (int i = 0; i < l.Count; i++)
            {
                double d = Math.Sqrt((l.Pts[i].X - p.X) * (l.Pts[i].X - p.X) + (l.Pts[i].Y - p.Y) * (l.Pts[i].Y - p.Y));
                if (d <= bd) { bd = d; best = i; }
            }
            return best;
        }
    }
}
