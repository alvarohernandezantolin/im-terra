using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.CrossCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Transversales como fichero (spec 034a): obtener a un <c>.TRA</c> (una superficie, varias superficies, varios ejes), listar y editar.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Cross</c>); aquí se piden los datos y se escriben los ficheros.
    /// Los comandos no modifican el dibujo.
    /// </summary>
    public partial class CrossCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v, int d = 3) { return v.ToString("0." + new string('#', d), Inv); }

        internal static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        internal static CrossSettings Cfg { get { return AppSettings.Current.Transversales; } }

        static string RequireFile(string path, string what)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new FormatException("Indique el " + what + ".");
            return path.Trim();
        }

        static List<string> SplitList(string text)
        {
            return (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        }

        static Encoding Ansi { get { return Encoding.GetEncoding(1252); } }

        // ------------------------------------------------------------------ Ejes y superficies

        /// <summary>Lee un eje de el programa de referencia y le da el nombre del fichero (los .TRA lo llevan en la cabecera y en el nombre).</summary>
        internal static PlanAxis LoadAxisFile(string path)
        {
            path = Path.GetFullPath(RequireFile(path, "fichero de eje (.EJE)"));
            if (!File.Exists(path)) throw new FileNotFoundException("No existe el eje: " + path, path);
            var axis = AxisEje.Read(path);
            axis.Name = Path.GetFileNameWithoutExtension(path);
            return axis;
        }

        internal static PlanAxis PickAxis(out string axisPath)
        {
            axisPath = "";
            var ids = Prompts.Select("Designe el eje: ", "LWPOLYLINE,POLYLINE");
            if (ids == null || ids.Length == 0) return null;
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                string w;
                var axis = AxisService.Load(tr, ids[0], out w);
                string p = AxisService.EjePath(tr, ids[0]);
                if (!string.IsNullOrEmpty(p)) axisPath = p;
                tr.Commit();
                if (string.IsNullOrWhiteSpace(axis.Name)) axis.Name = "Eje1";
                return axis;
            }
        }

        internal static ISurface LoadSurfaceOrCurrent(string file)
        {
            if (!string.IsNullOrWhiteSpace(file))
            {
                string p = Path.GetFullPath(file.Trim());
                if (!File.Exists(p)) throw new FileNotFoundException("No existe la superficie: " + p, p);
                return SurfaceIO.Load(p);
            }
            var s = Prompts.CurrentSurface(CadUtil.Doc.Database);
            if (s == null) throw new InvalidOperationException("No hay superficie actual: cargue una (ITSUP) o indique un fichero .SUP/.MDE.");
            return s;
        }

        static CrossGenOptions Build(CrossBaseOptions o, PlanAxis axis)
        {
            double end = o.PkEnd > 0 ? Math.Min(o.PkEnd, axis.EndPk) : axis.EndPk;
            double start = Math.Max(o.PkStart, axis.StartPk);
            return new CrossGenOptions
            {
                Left = o.Left, Right = o.Right,
                Ends = (CrossEnds)(int)o.Ends,
                Sampling = new CrossSamplerOptions { PkStart = start, PkEnd = end, Interval = o.Interval, CurveInterval = o.CurveInterval, Singular = o.Singular }
            };
        }

        /// <summary>Escribe el .TRA y, si se pide, el .tgn con los parámetros (formato de el programa de referencia, §43).</summary>
        static void WriteTra(TraDocument doc, string path, CrossBaseOptions o, string axisPath, string surfacePath, CrossGenOptions g)
        {
            TraFile.Write(doc, path, o.Overwrite);
            if (!o.WriteTgn) return;
            var tgn = new CrossTgn
            {
                TraPath = path, AxisPath = axisPath ?? "", SurfacePath = surfacePath ?? "",
                PkStart = g.Sampling.PkStart, PkEnd = g.Sampling.PkEnd, Left = g.Left, Right = g.Right, Ends = g.Ends,
                Singular = g.Sampling.Singular, Distances = true, Interval = g.Sampling.Interval, CurveInterval = g.Sampling.CurveInterval
            };
            File.WriteAllText(Path.ChangeExtension(path, ".tgn"), tgn.ToText(), Ansi);
        }

        static string Summary(TraDocument doc)
        {
            return doc.Profiles.Count + " perfiles entre PK " + F(doc.Profiles[0].Pk) + " y " + F(doc.Profiles[doc.Profiles.Count - 1].Pk) + " (" + doc.Profiles.Sum(p => p.Points.Count) + " vértices)";
        }

        // ------------------------------------------------------------------ Obtener

        /// <summary>Obtiene los transversales de un eje y una superficie y los escribe (spec 034a, RF-1, RF-2, RF-11).</summary>
        internal static string RunObtain(CrossObtainOptions o, PlanAxis axis, ISurface surface, string axisPath)
        {
            string outFile = string.IsNullOrWhiteSpace(o.OutputFile)
                ? (string.IsNullOrEmpty(axisPath) ? null : Path.ChangeExtension(axisPath, ".TRA")) : o.OutputFile.Trim();
            if (outFile == null) throw new FormatException("Indique el fichero .TRA de salida.");
            var g = Build(o, axis);
            var doc = CrossGenerate.Generate(axis, surface, g);
            if (doc.Profiles.Count == 0) throw new InvalidOperationException("No se ha obtenido ningún perfil: el eje no corta la superficie.");
            CrossHeader.SetStandard(doc, string.IsNullOrEmpty(axisPath) ? axis.Name : axisPath, null);
            WriteTra(doc, Path.GetFullPath(outFile), o, axisPath, surface.SourcePath, g);
            return Summary(doc) + " en " + outFile + ".";
        }

        [CommandMethod("ITCP", "ITTRAOBTENER", CommandFlags.Modal)]
        public void ObtainCmd()
        {
            try
            {
                var o = Cfg.Obtain;
                if (!OptionsForm.Edit("Obtener transversales a un .TRA", ref o, "Corta la superficie con perpendiculares al eje en cada PK (malla desde el PK inicial; intervalo propio en curvas; límites de cada elemento) y guarda el resultado en un .TRA de el programa de referencia.")) return;
                Cfg.Obtain = o;
                string axisPath = "";
                PlanAxis axis;
                if (string.IsNullOrWhiteSpace(o.AxisFile)) { axis = PickAxis(out axisPath); if (axis == null) return; }
                else { axis = LoadAxisFile(o.AxisFile); axisPath = Path.GetFullPath(o.AxisFile.Trim()); }
                var surface = LoadSurfaceOrCurrent(o.SurfaceFile);
                CadUtil.Msg(RunObtain(o, axis, surface, axisPath));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Varias superficies

        /// <summary>Un .TRA por superficie, «&lt;superficie&gt;_&lt;eje&gt;.TRA», con cabecera de una línea (RF-3).</summary>
        internal static string RunMultiSurface(CrossMultiSurfaceOptions o, PlanAxis axis, string folder, IList<ISurface> surfaces)
        {
            var g = Build(o, axis);
            var items = CrossMulti.BySurfaces(axis, surfaces, g);
            var sb = new StringBuilder();
            foreach (var it in items)
            {
                if (it.Doc.Profiles.Count == 0) { sb.Append("\n** " + it.FileName + ": la superficie no cubre el eje, no se escribe."); continue; }
                string path = Path.Combine(folder, it.FileName);
                WriteTra(it.Doc, path, o, "", "", g);
                sb.Append("\n  · " + it.FileName + ": " + Summary(it.Doc));
                if (it.Warning != null) sb.Append("\n    ** " + it.Warning);
            }
            return items.Count + " superficies:" + sb;
        }

        [CommandMethod("ITCP", "ITTRAVARIASSUP", CommandFlags.Modal)]
        public void MultiSurfaceCmd()
        {
            try
            {
                var o = Cfg.MultiSurface;
                if (!OptionsForm.Edit("Transversales de varias superficies", ref o, "Obtiene los transversales de cada superficie con el mismo muestreo y escribe un .TRA por superficie junto al eje, con el nombre «<superficie>_<eje>.TRA» y la cabecera de una línea, como el programa de referencia. Avisa si dos superficies dan el mismo nombre.")) return;
                Cfg.MultiSurface = o;
                if (string.IsNullOrWhiteSpace(o.AxisFile)) throw new FormatException("Indique el fichero de eje (.EJE).");
                var axis = LoadAxisFile(o.AxisFile);
                var list = new List<ISurface>();
                foreach (string f in SplitList(o.SurfaceFiles)) list.Add(LoadSurfaceOrCurrent(f));
                if (o.IncludeCurrent) list.Add(LoadSurfaceOrCurrent(""));
                if (list.Count == 0) throw new FormatException("Indique al menos una superficie.");
                CadUtil.Msg(RunMultiSurface(o, axis, Path.GetDirectoryName(Path.GetFullPath(o.AxisFile.Trim())), list));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Varios ejes

        internal static string RunMultiAxes(CrossMultiAxesOptions o, IList<PlanAxis> axes, string folder, ISurface surface)
        {
            var g = Build(o, axes[0]);
            var items = CrossMulti.ByAxes(axes, surface, o.BaseName, g);
            var sb = new StringBuilder();
            foreach (var it in items)
            {
                if (it.Doc.Profiles.Count == 0) { sb.Append("\n** " + it.FileName + ": el eje no corta la superficie, no se escribe."); continue; }
                WriteTra(it.Doc, Path.Combine(folder, it.FileName), o, "", surface.SourcePath, g);
                sb.Append("\n  · " + it.FileName + ": " + Summary(it.Doc));
            }
            return items.Count + " ejes:" + sb;
        }

        [CommandMethod("ITCP", "ITTRAVARIOSEJES", CommandFlags.Modal)]
        public void MultiAxesCmd()
        {
            try
            {
                var o = Cfg.MultiAxes;
                if (!OptionsForm.Edit("Transversales de varios ejes", ref o, "Obtiene los transversales de cada eje con los mismos parámetros y escribe un .TRA por eje, «<nombre base>_<eje>.TRA».")) return;
                Cfg.MultiAxes = o;
                var files = SplitList(o.AxisFiles);
                if (files.Count == 0) throw new FormatException("Indique al menos un eje (.EJE).");
                var axes = files.Select(LoadAxisFile).ToList();
                string folder = string.IsNullOrWhiteSpace(o.OutputFolder) ? Path.GetDirectoryName(Path.GetFullPath(files[0])) : Path.GetFullPath(o.OutputFolder.Trim());
                Directory.CreateDirectory(folder);
                CadUtil.Msg(RunMultiAxes(o, axes, folder, LoadSurfaceOrCurrent(o.SurfaceFile)));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Listar

        internal static string RunList(CrossListOptions o, out ListingTable table)
        {
            string listed = Path.GetFullPath(RequireFile(o.TraFile, "fichero .TRA o .TRE"));
            var doc = CrossFiles.Read(listed);
            table = o.Pk >= 0 ? CrossListing.Vertices(doc, o.Pk) : CrossFiles.IsSkewFile(listed) ? CrossListing.Skews(doc) : CrossListing.ByPk(doc);
            string saved = "";
            if (!string.IsNullOrWhiteSpace(o.OutputFile))
            {
                string path = o.OutputFile.Trim();
                if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) ListingCsv.Write(path, table, FieldSeparator.PuntoYComa, false, true);
                else ListingText.Write(path, table, false);
                saved = " Escrito en " + path + ".";
            }
            return table.Rows.Count + " filas de " + Path.GetFileName(o.TraFile.Trim()) + "." + saved;
        }

        [CommandMethod("ITCP", "ITTRALISTAR", CommandFlags.Modal)]
        public void ListCmd()
        {
            try
            {
                var o = Cfg.List;
                if (!OptionsForm.Edit("Listar transversales", ref o, "Lista los perfiles de un .TRA (P.K., cota de eje, vértices) o los vértices de un PK (distancia, cota y código).")) return;
                Cfg.List = o;
                ListingTable t;
                string msg = RunList(o, out t);
                var lines = ListingText.Render(t, false).Replace("\r\n", "\n").Split('\n');
                CadUtil.Msg(msg + "\n" + string.Join("\n", lines.Take(16)) + (lines.Length > 16 ? "\n… (use un fichero de salida para ver todo el listado)" : ""));
                AppSettings.Save();
                if (o.OpenInEditor && !CrossFiles.IsSkewFile(o.TraFile)) ProfileEditorForm.Run(Path.GetFullPath(o.TraFile.Trim()));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Editar

        internal static string RunEdit(CrossEditOptions o)
        {
            string src = Path.GetFullPath(RequireFile(o.SourceFile, "fichero .TRA de origen"));
            var doc = TraFile.Read(src);
            double end = o.PkEnd > 0 ? o.PkEnd : doc.Profiles[doc.Profiles.Count - 1].Pk;
            TraDocument res;
            string what;
            switch (o.Operation)
            {
                case OperacionTra.DesplazarPk: res = CrossEdit.ShiftPk(doc, o.Value); what = "PK inicial " + F(o.Value); break;
                case OperacionTra.DesplazarEje: res = CrossEdit.ShiftAxis(doc, o.Value); what = "eje desplazado " + F(o.Value) + " m"; break;
                case OperacionTra.DesplazarCotas: res = CrossEdit.ShiftElevation(doc, o.Value); what = "cotas desplazadas " + F(o.Value) + " m"; break;
                case OperacionTra.Prolongar:
                    res = CrossEdit.Extend(doc, o.Value, o.Side != LadoTra.Derecha, o.Side != LadoTra.Izquierda, o.Slope, o.PkStart, end);
                    what = "prolongado a " + F(o.Value) + " m"; break;
                case OperacionTra.Invertir:
                    if (!o.InvertAdvance && !o.InvertDistances) throw new FormatException("Marque al menos una de las dos inversiones.");
                    res = CrossEdit.Invert(doc, o.InvertAdvance, o.InvertDistances); what = "invertido"; break;
                case OperacionTra.FiltrarDistancia: res = CrossEdit.ThinByDistance(doc, o.Value); what = "filtrado por distancia " + F(o.Value) + " m"; break;
                case OperacionTra.FiltrarRegresion: res = CrossEdit.ThinByRegression(doc, o.Value); what = "filtrado por regresión " + F(o.Value) + " m"; break;
                default:
                    var pks = new List<double>();
                    foreach (string s in SplitList(o.PkList))
                    {
                        double v;
                        if (!double.TryParse(s.Replace(',', '.'), NumberStyles.Float, Inv, out v)) throw new FormatException("PK no válido: «" + s + "».");
                        pks.Add(v);
                    }
                    if (pks.Count == 0) pks = CrossEdit.PksByInterval(doc, o.PkStart, end, o.Interval, 1e-3);
                    res = CrossEdit.FilterByPk(doc, pks, 1e-3); what = "filtrado por PK"; break;
            }
            string target = string.IsNullOrWhiteSpace(o.TargetFile) ? src : Path.GetFullPath(o.TargetFile.Trim());
            string bak = CrossEdit.Save(res, target, true);
            return "Fichero " + what + ": " + doc.Profiles.Count + " → " + res.Profiles.Count + " perfiles y " + doc.Profiles.Sum(p => p.Points.Count) + " → " + res.Profiles.Sum(p => p.Points.Count) + " vértices en " + target + "." + (bak != null ? " Copia en " + bak + "." : "");
        }

        [CommandMethod("ITCP", "ITTRAEDITAR", CommandFlags.Modal)]
        public void EditCmd()
        {
            try
            {
                var o = Cfg.Edit;
                if (!OptionsForm.Edit("Editar transversales", ref o, "Desplazar PK, eje y cotas, prolongar, invertir, filtrar (por distancia, por regresión o por PK) un .TRA. Conserva la cabecera y, si se escribe sobre el mismo fichero, deja una copia .BAK.")) return;
                Cfg.Edit = o;
                CadUtil.Msg(RunEdit(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Utilidades de P2 (unir, concatenar, recortar, comparar, cotas, polilíneas)

        static string SaveResult(TraDocument orig, TraDocument res, string src, string targetFile, string what)
        {
            string target = string.IsNullOrWhiteSpace(targetFile) ? src : Path.GetFullPath(targetFile.Trim());
            string bak = CrossEdit.Save(res, target, true);
            return what + ": " + orig.Profiles.Count + " → " + res.Profiles.Count + " perfiles y " + orig.Profiles.Sum(p => p.Points.Count) + " → " + res.Profiles.Sum(p => p.Points.Count) + " vértices en " + target + "." + (bak != null ? " Copia en " + bak + "." : "");
        }

        static string WriteTable(ListingTable table, string outFile)
        {
            if (string.IsNullOrWhiteSpace(outFile)) return "";
            string path = outFile.Trim();
            if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) ListingCsv.Write(path, table, FieldSeparator.PuntoYComa, false, true);
            else ListingText.Write(path, table, false);
            return " Escrito en " + path + ".";
        }

        /// <summary>Polilíneas designadas, con su cota, como listas de vértices.</summary>
        static IList<IList<XYZ>> PickPolylines(string msg)
        {
            var ids = Prompts.Select(msg, "LWPOLYLINE,POLYLINE");
            if (ids == null || ids.Length == 0) return null;
            var res = new List<IList<XYZ>>();
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var id in ids)
                {
                    var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                    if (c != null) res.Add(CadUtil.CurveVertices(c, 0.5));
                }
                tr.Commit();
            }
            return res;
        }

        internal static string RunJoin(CrossJoinOptions o)
        {
            string a = Path.GetFullPath(RequireFile(o.FirstFile, "primer fichero .TRA"));
            string b = Path.GetFullPath(RequireFile(o.SecondFile, "segundo fichero .TRA"));
            var d1 = TraFile.Read(a);
            var res = CrossMerge.Join(d1, TraFile.Read(b), o.VerticalSlopes);
            return SaveResult(d1, res, a, o.TargetFile, "Unidos");
        }

        [CommandMethod("ITCP", "ITTRAUNIR", CommandFlags.Modal)]
        public void JoinCmd()
        {
            try
            {
                var o = Cfg.Join;
                if (!OptionsForm.Edit("Unir transversales", ref o, "Completa los perfiles del primer .TRA con los del segundo en los PK comunes: dentro de la anchura del segundo manda el segundo. Con taludes verticales se añade un vértice del primero en cada extremo del segundo.")) return;
                Cfg.Join = o;
                CadUtil.Msg(RunJoin(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunConcat(CrossConcatOptions o)
        {
            var files = SplitList(o.Files);
            if (files.Count == 0)
            {
                string folder = RequireFile(o.Folder, "carpeta o la lista de ficheros .TRA");
                if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("No existe la carpeta: " + folder);
                files = Directory.GetFiles(folder, "*.TRA").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
            }
            if (files.Count == 0) throw new InvalidOperationException("No hay ficheros .TRA que concatenar.");
            string target = Path.GetFullPath(RequireFile(o.TargetFile, "fichero .TRA de salida"));
            // Si el destino está entre los de origen, no se concatena consigo mismo
            files = files.Where(f => !string.Equals(Path.GetFullPath(f), target, StringComparison.OrdinalIgnoreCase)).ToList();
            var docs = files.Select(f => TraFile.Read(Path.GetFullPath(f))).ToList();
            var res = CrossMerge.Concatenate(docs);
            string bak = CrossEdit.Save(res, target, true);
            return files.Count + " ficheros concatenados: " + Summary(res) + " en " + target + "." + (bak != null ? " Copia en " + bak + "." : "");
        }

        [CommandMethod("ITCP", "ITTRACONCATENAR", CommandFlags.Modal)]
        public void ConcatCmd()
        {
            try
            {
                var o = Cfg.Concat;
                if (!OptionsForm.Edit("Concatenar transversales", ref o, "Reúne varios .TRA en uno, con los perfiles ordenados por PK. En un PK que está en varios ficheros se mezclan los vértices.")) return;
                Cfg.Concat = o;
                CadUtil.Msg(RunConcat(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunTrim(CrossTrimOptions o, PlanAxis axis, IList<IList<XYZ>> polylines)
        {
            string src = Path.GetFullPath(RequireFile(o.SourceFile, "fichero .TRA de origen"));
            var doc = TraFile.Read(src);
            return SaveResult(doc, CrossMerge.TrimByPolylines(doc, axis, polylines), src, o.TargetFile, "Recortado");
        }

        [CommandMethod("ITCP", "ITTRARECORTAR", CommandFlags.Modal)]
        public void TrimCmd()
        {
            try
            {
                var o = Cfg.Trim;
                if (!OptionsForm.Edit("Recortar transversales con polilíneas", ref o, "Limita cada corte a la polilínea (en planta) más cercana a cada lado del eje y añade un vértice con la cota interpolada en el cruce. Sin cruce a un lado, ese lado no se recorta.")) return;
                Cfg.Trim = o;
                PlanAxis axis;
                if (string.IsNullOrWhiteSpace(o.AxisFile)) { string p; axis = PickAxis(out p); if (axis == null) return; }
                else axis = LoadAxisFile(o.AxisFile);
                var pols = PickPolylines("Designe las polilíneas de recorte: ");
                if (pols == null) return;
                CadUtil.Msg(RunTrim(o, axis, pols));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunCompare(CrossCompareOptions o, out ListingTable table)
        {
            var a = TraFile.Read(Path.GetFullPath(RequireFile(o.FirstFile, "primer fichero .TRA")));
            var b = TraFile.Read(Path.GetFullPath(RequireFile(o.SecondFile, "segundo fichero .TRA")));
            table = CrossMerge.Compare(a, b);
            return table.Rows.Count + " filas comparadas." + WriteTable(table, o.OutputFile);
        }

        [CommandMethod("ITCP", "ITTRACOMPARAR", CommandFlags.Modal)]
        public void CompareCmd()
        {
            try
            {
                var o = Cfg.Compare;
                if (!OptionsForm.Edit("Comparar transversales", ref o, "Compara dos .TRA en los PK comunes: P.K., distancia, cota de cada uno y diferencia (Tra.1 − Tra.2).")) return;
                Cfg.Compare = o;
                ListingTable t;
                string msg = RunCompare(o, out t);
                var lines = ListingText.Render(t, false).Replace("\r\n", "\n").Split('\n');
                CadUtil.Msg(msg + "\n" + string.Join("\n", lines.Take(16)) + (lines.Length > 16 ? "\n… (use un fichero de salida para ver todo el listado)" : ""));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunLon(CrossLonOptions o)
        {
            string src = Path.GetFullPath(RequireFile(o.SourceFile, "fichero .TRA de origen"));
            var lon = LonFile.Read(Path.GetFullPath(RequireFile(o.LonFile, "longitudinal (.LON)")));
            var doc = TraFile.Read(src);
            return SaveResult(doc, CrossMerge.AdjustToProfile(doc, lon, o.MoveWholeSection), src, o.TargetFile, "Cotas ajustadas al longitudinal");
        }

        [CommandMethod("ITCP", "ITTRACOTASLON", CommandFlags.Modal)]
        public void LonCmd()
        {
            try
            {
                var o = Cfg.Lon;
                if (!OptionsForm.Edit("Cotas de longitudinal en transversales", ref o, "Lleva la cota del eje de cada corte a la del longitudinal en su PK. Con «mover toda la sección» los demás vértices suben lo mismo; si no, solo cambia el vértice del eje.")) return;
                Cfg.Lon = o;
                CadUtil.Msg(RunLon(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunInsert(CrossInsertOptions o, PlanAxis axis, IList<IList<XYZ>> polylines)
        {
            string src = Path.GetFullPath(RequireFile(o.SourceFile, "fichero .TRA de origen"));
            var doc = TraFile.Read(src);
            return SaveResult(doc, CrossMerge.InsertPolylines(doc, axis, polylines), src, o.TargetFile, "Polilíneas insertadas");
        }

        [CommandMethod("ITCP", "ITTRAINSERTARPOL", CommandFlags.Modal)]
        public void InsertCmd()
        {
            try
            {
                var o = Cfg.Insert;
                if (!OptionsForm.Edit("Insertar polilíneas en transversales", ref o, "Añade a cada corte un vértice con código «POL» donde lo cruza cada polilínea 3D designada, con la cota de la polilínea.")) return;
                Cfg.Insert = o;
                PlanAxis axis;
                if (string.IsNullOrWhiteSpace(o.AxisFile)) { string p; axis = PickAxis(out p); if (axis == null) return; }
                else axis = LoadAxisFile(o.AxisFile);
                var pols = PickPolylines("Designe las polilíneas 3D: ");
                if (pols == null) return;
                CadUtil.Msg(RunInsert(o, axis, pols));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
