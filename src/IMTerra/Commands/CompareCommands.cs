using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.CompareCommands))]

namespace IMTerra.Commands
{
    /// <summary>Superficies del trabajo y comparación de superficies en perfiles (spec 042).</summary>
    public class CompareCommands
    {
        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is System.IO.IOException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        /// <summary>Conjunto del dibujo activo, con los avisos de lectura en la línea de comandos.</summary>
        internal static SurfaceSet LoadSet()
        {
            var w = new List<string>();
            var set = SurfaceSetService.Load(CadUtil.Doc.Database, w);
            foreach (string m in w.Take(5)) CadUtil.Msg("  " + m);
            return set;
        }

        internal static void SaveSet(SurfaceSet set)
        {
            using (CadUtil.Doc.LockDocument()) SurfaceSetService.Save(CadUtil.Doc.Database, set);
        }

        static string Warn(List<string> w) { return w.Count == 0 ? "" : "\n** " + string.Join("\n** ", w.Distinct().Take(8)) + (w.Distinct().Count() > 8 ? "\n** …" : ""); }

        static CrossDrawOptions CoreDraw(CompareCadOptions o)
        {
            var c = new CrossDrawOptions { HScale = o.HScale, VScale = o.VScale, TextHeight = o.TextHeight, Guitar = o.Guitar, Title = o.Title ?? "" };
            if (o.Rows > 0) c.Rows = o.Rows;
            if (o.Columns > 0) c.Columns = o.Columns;
            return c;
        }

        static string Plural(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }

        /// <summary>
        /// Compara las superficies visibles del conjunto sobre <paramref name="axis"/>: muestreo común, <c>.TRA</c> por superficie, áreas y volúmenes contra la de referencia y
        /// dibujo de los transversales superpuestos con relleno y leyenda en <paramref name="origin"/>. Devuelve el resumen; <paramref name="table"/> es el listado para la ventana.
        /// </summary>
        internal static string Run(CompareCadOptions o, PlanAxis axis, string axisPath, XYZ origin, out ListingTable table)
        {
            table = null;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var db = CadUtil.Doc.Database;
            var set = LoadSet();
            var vis = set.Items.Where(s => s.Visible).ToList();
            if (vis.Count == 0) throw new InvalidOperationException("No hay superficies visibles en el conjunto: defínalas con ITSUPCONJUNTO.");
            int refIdx = 0;
            if (!string.IsNullOrWhiteSpace(o.Reference))
            {
                refIdx = vis.FindIndex(s => string.Equals(s.Name, o.Reference.Trim(), StringComparison.OrdinalIgnoreCase));
                if (refIdx < 0) throw new InvalidOperationException("La superficie de referencia «" + o.Reference.Trim() + "» no está entre las visibles del conjunto.");
            }
            var surfaces = SurfaceSetService.ResolveAll(db, vis);
            var names = vis.Select(s => s.Name).ToList();
            var gen = new CrossGenOptions
            {
                Left = o.Left, Right = o.Right, Ends = CrossEnds.Cut,
                Sampling = new CrossSamplerOptions { PkStart = o.PkStart <= 0 ? axis.StartPk : o.PkStart, PkEnd = o.PkEnd <= 0 ? axis.EndPk : o.PkEnd, Interval = o.Interval, CurveInterval = o.CurveInterval, Singular = o.Singular }
            };
            var sample = CompareSampling.Sample(axis, names, surfaces, gen, o.CommonOnly);
            var warnings = new List<string>(sample.Warnings);
            if (sample.CommonPks.Count == 0) throw new InvalidOperationException("No hay ningún perfil: las superficies no tienen P.K. en común sobre esta línea.");
            var sb = new System.Text.StringBuilder();
            sb.Append("Comparación de ").Append(Plural(vis.Count, "superficie", "superficies")).Append(" en ").Append(sample.CommonPks.Count).Append(" perfiles de «").Append(axis.Name).Append("» (referencia «").Append(names[refIdx]).Append("»).");

            // ficheros .TRA de cada superficie (D-3)
            string traRef = "", traFolder = null; List<string> traFiles = null;
            if (o.WriteFiles)
            {
                string folder = !string.IsNullOrWhiteSpace(o.OutputFolder) ? o.OutputFolder.Trim()
                    : !string.IsNullOrWhiteSpace(axisPath) && System.IO.File.Exists(axisPath) ? System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(axisPath))
                    : !string.IsNullOrWhiteSpace(db.Filename) && System.IO.File.Exists(db.Filename) ? System.IO.Path.GetDirectoryName(db.Filename) : System.IO.Path.GetTempPath();
                var paths = CompareFiles.WriteTra(sample, folder);
                traRef = paths[refIdx]; traFolder = folder; traFiles = paths.Select(System.IO.Path.GetFileName).ToList();
                sb.Append("\n  ").Append(paths.Count).Append(" ficheros .TRA en ").Append(folder).Append(": ").Append(string.Join(", ", paths.Select(System.IO.Path.GetFileName).Take(4))).Append(paths.Count > 4 ? "…" : "");
            }

