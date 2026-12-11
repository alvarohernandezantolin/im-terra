using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.LonToolsCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Longitudinales ▸ ficheros <c>.LON</c> (spec 064a): <i>Editar</i> (<c>ITPEREDITAR</c>), <i>Mezclar Longitudinales</i> (<c>ITPERMEZCLAR</c>),
    /// <i>Mezclar con Transversales</i> (<c>ITPERMEZCLATRA</c>), <i>Comparación de Perfiles</i> (<c>ITPERCOMPARAR</c>), <i>Convertir de Transversales</i>
    /// (<c>ITPERDETRA</c>), <i>Convertir un PK de Transversales</i> (<c>ITPERPKTRA</c>), <i>Entrada de Perfil</i> (<c>ITPERENTRADA</c>), <i>Obtener Perfil por
    /// Regresión</i> (<c>ITPERREGRESION</c>) y <i>Convertir Perfil de Dibujo</i> (<c>ITPERDEDIBUJO</c>). El cálculo está en <c>IMTerra.Core/LongProfile</c>.
    /// </summary>
    public class LonToolsCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.###", Inv); }
        static LonToolsSettings Cfg { get { return AppSettings.Current.Longitudinales; } }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is FormatException || ex is IOException || ex is RoadFormatException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static string Existing(string file, string what)
        {
            if (string.IsNullOrWhiteSpace(file)) throw new FormatException("Indique el " + what + ".");
            string p = Path.GetFullPath(file.Trim());
            if (!File.Exists(p)) throw new FileNotFoundException("No existe el " + what + ": " + p, p);
            return p;
        }

        static string Output(string file)
        {
            if (string.IsNullOrWhiteSpace(file)) throw new FormatException("Indique el fichero .LON de salida.");
            string p = file.Trim();
            if (!p.EndsWith(".lon", StringComparison.OrdinalIgnoreCase)) p += ".LON";
            return Path.GetFullPath(p);
        }

        /// <summary>Si el fichero existe, pregunta si se sustituye (la orden se cancela si no).</summary>
        static bool ConfirmOverwrite(string path)
        {
            if (!File.Exists(path)) return true;
            return MessageBox.Show(Path.GetFileName(path) + " ya existe. ¿Desea reemplazarlo?", "IM-Terra", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        static string AskLonSave(string title)
        {
            using (var dlg = new SaveFileDialog { Title = title, Filter = "Perfil longitudinal de REF (*.LON)|*.LON", DefaultExt = "LON", OverwritePrompt = false })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
        }

        static List<double> ParseList(string text)
        {
            var res = new List<double>();
            foreach (string s in (text ?? "").Split(new[] { ' ', ';', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                double v;
                if (!double.TryParse(s.Replace(',', '.'), NumberStyles.Float, Inv, out v)) throw new FormatException("PK no válido: «" + s + "».");
                res.Add(v);
            }
            return res;
        }

        static string Saved(LonDocument doc, string path)
        {
            string bak = LonEdit.Save(doc, path, true);
            return doc.Points.Count + " vértices en " + path + "." + (bak != null ? " Copia en " + bak + "." : "");
        }

        static LonDocument ReadLon(string path, List<string> notes)
        {
            var doc = LonFile.Read(path);
            if (LonEdit.SortIfNeeded(doc) && notes != null) notes.Add(Path.GetFileName(path) + " tenía PK que decrecían; se han ordenado.");
            return doc;
        }

        static string WithNotes(string msg, IEnumerable<string> notes)
        {
            var sb = new StringBuilder(msg);
            foreach (var n in notes ?? Enumerable.Empty<string>()) sb.Append("\n  · ").Append(n);
            return sb.ToString();
        }

        // ------------------------------------------------------------------ Editar (Desplazar P.K., Desplazar Cotas, Invertir)

        internal static string RunEdit(LonEditOptions o)
        {
            string src = Existing(o.SourceFile, "fichero .LON");
            var doc = LonFile.Read(src);
            LonDocument res; string what;
            switch (o.Operation)
            {
                case OperacionLon.DesplazarCotas: res = LonEdit.ShiftElevation(doc, o.Value); what = "Cotas desplazadas " + F(o.Value) + " m"; break;
                case OperacionLon.Invertir: res = LonEdit.Invert(doc); what = "Perfil invertido"; break;
                default: res = LonEdit.ShiftPk(doc, o.Value); what = "PK desplazados (inicial " + F(doc.Points[0].Pk) + " → " + F(o.Value) + ")"; break;
            }
            string target = string.IsNullOrWhiteSpace(o.TargetFile) ? src : Output(o.TargetFile);
            return what + ": " + Saved(res, target);
        }

        [CommandMethod("ITCP", "ITPEREDITAR", CommandFlags.Modal)]
        public void EditCmd()
        {
            try
            {
                var o = Cfg.Edit;
                if (!OptionsForm.Edit("Editar Perfil Longitudinal", ref o, "Desplazar P.K., Desplazar Cotas o Invertir un .LON. Conserva la cabecera y los códigos; si se escribe sobre el mismo fichero, deja una copia .BAK, como el programa de referencia.")) return;
                Cfg.Edit = o;
                AppSettings.Save();
                if (!string.IsNullOrWhiteSpace(o.TargetFile) && !ConfirmOverwrite(Output(o.TargetFile))) return;
                CadUtil.Msg(RunEdit(o));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Mezclar Longitudinales

        internal static string RunMerge(LonMergeOptions o)
        {
            var notes = new List<string>();
            var a = ReadLon(Existing(o.File1, "primer longitudinal"), notes);
            var b = ReadLon(Existing(o.File2, "segundo longitudinal"), notes);
            var m = LonEdit.Merge(a, b);
            return WithNotes("Longitudinales mezclados (" + a.Points.Count + " + " + b.Points.Count + "): " + Saved(m, Output(o.Output)), notes);
        }

        [CommandMethod("ITCP", "ITPERMEZCLAR", CommandFlags.Modal)]
        public void MergeCmd()
        {
            try
            {
                var o = Cfg.Merge;
                if (!OptionsForm.Edit("Mezclar Longitudinales", ref o, "Une los vértices de dos .LON ordenados por PK (los repetidos se conservan, primero el del primer fichero) con la cabecera del primero.")) return;
                Cfg.Merge = o;
                AppSettings.Save();
                if (!ConfirmOverwrite(Output(o.Output))) return;
                CadUtil.Msg(RunMerge(o));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Mezclar con Transversales

        internal static string RunMergeTra(LonMergeTraOptions o)
        {
            var notes = new List<string>();
            string src = Existing(o.LonFile, "fichero .LON");
            var lon = ReadLon(src, notes);
            var tra = TraFile.Read(Existing(o.TraFile, "fichero .TRA"));
            int rep, add;
            var m = LonEdit.MergeTra(lon, tra, notes, out rep, out add);
            string target = string.IsNullOrWhiteSpace(o.TargetFile) ? src : Output(o.TargetFile);
            return WithNotes("Mezclado con " + tra.Profiles.Count + " perfiles transversales: " + rep + " vértices sustituidos y " + add + " añadidos; " + Saved(m, target), notes);
        }

        [CommandMethod("ITCP", "ITPERMEZCLATRA", CommandFlags.Modal)]
        public void MergeTraCmd()
        {
            try
            {
                var o = Cfg.MergeTra;
                if (!OptionsForm.Edit("Mezclar Longitudinal con Transversales", ref o, "En cada PK del .TRA, la cota y el código del vértice del eje sustituyen al vértice del .LON con ese PK o se añaden. Sin salida, se reescribe el .LON con copia .BAK, como el programa de referencia.")) return;
                Cfg.MergeTra = o;
                AppSettings.Save();
                if (!string.IsNullOrWhiteSpace(o.TargetFile) && !ConfirmOverwrite(Output(o.TargetFile))) return;
                CadUtil.Msg(RunMergeTra(o));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Comparación de Perfiles

        internal static List<GradeCompareRow> RunCompare(LonDocument a, LonDocument b, LonCompareCadOptions o)
        {
            bool whole = o.Start == 0 && o.End == 0;
            return LonCompare.Rows(a, b, new GradeCompareOptions
            {
                Start = whole ? a.Points[0].Pk : o.Start, End = whole ? a.Points[a.Points.Count - 1].Pk : o.End, Vertices = o.Vertices,
                Interval = o.UseInterval ? o.Interval : 0, Distances = ParseList(o.Distances)
            });
        }

        [CommandMethod("ITCP", "ITPERCOMPARAR", CommandFlags.Modal)]
        public void CompareCmd()
        {
            try
            {
                var o = Cfg.Compare;
                if (!OptionsForm.Edit("Comparación de Longitudinales", ref o, "Compara dos .LON: cota de cada uno y diferencia 1 − 2 en los vértices, a intervalo y en los PK dados, como el programa de referencia. Fuera de un perfil, su cota queda en blanco.")) return;
                Cfg.Compare = o;
                AppSettings.Save();
                var notes = new List<string>();
                string f1 = Existing(o.File1, "perfil 1"), f2 = Existing(o.File2, "perfil 2");
                var a = ReadLon(f1, notes); var b = ReadLon(f2, notes);
                var rows = RunCompare(a, b, o);
                string n1 = Path.GetFileNameWithoutExtension(f1), n2 = Path.GetFileNameWithoutExtension(f2);
                var diffs = rows.Where(r => !double.IsNaN(r.Diff)).Select(r => Math.Abs(r.Diff)).ToList();
                CadUtil.Msg(WithNotes("Comparación de «" + n1 + "» y «" + n2 + "»: " + rows.Count + " cortes; mayor diferencia " + F(diffs.DefaultIfEmpty(0).Max()) + " m.", notes));
                ShowListing(LonCompare.ToTable(rows, n1, n2), "Comparación de Longitudinales");
            }
            catch (System.Exception ex) { Fail(ex); }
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

        // ------------------------------------------------------------------ Convertir de Transversales y un PK de Transversales

        internal static string RunFromTra(LonFromTraOptions o)
        {
            var tra = TraFile.Read(Existing(o.TraFile, "fichero .TRA"));
            var warn = new List<string>();
            var doc = LonFromTra.AtOffset(tra, o.Offset, warn);
            if (doc.Points.Count == 0) throw new InvalidOperationException("La distancia " + F(o.Offset) + " cae fuera de todos los cortes; no se escribe nada.");
            return WithNotes("Longitudinal a " + F(o.Offset) + " m del eje desde " + tra.Profiles.Count + " perfiles: " + Saved(doc, Output(o.Output)), warn);
        }

        [CommandMethod("ITCP", "ITPERDETRA", CommandFlags.Modal)]
        public void FromTraCmd()
        {
            try
            {
                var o = Cfg.FromTra;
                if (!OptionsForm.Edit("Extraer de Transversales", ref o, "Un vértice por perfil del .TRA con la cota a la distancia a eje dada (0: la del eje), interpolada en cada corte.")) return;
                Cfg.FromTra = o;
                AppSettings.Save();
                if (!ConfirmOverwrite(Output(o.Output))) return;
                CadUtil.Msg(RunFromTra(o));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunPkTra(LonPkTraOptions o)
        {
            var tra = TraFile.Read(Existing(o.TraFile, "fichero .TRA"));
            var doc = LonFromTra.FromSection(tra, o.Pk);
            return "Corte del PK " + F(o.Pk) + " como perfil: " + Saved(doc, Output(o.Output));
        }

        [CommandMethod("ITCP", "ITPERPKTRA", CommandFlags.Modal)]
        public void PkTraCmd()
        {
            try
            {
                var o = Cfg.PkTra;
                if (!OptionsForm.Edit("Convertir un PK de Transversales", ref o, "El corte del PK dado como perfil longitudinal: distancia = desplazamiento − primer desplazamiento, con las cotas y los códigos del corte.")) return;
                Cfg.PkTra = o;
                AppSettings.Save();
                if (!ConfirmOverwrite(Output(o.Output))) return;
                CadUtil.Msg(RunPkTra(o));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Entrada de Perfil

        [CommandMethod("ITCP", "ITPERENTRADA", CommandFlags.Modal)]
        public void EntryCmd()
        {
            try
            {
                string path = AskLonSave("Fichero de Perfil Longitudinal");
                if (path == null) return;
                LonDocument doc = null;
                if (File.Exists(path))
                {
                    if (!ConfirmOverwrite(path)) return;
                    doc = LonFile.Read(path);
                    LonEdit.SortIfNeeded(doc);
                }
                List<LonPoint> pts;
                using (var f = new LonEntryForm(doc == null ? null : doc.Points, Path.GetFileName(path)))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    pts = f.Result;
                }
                if (pts.Count == 0) { CadUtil.Msg("** El perfil no tiene vértices; no se escribe nada."); return; }
                var res = new LonDocument();
                if (doc != null) res.HeaderLines.AddRange(doc.HeaderLines);
                res.Points.AddRange(pts);
                CadUtil.Msg("Entrada de perfil: " + Saved(res, path));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Obtener Perfil por Regresión

        /// <summary>Rutina de la orden y de la sonda: perfil por regresión escrito en <paramref name="outPath"/>.</summary>
        internal static string RunRegression(PlanAxis axis, string axisPath, IList<PointRecord> points, LonRegressionCadOptions o, string outPath)
        {
            bool whole = o.Start == 0 && o.End == 0;
            var opt = new LonRegressionOptions
            {
                Start = whole ? double.NaN : o.Start, End = whole ? double.NaN : o.End, Band = o.Band, Extra = ParseList(o.Extra),
                Extremes = o.Extremes, InterpolateZero = o.InterpolateZero, UseNumber = o.Code == CodigoRegresion.NumeroDelPunto
            };
            var rep = new LonRegressionReport();
            var pts = LonRegression.Build(axis, points, opt, rep);
            var doc = new LonDocument();
            if (!string.IsNullOrWhiteSpace(axisPath)) doc.SetEjePath(axisPath);
            doc.Points.AddRange(pts);
            return WithNotes("Perfil por regresión (" + rep + "): " + Saved(doc, outPath), rep.Warnings);
        }

        [CommandMethod("ITCP", "ITPERREGRESION", CommandFlags.Modal)]
        public void RegressionCmd()
        {
            try
            {
                var o = Cfg.Regression;
                if (!OptionsForm.Edit("Perfil por Regresión", ref o, "Perfil de los puntos próximos al eje, sin triangular: cada punto a menos de la franja a un lado u otro se proyecta y conserva su cota. Extremos, cotas nulas y PK adicionales como dice el manual de el programa de referencia.")) return;
                Cfg.Regression = o;
                AppSettings.Save();
                string axisPath = "";
                PlanAxis axis;
                if (string.IsNullOrWhiteSpace(o.AxisFile)) { axis = CrossCommands.PickAxis(out axisPath); if (axis == null) return; }
                else { axisPath = Path.GetFullPath(o.AxisFile.Trim()); axis = CrossCommands.LoadAxisFile(axisPath); }
                List<PointRecord> pts;
                var db = CadUtil.Doc.Database;
                if (o.Source == OrigenPuntos.Fichero)
                {
                    var errs = new List<string>();
                    string path = Existing(o.PointsFile, "fichero de puntos");
                    pts = PointFile.Read(path, PointFile.Guess(PointFile.ReadLines(path, 200)), errs).Where(p => p.HasZ).ToList();
                }
                else
                {
                    ObjectId[] ids = null;
                    if (o.Source == OrigenPuntos.Designar) { ids = Prompts.Select("Designe los puntos: "); if (ids == null || ids.Length == 0) return; }
                    using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        pts = CrossConvertService.ReadPoints(tr, db, ids);
                        tr.Commit();
                    }
                }
                if (pts.Count == 0) throw new InvalidOperationException("No hay puntos con cota en el origen elegido.");
                string outPath = AskLonSave("Fichero de Perfil Longitudinal");
                if (outPath == null) return;
                CadUtil.Msg(RunRegression(axis, axisPath, pts, o, outPath));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Convertir Perfil de Dibujo

        /// <summary>Vértices y marco (null si es una polilínea suelta) de la polilínea designada.</summary>
        internal static List<XYZ> ReadDrawn(Database db, ObjectId id, out ProfileFrame frame)
        {
            frame = null;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                if (c == null) throw new InvalidOperationException("La entidad designada no es una polilínea.");
                var prof = ProfileDrawer.ReadProfile(tr, id);
                if (prof != null) frame = prof.Frame;
                var v = CadUtil.CurveVertices(c, 0.5);
                tr.Commit();
                return v;
            }
        }

        /// <summary>Rutina de la orden y de la sonda: el perfil de los vértices, con su marco o como polilínea suelta.</summary>
        internal static string RunFromDrawing(IList<XYZ> vertices, ProfileFrame frame, LonFromDrawingOptions o, string outPath)
        {
            bool whole = o.Start == 0 && o.End == 0;
            double a = whole ? double.NaN : o.Start, b = whole ? double.NaN : o.End;
            var pts = frame != null ? LonFromDrawing.FromFrame(vertices, frame, a, b) : LonFromDrawing.FromPolyline(vertices, o.Pk0, o.Z0, o.ScaleH, o.ScaleV, a, b);
            if (pts.Count == 0) throw new InvalidOperationException("No hay vértices dentro del intervalo de PK; no se escribe nada.");
            var doc = new LonDocument();
            doc.Points.AddRange(pts);
            return (frame != null ? "Perfil de IM-Terra" : "Polilínea") + " convertida: " + Saved(doc, outPath);
        }

        [CommandMethod("ITCP", "ITPERDEDIBUJO", CommandFlags.Modal)]
        public void FromDrawingCmd()
        {
            try
            {
                var ids = Prompts.Select("Seleccione terreno del perfil longitudinal: ", "LWPOLYLINE,POLYLINE");
                if (ids == null || ids.Length == 0) return;
                var db = CadUtil.Doc.Database;
                ProfileFrame frame;
                var verts = ReadDrawn(db, ids[0], out frame);
                var o = Cfg.FromDrawing;
                string help = frame != null
                    ? "Es el terreno de un perfil de IM-Terra: se usa su marco (los parámetros de la polilínea suelta no cuentan). Solo se guardan los vértices dentro del intervalo de PK."
                    : "Polilínea suelta: PK = PK inicial + Δx·H/1000 y cota = cota inicial + Δy·V/1000 desde su primer vértice, como el programa de referencia. Solo se guardan los vértices dentro del intervalo de PK.";
                if (frame == null) CadUtil.Msg("La polilínea no es el terreno de un perfil de IM-Terra: se piden sus parámetros.");
                if (!OptionsForm.Edit("Parámetros del Longitudinal", ref o, help)) return;
                Cfg.FromDrawing = o;
                AppSettings.Save();
                string outPath = AskLonSave("Fichero de Perfil Longitudinal");
                if (outPath == null) return;
                if (!ConfirmOverwrite(outPath)) return;
                CadUtil.Msg(RunFromDrawing(verts, frame, o, outPath));
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
