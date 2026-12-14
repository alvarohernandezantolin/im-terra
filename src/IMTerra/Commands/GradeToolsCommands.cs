using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.GradeToolsCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Rasantes ▸ lo que faltaba del menú (spec 063): <i>Analizar Puntos en Perfil</i> (<c>ITRASANALIZAR</c>), <i>Comparar Rasantes</i>
    /// (<c>ITRASCOMPARAR</c>), <i>Copiar Rasante a Terreno</i> (<c>ITRASALON</c>), <i>Adaptar a Longitudinal</i> (<c>ITRASADAPTAR</c>),
    /// <i>Rasante Automática</i> (<c>ITRASAUTO</c>) y <i>Revisar Rasante</i> (<c>ITRASREVISAR</c>). El cálculo está en <c>IMTerra.Core/Grade</c>.
    /// </summary>
    public class GradeToolsCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.###", Inv); }
        static GradeSettings Cfg { get { return AppSettings.Current.Grade; } }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is FormatException || ex is IOException || ex is RoadFormatException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        /// <summary>Rasante de un .RAS (con su nombre de fichero si la rasante no lo trae).</summary>
        internal static GradeLine ReadRas(string path)
        {
            var g = GradeRas.FromDocument(RasFile.Read(path));
            if (string.IsNullOrWhiteSpace(g.Name)) g.Name = Path.GetFileNameWithoutExtension(path);
            return g;
        }

        static string AskRas(string title)
        {
            using (var dlg = new OpenFileDialog { Title = title, Filter = "Rasante de REF (*.ras)|*.ras|Todos los ficheros|*.*" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
        }

        /// <summary>Rasante del dibujo (designada) o de un fichero, según la palabra clave.</summary>
        static GradeLine PickLine(string what, out ObjectId id, out string file)
        {
            id = ObjectId.Null; file = null;
            string k = Prompts.Keyword(what + ": ", "Dibujo", "Dibujo", "Fichero");
            if (k == null) return null;
            if (k == "Fichero")
            {
                file = AskRas(what);
                return file == null ? null : ReadRas(file);
            }
            var ids = Prompts.Select("Designe la rasante: ", "LWPOLYLINE");
            if (ids == null || ids.Length == 0) return null;
            id = ids[0];
            using (var tr = CadUtil.Doc.Database.TransactionManager.StartTransaction())
            {
                ProfileFrame frame; string warn;
                var g = GradeService.Load(tr, id, out frame, out warn);
                tr.Commit();
                if (warn != null) CadUtil.Msg("** " + warn);
                return g;
            }
        }

        static void ShowListing(ListingTable t, string title)
        {
            var o = AppSettings.Current.Listing;
            ListingTable draw = null;
            using (var f = new ListingForm(new[] { t }, o, title))
            {
                AcApp.ShowModalDialog(null, f, false);
                if (f.DrawTableRequested) draw = f.SelectedTable;
            }
            if (draw != null) ListingCommands.DrawTable(draw, o);
        }

        // ------------------------------------------------------------------ Analizar Puntos en Perfil

        /// <summary>Rasante, marco y terreno de una rasante dibujada o del terreno de un perfil más un .RAS.</summary>
        internal static GradeLine LoadForProfile(Database db, ObjectId id, string rasFile, out ProfileFrame frame, out Func<double, double> ground)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                GradeLine g;
                ProfileDrawer.ProfileData prof;
                if (GradeService.IsGrade(tr, id))
                {
                    string warn;
                    g = GradeService.Load(tr, id, out frame, out warn);
                    if (warn != null) CadUtil.Msg("** " + warn);
                    prof = GradeService.ProfileOf(tr, db, id, frame);
                }
                else
                {
                    prof = GradeCommands.ProfileAt(tr, id);
                    if (string.IsNullOrWhiteSpace(rasFile)) throw new InvalidOperationException("Indique el fichero .RAS de la rasante.");
                    g = ReadRas(rasFile);
                    frame = prof.Frame;
                }
                ground = prof.TerrainId.IsNull ? (pk => double.NaN) : GradeService.GroundOf(tr, prof);
                tr.Commit();
                return g;
            }
        }

        /// <summary>Rutina de la orden y de la sonda: filas, avisos y el mensaje.</summary>
        internal static string RunAnalyze(GradeLine g, Func<double, double> ground, IList<double> pks, out List<GradeAnalysisRow> rows)
        {
            var warn = new List<string>();
            rows = GradeAnalysis.Rows(g, ground, pks, warn);
            var sb = new StringBuilder("Analizar puntos en «" + g.Name + "»: " + rows.Count + " PK (cota roja = terreno − rasante).");
            foreach (var w in warn.Take(6)) sb.Append("\n  · ").Append(w);
            if (warn.Count > 6) sb.Append("\n  · … y ").Append(warn.Count - 6).Append(" avisos más.");
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITRASANALIZAR", CommandFlags.Modal)]
        public void AnalyzeCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var ids = Prompts.Select("Designe la rasante del perfil (o el terreno del perfil, para analizar un .RAS): ", "LWPOLYLINE,POLYLINE");
                if (ids == null || ids.Length == 0) return;
                string ras = null;
                using (var tr = db.TransactionManager.StartTransaction()) { if (!GradeService.IsGrade(tr, ids[0])) { ras = AskRas("Fichero de Rasante"); if (ras == null) return; } tr.Commit(); }
                ProfileFrame frame; Func<double, double> ground;
                var g = LoadForProfile(db, ids[0], ras, out frame, out ground);
                var o = Cfg.Analyze;
                var pks = new List<double>();
                while (true)
                {
                    using (var f = new GradeAnalyzeForm(pks, g.StartPk, g.EndPk, o))
                    {
                        var res = AcApp.ShowModalDialog(null, f, false);
                        pks = f.Pks.ToList();
                        o.UseInterval = f.UseInterval; if (f.Interval > 0) o.Interval = f.Interval;
                        if (f.PickRequested)
                        {
                            Point3d p;
                            if (Prompts.Point("Designe el PK sobre el perfil: ", out p))
                            {
                                double pk, z; frame.FromDrawing(p.X, p.Y, out pk, out z);
                                if (pk >= g.StartPk - 1e-6 && pk <= g.EndPk + 1e-6) pks.Add(pk); else CadUtil.Msg("** El punto está fuera de la rasante (PK " + F(pk) + ").");
                            }
                            continue;
                        }
                        if (res != DialogResult.OK) { AppSettings.Save(); return; }
                    }
                    break;
                }
                Cfg.Analyze = o;
                var all = GradeAnalysis.PkList(pks, g.StartPk, g.EndPk, o.UseInterval ? o.Interval : 0, null);
                List<GradeAnalysisRow> rows;
                CadUtil.Msg(RunAnalyze(g, ground, all, out rows));
                ShowListing(GradeAnalysis.ToTable(rows), "Listado de Puntos en Perfil");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Comparar Rasantes

        static List<double> ParseList(string text)
        {
            return GradeAnalysis.ReadPks((text ?? "").Replace(";", "\n").Replace(" ", "\n"));
        }

        internal static List<GradeCompareRow> RunCompare(GradeLine a, GradeLine b, GradeCompareCadOptions o)
        {
            bool whole = o.Start == 0 && o.End == 0;
            return GradeCompare.Rows(a, b, new GradeCompareOptions
            {
                Start = whole ? a.StartPk : o.Start, End = whole ? a.EndPk : o.End, Vertices = o.Vertices,
                Interval = o.UseInterval ? o.Interval : 0, Distances = ParseList(o.Distances)
            });
        }

        [CommandMethod("ITCP", "ITRASCOMPARAR", CommandFlags.Modal)]
        public void CompareCmd()
        {
            try
            {
                var o = Cfg.Compare;
                if (!OptionsForm.Edit("Comparación de Rasantes", ref o, "Compara dos rasantes (del dibujo o .RAS): cota de cada una y diferencia 1 − 2 en los vértices, a intervalo y en los PK dados, como el programa de referencia.")) return;
                Cfg.Compare = o;
                var lines = new GradeLine[2];
                for (int k = 0; k < 2; k++)
                {
                    string file = k == 0 ? o.File1 : o.File2;
                    if (!string.IsNullOrWhiteSpace(file)) { lines[k] = ReadRas(file.Trim()); continue; }
                    var ids = Prompts.Select("Designe la rasante " + (k + 1) + ": ", "LWPOLYLINE");
                    if (ids == null || ids.Length == 0) return;
                    using (var tr = CadUtil.Doc.Database.TransactionManager.StartTransaction())
                    {
                        ProfileFrame fr; string w;
                        lines[k] = GradeService.Load(tr, ids[0], out fr, out w);
                        tr.Commit();
                    }
                }
                var rows = RunCompare(lines[0], lines[1], o);
                CadUtil.Msg("Comparación de «" + lines[0].Name + "» y «" + lines[1].Name + "»: " + rows.Count + " cortes; mayor diferencia " + F(rows.Where(r => !double.IsNaN(r.Diff)).Select(r => Math.Abs(r.Diff)).DefaultIfEmpty(0).Max()) + " m.");
                ShowListing(GradeCompare.ToTable(rows, lines[0].Name, lines[1].Name), "Comparación de Rasantes");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Copiar Rasante a Terreno

        internal static string RunToLon(GradeLine g, GradeToLonOptions o)
        {
            if (string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .LON.");
            string path = o.File.Trim();
            if (File.Exists(path) && !o.Overwrite) throw new IOException("El fichero " + path + " ya existe (marque «Sobrescribir»).");
            bool whole = o.Start == 0 && o.End == 0;
            var pts = GradeToLon.Points(g, whole ? g.StartPk : o.Start, whole ? g.EndPk : o.End, o.Interval);
            File.WriteAllText(path, GradeToLon.ToText(pts), Encoding.ASCII);
            return "Rasante «" + g.Name + "» copiada a terreno: " + pts.Count + " puntos en " + path + " (" + pts.Count(p => p.Code.Length > 0) + " singulares).";
        }

        [CommandMethod("ITCP", "ITRASALON", CommandFlags.Modal)]
        public void ToLonCmd()
        {
            try
            {
                ObjectId id; string file;
                var g = PickLine("Rasante", out id, out file);
                if (g == null) return;
                var o = Cfg.ToLon;
                if (!OptionsForm.Edit("Copiar Rasante a Terreno", ref o, "Escribe la rasante como perfil longitudinal .LON: un punto cada intervalo en todo el tramo, más vértices (V.) y tangencias (T.E., T.S.), con el formato de el programa de referencia.")) return;
                Cfg.ToLon = o;
                CadUtil.Msg(RunToLon(g, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Adaptar a Longitudinal

        internal static string RunAdapt(Database db, ObjectId gradeId, double pk1, double pk2, string rasFile, out ObjectId created)
        {
            var sb = new StringBuilder();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ProfileFrame frame; string warn;
                var g = GradeService.Load(tr, gradeId, out frame, out warn);
                if (warn != null) sb.Append("** ").Append(warn).Append("\n");
                var prof = GradeService.ProfileOf(tr, db, gradeId, frame);
                if (prof.TerrainId.IsNull) throw new InvalidOperationException("No se encuentra el terreno del perfil de la rasante.");
                var tp = GradeService.TerrainPoints(tr, prof);
                var warnings = new List<string>();
                var ng = GradeAdapt.Adapt(g, tp.Select(p => p.Dist + prof.Frame.Pk0).ToList(), tp.Select(p => p.Z).ToList(), Math.Min(pk1, pk2), Math.Max(pk1, pk2), warnings);
                string layer = ((Entity)tr.GetObject(gradeId, OpenMode.ForRead)).Layer;
                bool labels = GradeCommands.HasLabels(tr, db, gradeId);
                GradeService.Erase(tr, db, gradeId);
                created = GradeService.Draw(tr, db, ng, prof, layer, labels);
                tr.Commit();
                sb.Append("Rasante «").Append(ng.Name).Append("» adaptada al terreno entre PK ").Append(F(Math.Min(pk1, pk2))).Append(" y ").Append(F(Math.Max(pk1, pk2)))
                  .Append(": ").Append(ng.Vertices.Count).Append(" vértices.");
                foreach (var w in warnings.Take(6)) sb.Append("\n  · ").Append(w);
                if (!string.IsNullOrWhiteSpace(rasFile))
                {
                    RasFile.Write(GradeRas.ToDocument(ng), rasFile.Trim(), true);
                    sb.Append("\nGuardada también en ").Append(rasFile.Trim()).Append(".");
                }
            }
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITRASADAPTAR", CommandFlags.Modal)]
        public void AdaptCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Adapt;
                if (!OptionsForm.Edit("Adaptar a Longitudinal", ref o, "Entre dos PK, la rasante pasa a ser el terreno del perfil (sus puntos, sin acuerdos); fuera se conservan los vértices y los acuerdos.")) return;
                Cfg.Adapt = o;
                var ids = Prompts.Select("Designe la rasante: ", "LWPOLYLINE");
                if (ids == null || ids.Length == 0) return;
                double pk1 = o.Pk1, pk2 = o.Pk2;
                if (o.Designate)
                {
                    ProfileFrame frame;
                    using (var tr = db.TransactionManager.StartTransaction()) { string w; GradeService.Load(tr, ids[0], out frame, out w); tr.Commit(); }
                    Point3d a, b; double z;
                    if (!Prompts.Point("Designe el PK inicial sobre el perfil: ", out a)) return;
                    if (!Prompts.Point("Designe el PK final sobre el perfil: ", out b, a)) return;
                    frame.FromDrawing(a.X, a.Y, out pk1, out z); frame.FromDrawing(b.X, b.Y, out pk2, out z);
                }
                if (!string.IsNullOrWhiteSpace(o.File) && File.Exists(o.File.Trim()) && !Prompts.YesNo("El fichero " + o.File.Trim() + " ya existe. ¿Reescribirlo?", false)) o.File = "";
                ObjectId created;
                CadUtil.Msg(RunAdapt(db, ids[0], pk1, pk2, o.File, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Rasante Automática

        /// <summary>Propone los extremos del cuadro con el terreno del perfil.</summary>
        internal static void AutoDefaults(Database db, ObjectId terrainId, GradeAutoOptions o, out List<double> pks, out List<double> zs)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var prof = GradeCommands.ProfileAt(tr, terrainId);
                var tp = GradeService.TerrainPoints(tr, prof);
                tr.Commit();
                if (tp.Count < 2) throw new InvalidOperationException("El terreno del perfil no tiene puntos.");
                pks = tp.Select(p => p.Dist + prof.Frame.Pk0).ToList(); zs = tp.Select(p => p.Z).ToList();
                o.PkStart = pks[0]; o.PkEnd = pks[pks.Count - 1]; o.ElevationStart = zs[0]; o.ElevationEnd = zs[zs.Count - 1];
            }
        }

        internal static GradeAutoReport RunAuto(List<double> pks, List<double> zs, GradeAutoOptions o)
        {
            var rep = GradeAuto.Run(pks, zs, new GradeAutoRequest
            {
                PkStart = o.PkStart, PkEnd = o.PkEnd, ElevationStart = o.ElevationStart, ElevationEnd = o.ElevationEnd,
                MaxDifference = o.MaxDifference, MaxSlopePercent = o.MaxSlope, MinTangent = o.MinTangent
            });
            rep.Line.Name = string.IsNullOrWhiteSpace(o.Name) ? "Automática" : o.Name.Trim();
            return rep;
        }

        internal static ObjectId PlaceAuto(Database db, ObjectId terrainId, GradeAutoReport rep, GradeAutoOptions o)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var prof = GradeCommands.ProfileAt(tr, terrainId);
                var id = GradeCommands.Place(tr, db, rep.Line, prof, o.Layer, true, o.Guitar);
                tr.Commit();
                return id;
            }
        }

        [CommandMethod("ITCP", "ITRASAUTO", CommandFlags.Modal)]
        public void AutoCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var ids = Prompts.Select("Seleccione terreno del perfil longitudinal: ", "LWPOLYLINE,POLYLINE");
                if (ids == null || ids.Length == 0) return;
                var o = Cfg.Auto;
                List<double> pks, zs;
                AutoDefaults(db, ids[0], o, out pks, out zs);
                if (!OptionsForm.Edit("Rasante Automática", ref o, "Propone una rasante ajustada al terreno del perfil con la diferencia, la pendiente y la tangente pedidas; informa de lo que no se cumple y pregunta si se dibuja.")) return;
                Cfg.Auto = o;
                var rep = RunAuto(pks, zs, o);
                CadUtil.Msg("Solución encontrada:\n" + rep.Summary());
                if (MessageBox.Show(rep.Summary() + "\n\n¿Continuar?", "Rasante Automática", MessageBoxButtons.YesNo, rep.Failures.Count == 0 ? MessageBoxIcon.Question : MessageBoxIcon.Warning) != DialogResult.Yes) { AppSettings.Save(); return; }
                PlaceAuto(db, ids[0], rep, o);
                CadUtil.Msg("Rasante «" + rep.Line.Name + "» dibujada: " + rep.Line.Vertices.Count + " vértices.");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Revisar Rasante

        /// <summary>Sustituye la rasante dibujada por otra en el mismo perfil, con la misma capa y rótulos.</summary>
        internal static ObjectId Redraw(Database db, ObjectId gradeId, GradeLine ng)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ProfileFrame frame; string warn;
                GradeService.Load(tr, gradeId, out frame, out warn);
                var prof = GradeService.ProfileOf(tr, db, gradeId, frame);
                string layer = ((Entity)tr.GetObject(gradeId, OpenMode.ForRead)).Layer;
                bool labels = GradeCommands.HasLabels(tr, db, gradeId);
                GradeService.Erase(tr, db, gradeId);
                var id = GradeService.Draw(tr, db, ng, prof, layer, labels);
                tr.Commit();
                return id;
            }
        }

        [CommandMethod("ITCP", "ITRASREVISAR", CommandFlags.Modal)]
        public void ReviewCmd()
        {
            try
            {
                ObjectId id; string file;
                var g = PickLine("Rasante a revisar", out id, out file);
                if (g == null) return;
                GradeLine result = null;
                using (var f = new GradeEntryForm(g, string.IsNullOrEmpty(g.Name) ? "Rasante" : g.Name))
                {
                    if (AcApp.ShowModalDialog(null, f, false) == DialogResult.OK && f.Modified) result = f.Result;
                }
                if (result == null) { CadUtil.Msg("Rasante sin cambios."); return; }
                if (!id.IsNull) { Redraw(CadUtil.Doc.Database, id, result); CadUtil.Msg("Rasante «" + result.Name + "» sustituida: " + result.Vertices.Count + " vértices."); }
                else { RasFile.Write(GradeRas.ToDocument(result), file, true); CadUtil.Msg("Rasante guardada en " + file + " (" + result.Vertices.Count + " vértices)."); }
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