            // áreas y volúmenes
            SurfaceComparison cmp = null;
            if (sample.Surfaces.Count >= 2)
            {
                var vo = new CrossVolumeOptions { Method = o.Method == MetodoCubPerfiles.Prismatoides ? CrossVolumeMethod.Prismatoid : CrossVolumeMethod.AverageAreas, CutFactor = o.CutFactor, FillFactor = o.FillFactor, MinArea = o.MinArea };
                cmp = CompareAreas.Compute(sample, refIdx, vo);
                warnings.AddRange(cmp.Warnings);
                table = CompareTables.Table(cmp);
                foreach (var p in cmp.Pairs)
                    sb.Append("\n  «").Append(p.Compared).Append("» frente a «").Append(p.Reference).Append("»: desmonte ").Append(p.Result.TotalCut.ToString("0.000", inv)).Append(" m³, terraplén ").Append(p.Result.TotalFill.ToString("0.000", inv)).Append(" m³ (neto ").Append(p.Result.Net.ToString("0.000", inv)).Append(").");
                if (!string.IsNullOrWhiteSpace(o.CsvFile))
                {
                    string csv = System.IO.Path.GetFullPath(o.CsvFile.Trim());
                    System.IO.File.WriteAllText(csv, CompareTables.Csv(cmp), new System.Text.UTF8Encoding(true));
                    sb.Append("\n  Áreas y volúmenes escritos en ").Append(csv).Append(".");
                }
            }

            var colors = vis.Select(s => s.Color).ToList();
            var core = CoreDraw(o);
            double belowY = origin.Y;   // Y de la esquina superior izquierda del siguiente dibujo (debajo de los transversales si se dibujan)

            // dibujo de los transversales superpuestos
            if (o.Draw != QueComparar.Longitudinal)
            {
                var dop = new CompareDrawOptions { Draw = core, Reference = refIdx, Fill = o.Fill, Legend = o.Legend, Title = string.IsNullOrWhiteSpace(o.Title) ? "Comparación de superficies" : o.Title.Trim() };
                var layout = CrossLayout.Build(sample.Surfaces[refIdx].Doc, CoreDraw(o), origin);
                var plan = CompareDraw.Build(sample, colors, dop, origin);
                var link = CrossLink.From(dop.Title, traRef, axisPath ?? "", layout, core, origin);
                List<string> dw;
                using (CadUtil.Doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pks = layout.Cells.ToDictionary(c => c.Number, c => c.Profile.Pk);
                    var handles = CrossDrawService.Write(tr, db, plan, dop.Title, pks, out dw, core.TextStyle);
                    foreach (var p in link.Profiles) { List<string> hs; if (handles.TryGetValue(p.Number, out hs)) p.Handles.AddRange(hs); }
                    List<string> gen0; if (handles.TryGetValue(0, out gen0)) link.General.AddRange(gen0);
                    CrossDrawService.SaveLink(tr, db, link);
                    var lt = (Autodesk.AutoCAD.DatabaseServices.LayerTable)tr.GetObject(db.LayerTableId, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead);
                    for (int i = 0; i < names.Count; i++)
                        if (lt.Has(names[i]))
                        {
                            var ltr = (Autodesk.AutoCAD.DatabaseServices.LayerTableRecord)tr.GetObject(lt[names[i]], Autodesk.AutoCAD.DatabaseServices.OpenMode.ForWrite);
                            ltr.Color = Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, (short)colors[i]);
                        }
                    tr.Commit();
                }
                warnings.AddRange(dw);
                belowY = origin.Y - layout.Rows * layout.PitchY - 4 * o.TextHeight;
                sb.Append("\n  ").Append(layout.Cells.Count).Append(" perfiles en una matriz de ").Append(layout.Rows).Append(" × ").Append(layout.Columns).Append(" con las superficies superpuestas").Append(o.Fill && cmp != null ? " y el relleno de desmonte y terraplén" : "").Append(".");
            }

