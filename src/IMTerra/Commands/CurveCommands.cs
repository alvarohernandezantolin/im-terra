using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.CurveCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Edición de curvas de nivel (spec 022b): generalizar, filtrar, suavizar, discretizar, unir, partir, recortar, separar, cota, elevar e interpolar.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Curves</c>); aquí solo se piden las polilíneas y las opciones y se escribe el resultado en una transacción.
    /// </summary>
    public class CurveCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) => v.ToString("0.###", Inv);

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static string Skipped(int skipped) => skipped > 0 ? " (" + skipped + " entidades ignoradas: solo se editan polilíneas)" : "";

        static void Done(string msg)
        {
            CadUtil.Msg(msg);
            var note = CurveService.LabelsNote(AppSettings.Current.Labels.Layer);
            if (note != null) CadUtil.Msg(note);
        }

        // Ayuda de las operaciones «una polilínea → una polilínea»: designar, cuadro de opciones y escribir.
        static void OneByOne<T>(string title, string help, T opt, Action<T> save, Func<Database, ObjectId[], T, string> run)
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var ids = CurveService.Pick("Designe las polilíneas " + "(curvas de nivel): "); if (ids == null) return;
                if (!OptionsForm.Edit(title, ref opt, help)) return;
                save(opt); AppSettings.Save();
                Done(run(db, ids, opt));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ generalizar

        internal static string RunGeneralize(Database db, ObjectId[] ids, CurveGeneralizeOptions o)
        {
            double tol = o.Tolerance > 0 ? o.Tolerance : CurveGeneralize.DefaultTolerance(o.Scale);
            int removed = 0, n; int skipped;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var src = CurveService.Read(tr, ids, out skipped);
                n = CurveService.Update(tr, db, src, l =>
                {
                    int r;
                    var res = o.Method == MetodoGeneralizar.DouglasPeucker ? CurveGeneralize.DouglasPeucker(l, tol, out r) : CurveGeneralize.Visvalingam(l, tol * tol, out r);
                    removed += r; return res;
                }, o.KeepOriginals);
                tr.Commit();
            }
            return n + " polilíneas generalizadas (" + o.Method + ", tolerancia " + F(tol) + " m): " + removed + " vértices eliminados." + Skipped(skipped);
        }

        [CommandMethod("ITCP", "ITCVGENERALIZAR", CommandFlags.Modal)]
        public void GeneralizeCmd()
        {
            var o = AppSettings.Current.Curves.Generalize;
            OneByOne("Generalizar curvas", "Reduce los vértices de las curvas. La tolerancia propuesta es 0,0002 × la escala del dibujo (como el programa de referencia: 1:1000 → 0,2 m). Los tramos curvos se discretizan antes y el resultado es una polilínea recta.", o,
                v => AppSettings.Current.Curves.Generalize = v, RunGeneralize);
        }

        // ------------------------------------------------------------------ filtrar

        internal static string RunFilter(Database db, ObjectId[] ids, CurveFilterOptions o)
        {
            int changed = 0, n, skipped;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var src = CurveService.Read(tr, ids, out skipped);
                n = CurveService.Update(tr, db, src, l =>
                {
                    CurveLine res; int add = 0, rem = 0;
                    switch (o.Method)
                    {
                        case MetodoFiltrarCurvas.Tunel: res = CurveFilter.Tunnel(l, o.AddDistance, o.RemoveDistance, o.AngleDegrees, out add, out rem); break;
                        case MetodoFiltrarCurvas.PuntoMedio: res = CurveFilter.MidPoint(l, o.MinLength, o.MaxLength); break;
                        default: res = CurveFilter.InteriorSegment(l, o.Size, out rem); break;
                    }
                    changed += Math.Abs(res.Count - l.Count);
                    return res;
                }, o.KeepOriginals);
                tr.Commit();
            }
            return n + " polilíneas filtradas (" + o.Method + "): " + changed + " vértices de diferencia." + Skipped(skipped);
        }

        [CommandMethod("ITCP", "ITCVFILTRAR", CommandFlags.Modal)]
        public void FilterCmd()
        {
            OneByOne("Filtrar curvas", "Túnel: añade vértices en los segmentos largos y quita los cercanos casi alineados. Punto medio: sustituye los segmentos cortos y subdivide los largos. Segmento interior: ningún segmento interior queda menor que el tamaño.",
                AppSettings.Current.Curves.Filter, v => AppSettings.Current.Curves.Filter = v, RunFilter);
        }

        // ------------------------------------------------------------------ suavizar

        internal static string RunSmooth(Database db, ObjectId[] ids, CurveSmoothOptions o)
        {
            int n, skipped;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var src = CurveService.Read(tr, ids, out skipped);
                n = CurveService.Update(tr, db, src, l => CurveSmooth.Apply(l, o.Factor), o.KeepOriginals);
                tr.Commit();
            }
            return n + " polilíneas suavizadas (factor " + o.Factor + ")." + Skipped(skipped);
        }

        [CommandMethod("ITCP", "ITCVSUAVIZAR", CommandFlags.Modal)]
        public void SmoothCmd()
        {
            OneByOne("Suavizar curvas", "Sustituye cada curva por una Catmull-Rom que pasa por todos sus vértices; la cota se conserva. El factor es el número de puntos por tramo (1 a 10).",
                AppSettings.Current.Curves.Smooth, v => AppSettings.Current.Curves.Smooth = v, RunSmooth);
        }

        // ------------------------------------------------------------------ discretizar

        internal static string RunDiscretize(Database db, ObjectId[] ids, CurveDiscretizeOptions o)
        {
            int added = 0, n, skipped;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var src = CurveService.Read(tr, ids, out skipped);
                n = CurveService.Update(tr, db, src, l => { var r = CurveDiscretize.Apply(l, o.Interval, out int a); added += a; return r; }, o.KeepOriginals);
                tr.Commit();
            }
            return n + " polilíneas discretizadas cada " + F(o.Interval) + " m: " + added + " vértices añadidos." + Skipped(skipped);
        }

        [CommandMethod("ITCP", "ITCVDISCRETIZAR", CommandFlags.Modal)]
        public void DiscretizeCmd()
        {
            OneByOne("Discretizar curvas", "Coloca vértices cada intervalo en rectas y en arcos; los arcos pasan a ser tramos rectos.",
                AppSettings.Current.Curves.Discretize, v => AppSettings.Current.Curves.Discretize = v, RunDiscretize);
        }

        // ------------------------------------------------------------------ unir

        internal static string RunJoin(Database db, ObjectId[] ids, CurveJoinSettings o)
        {
            int skipped, created; CurveReport rep;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var src = CurveService.Read(tr, ids, out skipped);
                if (src.Count == 0) throw new InvalidOperationException("No hay polilíneas que unir.");
                var res = CurveJoin.Apply(src.Select(s => s.Line).ToList(), new CurveJoinOptions
                {
                    Tolerance = o.Tolerance, InsertMidVertex = o.InsertMidVertex, RemoveEndVertices = o.RemoveEndVertices,
                    ConsiderLayer = o.ConsiderLayer, ConsiderZ = o.ConsiderZ, ZTolerance = o.ZTolerance
                }, out rep);
                created = CurveService.Replace(tr, db, src, res, o.KeepOriginals);
                CurveService.Mark(tr, db, rep.Marks, Math.Max(1, o.Tolerance * 5));
                tr.Commit();
            }
            return rep.Joined + " uniones realizadas (" + created + " polilíneas nuevas)" + (rep.Unjoined > 0 ? "; " + rep.Unjoined + " extremos con distinta cota marcados en la capa CV-ERRORES" : "") + "." + Skipped(skipped);
        }

        [CommandMethod("ITCP", "ITCVUNIR", CommandFlags.Modal)]
        public void JoinCmd()
        {
            OneByOne("Unir curvas", "Une los extremos más cercanos dentro de la tolerancia y repite hasta que no quede ningún par. Una polilínea no se une consigo misma. Los extremos con distinta cota se marcan en la capa CV-ERRORES.",
                AppSettings.Current.Curves.Join, v => AppSettings.Current.Curves.Join = v, RunJoin);
        }

        // ------------------------------------------------------------------ partir

        internal static string RunSplit(Database db, ObjectId[] ids, ObjectId reference, CurveSplitOptions o)
        {
            int skipped, cut, created;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var src = CurveService.Read(tr, ids.Where(i => i != reference), out skipped);
                var refs = CurveService.Read(tr, new[] { reference }, out int sk2);
                if (refs.Count == 0) throw new InvalidOperationException("La referencia no es una polilínea válida.");
                if (src.Count == 0) throw new InvalidOperationException("No hay polilíneas que partir.");
                var res = CurveSplit.Apply(src.Select(s => s.Line).ToList(), refs[0].Line, out cut);
                created = CurveService.Replace(tr, db, src, res, o.KeepOriginals);
                tr.Commit();
            }
            return cut + " cruces con la referencia: " + created + " polilíneas nuevas." + Skipped(skipped);
        }

        [CommandMethod("ITCP", "ITCVPARTIR", CommandFlags.Modal)]
        public void SplitCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var ids = CurveService.Pick("Designe las polilíneas que se parten: "); if (ids == null) return;
                var rf = CurveService.Pick("Designe la polilínea de referencia (por donde se parte): "); if (rf == null) return;
                var opt = AppSettings.Current.Curves.Split;
                if (!OptionsForm.Edit("Partir curvas", ref opt, "Cada cruce con la polilínea de referencia parte la polilínea en dos; el vértice de cruce queda en las dos y lleva la cota interpolada.")) return;
                AppSettings.Current.Curves.Split = opt; AppSettings.Save();
                Done(RunSplit(db, ids, rf[0], opt));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ recortar

        internal static string RunClip(Database db, ObjectId[] ids, List<IList<XYZ>> rings, CurveClipOptions o)
        {
            int skipped, created;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var src = CurveService.Read(tr, ids, out skipped);
                if (src.Count == 0) throw new InvalidOperationException("No hay polilíneas que recortar.");
                var res = CurveClip.Apply(src.Select(s => s.Line).ToList(), rings, o.Zone == ZonaRecorte.Interior);
                created = CurveService.Replace(tr, db, src, res, o.KeepOriginals);
                tr.Commit();
            }
            return "Recorte hecho (se borra el " + (o.Zone == ZonaRecorte.Interior ? "interior" : "exterior") + "): " + created + " polilíneas nuevas." + Skipped(skipped);
        }

        [CommandMethod("ITCP", "ITCVRECORTAR", CommandFlags.Modal)]
        public void ClipCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var ids = CurveService.Pick("Designe las polilíneas que se recortan: "); if (ids == null) return;
                var rings = GridService.PickRings("Designe las polilíneas cerradas del borde: "); if (rings == null) return;
                var opt = AppSettings.Current.Curves.Clip;
                if (!OptionsForm.Edit("Recortar curvas", ref opt, "Corta cada polilínea en su cruce exacto con el borde y borra lo que queda dentro o fuera. Los bordes interiores del borde son islas (regla par-impar).")) return;
                AppSettings.Current.Curves.Clip = opt; AppSettings.Save();
                Done(RunClip(db, ids, rings, opt));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ separar

        internal static string RunSeparate(Database db, ObjectId[] ids, CurveSeparateOptions o)
        {
            int major = 0, normal = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, o.NormalLayer, 8);
                CadUtil.EnsureLayer(tr, db, o.MajorLayer, 1);
                foreach (var id in ids)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Curve;
                    if (!(e is Polyline || e is Polyline2d || e is Polyline3d)) continue;
                    double z = e.StartPoint.Z;
                    bool isMajor = CurveContourTools.IsMajor(z, o.Multiple, o.Tolerance);
                    e.UpgradeOpen();
                    e.Layer = CadUtil.CleanSymbolName(isMajor ? o.MajorLayer : o.NormalLayer);
                    if (isMajor) major++; else normal++;
                }
                tr.Commit();
            }
            return major + " curvas directoras (" + o.MajorLayer + ") y " + normal + " normales (" + o.NormalLayer + ") con múltiplo " + F(o.Multiple) + " m.";
        }

        [CommandMethod("ITCP", "ITCVSEPARAR", CommandFlags.Modal)]
        public void SeparateCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var ids = CurveService.Pick("Designe las curvas de nivel: "); if (ids == null) return;
                var opt = AppSettings.Current.Curves.Separate;
                if (!OptionsForm.Edit("Separar normales y directoras", ref opt, "Pasa cada curva a la capa de directoras o de normales según su cota (la del primer vértice).")) return;
                AppSettings.Current.Curves.Separate = opt; AppSettings.Save();
                Done(RunSeparate(db, ids, opt));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ cota

        /// <summary>Cambia la cota de las polilíneas completas (<c>Completa</c>) o de los vértices más cercanos a los puntos dados.</summary>
        internal static string RunElevation(Database db, ObjectId[] ids, CurveElevationOptions o, Point3d[] picks)
        {
            int skipped, n;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var src = CurveService.Read(tr, ids, out skipped);
                if (src.Count == 0) throw new InvalidOperationException("No hay polilíneas válidas.");
                Func<CurveLine, CurveLine> f;
                if (o.Mode == ModoCotaCurva.Completa) f = l => CurveContourTools.SetAllZ(l, o.Z);
                else
                {
                    var line = src[0].Line;
                    double diag = Diagonal(line), tol = Math.Max(1.0, 0.02 * diag);
                    int[] idx = picks.Select(p => CurveService.NearestVertex(line, p, tol)).ToArray();
                    if (idx.Any(i => i < 0)) throw new ArgumentException("Vértice no encontrado");
                    switch (o.Mode)
                    {
                        case ModoCotaCurva.Vertice: f = l => CurveContourTools.SetVertexZ(l, idx[0], o.Z); break;
                        case ModoCotaCurva.Interpolado: f = l => CurveContourTools.InterpolateVertexZ(l, idx[0]); break;
                        default: f = l => CurveContourTools.InterpolateBetween(l, Math.Min(idx[0], idx[1]), Math.Max(idx[0], idx[1])); break;
                    }
                    src = src.Take(1).ToList();
                }
                n = CurveService.Update(tr, db, src, f, o.KeepOriginals);
                tr.Commit();
            }
            return n + " polilíneas con la cota cambiada (" + o.Mode + ")." + Skipped(skipped);
        }

        static double Diagonal(CurveLine l)
        {
            double x0 = l.Pts.Min(p => p.X), x1 = l.Pts.Max(p => p.X), y0 = l.Pts.Min(p => p.Y), y1 = l.Pts.Max(p => p.Y);
            return Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        }

        [CommandMethod("ITCP", "ITCVCOTA", CommandFlags.Modal)]
        public void ElevationCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var opt = AppSettings.Current.Curves.Elevation;
                if (!OptionsForm.Edit("Cambiar cota de curvas", ref opt, "Cambia la cota de toda la polilínea, de un vértice (dado o interpolado entre sus vecinos) o interpola los vértices entre dos designados. Los vértices se eligen con un clic cercano.")) return;
                AppSettings.Current.Curves.Elevation = opt; AppSettings.Save();
                var ids = CurveService.Pick(opt.Mode == ModoCotaCurva.Completa ? "Designe las polilíneas: " : "Designe la polilínea: "); if (ids == null) return;
                var picks = new List<Point3d>();
                int need = opt.Mode == ModoCotaCurva.Completa ? 0 : opt.Mode == ModoCotaCurva.EntreVertices ? 2 : 1;
                for (int i = 0; i < need; i++)
                {
                    if (!Prompts.Point(need == 2 ? (i == 0 ? "Primer vértice: " : "Segundo vértice: ") : "Vértice: ", out var p)) return;
                    picks.Add(p);
                }
                Done(RunElevation(db, ids, opt, picks.ToArray()));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ elevar a las curvas

        internal static string RunElevate(Database db, ObjectId[] ids, ObjectId[] contourIds, CurveElevateOptions o)
        {
            int skipped, n, crossings = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var src = CurveService.Read(tr, ids.Where(i => !contourIds.Contains(i)), out skipped);
                var cs = CurveService.Read(tr, contourIds, out int sk2).Select(c => c.Line).ToList();
                if (src.Count == 0) throw new InvalidOperationException("No hay polilíneas que elevar.");
                if (cs.Count == 0) throw new InvalidOperationException("No hay curvas de nivel válidas.");
                n = CurveService.Update(tr, db, src, l => { var r = CurveContourTools.ElevateToContours(l, cs, out int c); crossings += c; return r; }, o.KeepOriginals);
                tr.Commit();
            }
            return n + " polilíneas elevadas con " + crossings + " cruces con las curvas." + Skipped(skipped);
        }

        [CommandMethod("ITCP", "ITCVELEVAR", CommandFlags.Modal)]
        public void ElevateCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var ids = CurveService.Pick("Designe las polilíneas que se elevan: "); if (ids == null) return;
                var cs = CurveService.Pick("Designe las curvas de nivel de referencia: "); if (cs == null) return;
                var opt = AppSettings.Current.Curves.Elevate;
                if (!OptionsForm.Edit("Elevar polilíneas a las curvas", ref opt, "Añade un vértice en cada cruce con una curva de nivel, con la cota de la curva; los vértices originales sin cota la reciben interpolada entre los cruces.")) return;
                AppSettings.Current.Curves.Elevate = opt; AppSettings.Save();
                Done(RunElevate(db, ids, cs, opt));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ interpolar

        internal static string RunInterpolate(Database db, ObjectId a, ObjectId b, CurveInterpolateOptions o)
        {
            int created;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var src = CurveService.Read(tr, new[] { a, b }, out int skipped);
                if (src.Count < 2) throw new InvalidOperationException("Las dos curvas deben ser polilíneas válidas.");
                var res = CurveInterpolate.Apply(src[0].Line, src[1].Line, o.Count);
                foreach (var r in res) r.Layer = src[0].Line.Layer;
                created = CurveService.Replace(tr, db, src.Take(1).ToList(), res, true);   // las dos curvas originales se conservan
                tr.Commit();
            }
            return created + " curvas interpoladas.";
        }

        [CommandMethod("ITCP", "ITCVINTERPOLAR", CommandFlags.Modal)]
        public void InterpolateCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var a = CurveService.Pick("Designe la primera curva: "); if (a == null) return;
                var b = CurveService.Pick("Designe la segunda curva: "); if (b == null) return;
                var opt = AppSettings.Current.Curves.Interpolate;
                if (!OptionsForm.Edit("Interpolar curvas", ref opt, "Crea curvas intermedias equidistantes entre dos curvas, por casado de vértices; ambas deben ser abiertas o cerradas y de distinta cota.")) return;
                AppSettings.Current.Curves.Interpolate = opt; AppSettings.Save();
                Done(RunInterpolate(db, a[0], b[0], opt));
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
