using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.CrossConvertCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Crear transversales (spec 034c): convertir desde un longitudinal, puntos, una sección sencilla, líneas en planta o perfiles dibujados;
    /// interpolar cortes y entrada manual. El cálculo está en <c>IMTerra.Core</c> (<c>Cross</c>); aquí se piden los datos, se lee el dibujo y se
    /// escribe el <c>.TRA</c> (sin cabecera, como el programa de referencia, y con copia <c>.BAK</c> si se sobrescribe). Ningún comando modifica el dibujo.
    /// </summary>
    public class CrossConvertCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v, int d = 3) { return v.ToString("0." + new string('#', d), Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static CrossSettings Cfg { get { return AppSettings.Current.Transversales; } }

        static string Require(string path, string what)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new FormatException("Indique el " + what + ".");
            return path.Trim();
        }

        static string Existing(string path, string what)
        {
            string p = Path.GetFullPath(Require(path, what));
            if (!File.Exists(p)) throw new FileNotFoundException("No existe el " + what + ": " + p, p);
            return p;
        }

        static List<double> Numbers(string text)
        {
            var l = new List<double>();
            foreach (string s in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                double v;
                if (!double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v)) throw new FormatException("«" + s.Trim() + "» no es un número.");
                l.Add(v);
            }
            return l;
        }

        static double OptionalNumber(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return double.NaN;
            var l = Numbers(text);
            return l.Count == 0 ? double.NaN : l[0];
        }

        /// <summary>Escribe el .TRA: si existe, solo con «sobrescribir» y dejando la copia .BAK (RNF-3).</summary>
        internal static string Write(TraDocument doc, string path, bool overwrite)
        {
            path = Path.GetFullPath(Require(path, "fichero .TRA de salida"));
            if (doc.Profiles.Count == 0) throw new InvalidOperationException("No se ha obtenido ningún perfil: no se escribe el fichero.");
            doc = SortedForFile(doc);
            if (File.Exists(path) && !overwrite) throw new IOException("El fichero ya existe: " + path + ". Marque «Sobrescribir si existe».");
            CrossEdit.Save(doc, path, true);
            return path;
        }

        /// <summary>
        /// El núcleo reproduce el orden de «Convertir Puntos» de el programa de referencia (intervalo y después singulares, con el final repetido); el fichero se escribe
        /// ordenado por P.K. y sin cortes repetidos, porque IM-Terra exige P.K. crecientes (spec 020) y un corte repetido se leería como uno solo.
        /// </summary>
        internal static TraDocument SortedForFile(TraDocument doc)
        {
            var res = new TraDocument { FileName = doc.FileName };
            res.HeaderLines.AddRange(doc.HeaderLines);
            foreach (var p in doc.Profiles.Select((q, i) => new { q, i }).OrderBy(x => x.q.Pk).ThenBy(x => x.i).Select(x => x.q))
            {
                var last = res.Profiles.LastOrDefault();
                if (last != null && Math.Abs(last.Pk - p.Pk) < 1e-9 && last.Points.Count == p.Points.Count
                    && last.Points.Zip(p.Points, (a, b) => a.Offset == b.Offset && a.Elevation == b.Elevation && a.Layer == b.Layer).All(z => z)) continue;
                res.Profiles.Add(p);
            }
            return res;
        }

        static string Summary(TraDocument doc, string path)
        {
            return doc.Profiles.Count + " perfiles entre PK " + F(doc.Profiles.Min(p => p.Pk)) + " y " + F(doc.Profiles.Max(p => p.Pk)) + " (" + doc.Profiles.Sum(p => p.Points.Count) + " vértices) en " + path + ".";
        }

        // ------------------------------------------------------------------ Longitudinal

        internal static string RunConvLon(CrossConvLonOptions o)
        {
            var lon = LonFile.Read(Existing(o.LonFile, "longitudinal (.LON)"));
            var doc = CrossFromLon.Convert(lon, new LonConvOptions
            {
                PkInterval = o.PkInterval, VertexInterval = o.VertexInterval, LeftWidth = o.LeftWidth, RightWidth = o.RightWidth,
                LeftSlope = o.LeftSlope, RightSlope = o.RightSlope, Singular = o.Singular
            });
            return Summary(doc, Write(doc, o.OutputFile, o.Overwrite));
        }

        [CommandMethod("ITCP", "ITTRACONVLON", CommandFlags.Modal)]
        public void ConvLonCmd()
        {
            try
            {
                var o = Cfg.ConvLon;
                if (!OptionsForm.Edit("Convertir longitudinal a transversales", ref o, "Crea un .TRA con un corte por P.K. del intervalo (y por vértice del .LON si se pide): vértices desde el borde izquierdo, el eje (código Eje) y hacia la derecha, con la cota del longitudinal más la pendiente transversal.")) return;
                Cfg.ConvLon = o;
                CadUtil.Msg(RunConvLon(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Puntos

        internal static string RunConvPoints(CrossConvPointsOptions o, PlanAxis axis, IList<PointRecord> points)
        {
            var doc = CrossFromPoints.Convert(axis, points, new PointsConvOptions
            {
                PkStart = o.PkStart, PkEnd = o.PkEnd > 0 ? o.PkEnd : double.NaN, Width = o.Width, Strip = o.Strip, Interval = o.Interval, Singular = o.Singular,
                Distances = Numbers(o.Distances)
            });
            if (doc.Profiles.Count == 0) throw new InvalidOperationException("Ningún punto cae en las franjas de los cortes: no se escribe el fichero.");
            return points.Count + " puntos. " + Summary(doc, Write(doc, o.OutputFile, o.Overwrite));
        }

        [CommandMethod("ITCP", "ITTRACONVPUN", CommandFlags.Modal)]
        public void ConvPointsCmd()
        {
            try
            {
                var o = Cfg.ConvPoints;
                if (!OptionsForm.Edit("Convertir puntos a transversales", ref o, "Crea un .TRA con un corte por P.K. (intervalo, final del eje y puntos singulares) y un vértice por cada punto que cae en la franja del corte y dentro de la anchura, con código «código,número».")) return;
                Cfg.ConvPoints = o;
                string axisPath = "";
                PlanAxis axis;
                if (string.IsNullOrWhiteSpace(o.AxisFile)) { axis = CrossCommands.PickAxis(out axisPath); if (axis == null) return; }
                else axis = CrossCommands.LoadAxisFile(o.AxisFile);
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
                CadUtil.Msg(RunConvPoints(o, axis, pts));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Sección sencilla

        internal static string RunConvSection(CrossConvSectionOptions o, List<KeyValuePair<double, double>> platform)
        {
            var terrain = TraFile.Read(Existing(o.TerrainFile, "fichero .TRA del terreno natural"));
            var s = new SimpleSectionOptions
            {
                AxisElevation = o.AxisElevation, GradeIncrement = o.GradeIncrement, LeftCant = o.LeftCant, RightCant = o.RightCant,
                LeftPlatform = o.LeftPlatform, RightPlatform = o.RightPlatform, CutSlope = o.CutSlope, FillSlope = o.FillSlope, PlatformShape = platform
            };
            if (!string.IsNullOrWhiteSpace(o.GradeFile)) s.Grade = RasFile.Read(Existing(o.GradeFile, "fichero de rasante (.RAS)"));
            if (!string.IsNullOrWhiteSpace(o.CantFile)) s.Cant = PerFile.Read(Existing(o.CantFile, "fichero de peraltes (.PER)"));
            var doc = CrossSimpleSection.Build(terrain, s);
            return Summary(doc, Write(doc, o.OutputFile, o.Overwrite));
        }

        [CommandMethod("ITCP", "ITTRACONVSEC", CommandFlags.Modal)]
        public void ConvSectionCmd()
        {
            try
            {
                var o = Cfg.ConvSection;
                if (!OptionsForm.Edit("Crear transversales con una sección sencilla", ref o, "Sobre los cortes del terreno natural (.TRA) crea la sección: talud, borde de plataforma, eje, borde y talud, con la cota del eje (fija o de una rasante), el peralte (fijo o de un .PER) y los taludes de desmonte y terraplén.")) return;
                Cfg.ConvSection = o;
                List<KeyValuePair<double, double>> platform = null;
                if (o.DesignatePlatform)
                {
                    var ids = Prompts.Select("Designe la polilínea de la plataforma (eje en X = 0, cota respecto del eje en Y): ", "LWPOLYLINE,POLYLINE,LINE");
                    if (ids == null || ids.Length == 0) return;
                    using (var tr = CadUtil.Doc.Database.TransactionManager.StartOpenCloseTransaction())
                    {
                        platform = CrossConvertService.ReadPlatform(tr, ids[0]);
                        tr.Commit();
                    }
                }
                CadUtil.Msg(RunConvSection(o, platform));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Interpolar

        internal static string RunInterpolate(CrossInterpolateCadOptions o)
        {
            string src = Existing(o.SourceFile, "fichero .TRA de origen");
            var doc = TraFile.Read(src);
            int before = doc.Profiles.Count;
            var res = CrossInterpolate.Apply(doc, new CutInterpolateOptions
            {
                PkStart = OptionalNumber(o.PkStart), PkEnd = OptionalNumber(o.PkEnd), Interval = o.Interval, Distances = Numbers(o.Distances),
                Code = string.IsNullOrWhiteSpace(o.Code) ? "Interpolado" : o.Code.Trim()
            });
            if (res.Profiles.Count == before) throw new InvalidOperationException("No hay ningún corte que interpolar: todos los P.K. pedidos existen o quedan fuera del rango.");
            string path = string.IsNullOrWhiteSpace(o.OutputFile) ? src : Path.GetFullPath(o.OutputFile.Trim());
            CrossEdit.Save(res, path, true);
            return (res.Profiles.Count - before) + " cortes interpolados. " + Summary(res, path);
        }

        [CommandMethod("ITCP", "ITTRAINTERPOLAR", CommandFlags.Modal)]
        public void InterpolateCmd()
        {
            try
            {
                var o = Cfg.Interpolate;
                if (!OptionsForm.Edit("Interpolar cortes", ref o, "Añade cortes nuevos en los P.K. pedidos con los vértices de los dos cortes vecinos y la cota media ponderada por el P.K. (código Interpolado). Los cortes originales no cambian.")) return;
                Cfg.Interpolate = o;
                CadUtil.Msg(RunInterpolate(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Planta

        internal static string RunConvPlan(CrossConvPlanOptions o, PlanAxis axis, ISurface surface, IList<PlanCut> cuts)
        {
            var doc = CrossFromPlan.Convert(axis, surface, cuts, new PlanConvOptions
            {
                RoundPk = o.RoundPk, Skewed = o.Skewed, SkewTolerance = o.SkewTolerance, SkewCode = o.Skewed ? "Esviado" : ""
            });
            return cuts.Count + " líneas. " + Summary(doc, Write(doc, o.OutputFile, o.Overwrite));
        }

        [CommandMethod("ITCP", "ITTRACONVPLANTA", CommandFlags.Modal)]
        public void ConvPlanCmd()
        {
            try
            {
                var o = Cfg.ConvPlan;
                if (!OptionsForm.Edit("Convertir perfiles en planta a transversales", ref o, "Cada línea dibujada que cruza el eje es un corte: el P.K. es el del cruce (redondeado a 0,5) y los vértices los de la superficie bajo la línea, con la distancia medida a lo largo de ella.")) return;
                Cfg.ConvPlan = o;
                string axisPath = "";
                PlanAxis axis;
                if (string.IsNullOrWhiteSpace(o.AxisFile)) { axis = CrossCommands.PickAxis(out axisPath); if (axis == null) return; }
                else axis = CrossCommands.LoadAxisFile(o.AxisFile);
                var surface = CrossCommands.LoadSurfaceOrCurrent(o.SurfaceFile);
                ObjectId[] ids = null;
                if (string.IsNullOrWhiteSpace(o.Layers)) { ids = Prompts.Select("Designe las líneas de corte: ", "LINE,LWPOLYLINE,POLYLINE"); if (ids == null || ids.Length == 0) return; }
                List<PlanCut> cuts;
                var db = CadUtil.Doc.Database;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    cuts = CrossConvertService.ReadCutLines(tr, db, o.Layers, ids);
                    tr.Commit();
                }
                if (cuts.Count == 0) throw new InvalidOperationException("No se han encontrado líneas de corte.");
                CadUtil.Msg(RunConvPlan(o, axis, surface, cuts));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Perfiles dibujados

        internal static string RunConvDrawing(CrossConvDrawingOptions o, CrossLink link, Transaction tr, Database db)
        {
            var warnings = new List<string>();
            TraDocument doc;
            if (o.Source == OrigenPerfilesDibujados.Vinculo)
            {
                var terrain = CrossConvertService.ReadLinkedTerrain(tr, db, link);
                TraDocument original = null;
                if (!string.IsNullOrWhiteSpace(link.TraPath) && File.Exists(link.TraPath)) original = TraFile.Read(link.TraPath);
                doc = CrossFromDrawing.FromLink(link.ToDrawn(), terrain, original, warnings);
            }
            else
            {
                var layers = CrossConvertService.ReadLayers(tr, db, o.TerrainLayer, o.TextLayer, o.AxisLayer);
                doc = CrossFromDrawing.FromLayers(layers, new DrawingConvOptions
                {
                    PkPrefix = o.PkPrefix, ZPrefix = o.ZPrefix, ReferenceAtAxis = o.Reference == ReferenciaCota.CorteConEje, FixedY = o.FixedY, VerticalFactor = o.VerticalFactor
                }, warnings);
            }
            string msg = Summary(doc, Write(doc, o.OutputFile, o.Overwrite));
            return msg + (warnings.Count == 0 ? "" : "\n** " + string.Join("\n** ", warnings.Distinct().Take(8)));
        }

        [CommandMethod("ITCP", "ITTRACONVDIB", CommandFlags.Modal)]
        public void ConvDrawingCmd()
        {
            try
            {
                var o = Cfg.ConvDrawing;
                if (!OptionsForm.Edit("Convertir perfiles dibujados a transversales", ref o, "Lee los perfiles de una matriz de ITTRADIBUJAR (por su vínculo, aunque se haya retocado) o de otro software por capas (terreno, texto del P.K., texto de la cota y eje) y los escribe en un .TRA.")) return;
                Cfg.ConvDrawing = o;
                var db = CadUtil.Doc.Database;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    CrossLink link = null;
                    if (o.Source == OrigenPerfilesDibujados.Vinculo)
                    {
                        var links = CrossDrawService.LoadLinks(tr, db);
                        if (!string.IsNullOrWhiteSpace(o.Title))
                        {
                            var found = CrossLink.Find(links.Values, o.Title);
                            if (found.Count == 0) throw new InvalidOperationException("No hay ninguna matriz con el título «" + o.Title + "».");
                            link = found[0];
                        }
                        else
                        {
                            var ids = Prompts.Select("Designe una línea de eje de un perfil de la matriz: ", "LINE");
                            if (ids == null || ids.Length == 0) return;
                            string key; int number;
                            link = CrossDrawService.LinkOfProfile(tr, db, ids[0], out key, out number);
                            if (link == null) throw new InvalidOperationException("La línea designada no es de ninguna matriz de ITTRADIBUJAR.");
                        }
                    }
                    CadUtil.Msg(RunConvDrawing(o, link, tr, db));
                    tr.Commit();
                }
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Entrada manual

        [CommandMethod("ITCP", "ITTRAMANUAL", CommandFlags.Modal)]
        public void ManualCmd()
        {
            try
            {
                var o = Cfg.Manual;
                if (!OptionsForm.Edit("Entrada manual de transversales", ref o, "Abre una ventana con la tabla de vértices del .TRA (P.K., distancia, cota y código) para añadir, sustituir o borrar vértices a mano. Con Aceptar se guarda (con copia .BAK si el fichero existe).")) return;
                Cfg.Manual = o;
                string path = Path.GetFullPath(Require(o.File, "fichero .TRA"));
                TraDocument doc = File.Exists(path) ? TraFile.Read(path) : null;
                using (var f = new ManualEntryForm(doc, Path.GetFileName(path)))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != System.Windows.Forms.DialogResult.OK) return;
                    if (f.Result.Profiles.Count == 0) { CadUtil.Msg("La tabla está vacía: no se escribe el fichero."); return; }
                    CrossEdit.Save(f.Result, path, true);
                    CadUtil.Msg(Summary(f.Result, path));
                }
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