            // perfil longitudinal con todas las superficies (RF-8)
            if (o.Draw != QueComparar.Transversales)
            {
                var al = CompareLong.ToAlignment(axis);
                var lo = new LongProfileOptions
                {
                    Exaggeration = o.LongExaggeration, SampleInterval = o.Interval, IncludeBreaks = true, StartPk = axis.StartPk,
                    TextHeight = o.TextHeight, LayerPrefix = "COMPARAR-LONG", LabelInterval = Math.Max(o.Interval * 4, 20)
                };
                var profs = CompareLong.Sample(al, surfaces, o.Interval, true);
                var lay = ProfileDrawer.ComputeLayout(profs, lo);
                if (!lay.Valid) warnings.Add("Ninguna superficie tiene cota a lo largo de la línea: no se dibuja el longitudinal.");
                else
                {
                    var org = new Autodesk.AutoCAD.Geometry.Point3d(origin.X, belowY - lay.Above, 0);
                    int fills = 0;
                    using (CadUtil.Doc.LockDocument())
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        ProfileDrawer.DrawLongitudinal(tr, db, axis.Name, al, names, profs, lo, org, lay, null, names, colors);
                        if (o.Fill && profs.Count >= 2)
                            fills = ProfileDrawer.DrawLongitudinalFill(tr, db, profs, refIdx, null, lo, org, lay, 1, 3, "COMPARAR-LONG");
                        tr.Commit();
                    }
                    sb.Append("\n  Perfil longitudinal de ").Append(Plural(profs.Count, "superficie", "superficies")).Append(" (").Append(al.Length.ToString("0.00", inv)).Append(" m)").Append(fills > 0 ? " con " + Plural(fills, "relleno", "rellenos") + " de desmonte y terraplén" : "").Append(".");
                    if (o.WriteFiles && traFiles != null)
                    {
                        var lons = CompareLong.WriteLon(traFiles, profs, axis.StartPk, axis.Name, traFolder);
                        sb.Append("\n  ").Append(lons.Count).Append(" ficheros .LON en ").Append(traFolder).Append(".");
                    }
                }
            }
            sb.Append(Warn(warnings));
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITCOMPARAR", CommandFlags.Modal)]
        public void CompareCmd()
        {
            try
            {
                var o = AppSettings.Current.Comparar.Compare;
                if (!OptionsForm.Edit("Comparar superficies en perfiles", ref o, "Dibuja en cada transversal las superficies visibles del conjunto (ITSUPCONJUNTO) superpuestas, cada una en su color, con el relleno de desmonte y terraplén frente a la de referencia, la leyenda y la tabla de áreas y volúmenes. Escribe además un .TRA por superficie como el programa de referencia.")) return;
                AppSettings.Current.Comparar.Compare = o;
                PlanAxis axis; string axisPath = "";
                if (o.Line == LineaCorte.DosPuntos)
                {
                    Autodesk.AutoCAD.Geometry.Point3d a, b;
                    if (!Prompts.Point("Primer punto del perfil rápido: ", out a)) return;
                    if (!Prompts.Point("Segundo punto: ", out b, a)) return;
                    axis = CompareLine.FromPoints(a.X, a.Y, b.X, b.Y);
                }
                else
                {
                    axis = StakeCommon.AxisOrPick(o.AxisFile);
                    if (axis == null) return;
                    axisPath = string.IsNullOrWhiteSpace(o.AxisFile) ? "" : System.IO.Path.GetFullPath(o.AxisFile.Trim());
                }
                XYZ origin;
                Autodesk.AutoCAD.Geometry.Point3d pt;
                if (Prompts.Point("Origen (esquina superior izquierda) o Intro para la esquina de la vista: ", out pt)) origin = new XYZ(pt.X, pt.Y, 0);
                else origin = CrossDrawCommands.ViewTopLeftPublic();
                ListingTable t;
                CadUtil.Msg(Run(o, axis, axisPath, origin, out t));
                if (t != null) ListingCommands.Deliver(t, AppSettings.Current.Listing, "comparacion_superficies");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITSUPCONJUNTO", CommandFlags.Modal)]
        public void SetCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var set = LoadSet();
                using (var f = new SurfaceSetForm(set, () => { var s = SurfaceManager.Get(db); return s == null ? null : (string.IsNullOrWhiteSpace(s.Name) ? System.IO.Path.GetFileNameWithoutExtension(s.SourcePath ?? "") : s.Name); }))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    var res = f.Result;
                    SaveSet(res);
                    var r = res.Reference();
                    CadUtil.Msg("Superficies del trabajo: " + res.Items.Count + (r != null ? "; referencia «" + r.Name + "»" : "") + ".");
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
