using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.GradeCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Rasante (spec 006c): definir sobre un perfil dibujado, editar por PK, listar con cota roja, importar/exportar .RAS, copiar el terreno y rasante en planta.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Grade</c>); aquí se piden los datos y se escribe el resultado en una transacción.
    /// </summary>
    public class GradeCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v, int d = 3) { return v.ToString("0." + new string('#', d), Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static GradeSettings Cfg { get { return AppSettings.Current.Grade; } }

        static GradeCurve CurveOf(GradeCurveKind k) { return k == GradeCurveKind.Circular ? GradeCurve.Circular : GradeCurve.Parabolic; }

        internal static string CheckText(GradeLine g, double maxSlope, StringBuilder sb)
        {
            var issues = GradeCheck.Check(g, maxSlope);
            foreach (var i in issues.Take(8)) sb.Append("\n  · ").Append(i.Message);
            if (issues.Count > 8) sb.Append("\n  · … y ").Append(issues.Count - 8).Append(" avisos más");
            return issues.Count == 0 ? "" : issues.Count + " avisos.";
        }

        /// <summary>Datos del perfil de un terreno designado; error si no es el terreno de un perfil dibujado con esta versión.</summary>
        internal static ProfileDrawer.ProfileData ProfileAt(Transaction tr, ObjectId id)
        {
            var p = ProfileDrawer.ReadProfile(tr, id);
            if (p == null) throw new InvalidOperationException("La entidad no es el terreno de un perfil longitudinal de IM-Terra con datos de rasante. Dibuje el perfil de nuevo con ITPERLON (los perfiles dibujados antes de esta versión no llevan esos datos).");
            return p;
        }


        /// <summary>Dibuja la rasante (sustituyendo la que hubiera sobre el mismo perfil), con las filas de guitarra si se piden. Devuelve el identificador.</summary>
        internal static ObjectId Place(Transaction tr, Database db, GradeLine g, ProfileDrawer.ProfileData prof, string layer, bool labels, bool guitar, string guitarSpec = "")
        {
            foreach (var old in GradeService.FindFor(tr, db, prof.TerrainId)) GradeService.Erase(tr, db, old);
            var id = GradeService.Draw(tr, db, g, prof, layer, labels);
            if (guitar) GradeService.AddGuitar(tr, db, g, prof, GuitarFile.Resolve(guitarSpec));
            return id;
        }

        // ------------------------------------------------------------------ Definir

        /// <summary>Define la rasante con los vértices de una polilínea dibujada sobre el perfil (rutina del comando y de la sonda).</summary>
        internal static string RunDefine(Database db, ObjectId terrainId, ObjectId vertexPoly, GradeDefineOptions o, out ObjectId created)
        {
            if (string.IsNullOrWhiteSpace(o.Name)) throw new FormatException("Indique el nombre de la rasante.");
            if (o.Export && string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .RAS de salida.");
            var sb = new StringBuilder();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var prof = ProfileAt(tr, terrainId);
                var v = AxisService.ReadVertices(tr, vertexPoly);
                var g = GradeBuild.FromDrawingPoints(v.X, v.Y, prof.Frame, o.WithCurves ? o.Parameter : 0, o.Kind == GradeCurveKind.Circular, o.WithCurves && o.Automatic);
                g.Name = o.Name.Trim();
                created = Place(tr, db, g, prof, o.Layer, o.Labels, o.Guitar, o.GuitarSpec);
                if (o.Export) RasFile.Write(GradeRas.ToDocument(g), o.File.Trim(), true);
                tr.Commit();
                sb.Append("Rasante «").Append(g.Name).Append("» creada: ").Append(g.Vertices.Count).Append(" vértices, PK ").Append(F(g.StartPk)).Append(" a ").Append(F(g.EndPk)).Append(".");
                if (o.Export) sb.Append(" Exportada a ").Append(o.File.Trim()).Append(".");
                CheckText(g, o.MaxSlope, sb);
            }
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITRASDEFINIR", CommandFlags.Modal)]
        public void DefineCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Define;
                if (!OptionsForm.Edit("Definir rasante sobre el perfil", ref o, "Convierte una polilínea dibujada sobre un perfil longitudinal (sus vértices son los de la rasante) en una rasante con acuerdos verticales, PK y cotas reales. Se guarda en el dibujo (polilínea con datos propios) y, si se pide, en un .RAS.")) return;
                Cfg.Define = o;
                var t = Prompts.Select("Designe el terreno del perfil (la polilínea del terreno): ", "LWPOLYLINE,POLYLINE");
                if (t == null || t.Length == 0) return;
                var p = Prompts.Select("Designe la polilínea con los vértices de la rasante: ", "LWPOLYLINE,POLYLINE");
                if (p == null || p.Length == 0) return;
                ObjectId created;
                CadUtil.Msg(RunDefine(db, t[0], p[0], o, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Editar

        static int Nearest(GradeLine g, double pk)
        {
            int best = 0; double d = double.MaxValue;
            for (int i = 0; i < g.Vertices.Count; i++) { double e = Math.Abs(g.Vertices[i].Pk - pk); if (e < d) { d = e; best = i; } }
            return best;
        }

        /// <summary>Aplica una operación de edición a una rasante.</summary>
        internal static GradeLine ApplyEdit(GradeLine g, GradeEditOptions o)
        {
            switch (o.Operation)
            {
                case GradeOperation.Insertar: return GradeEdit.Insert(g, o.Pk, o.Elevation);
                case GradeOperation.Borrar: return GradeEdit.Delete(g, Nearest(g, o.Pk));
                case GradeOperation.Mover: return GradeEdit.Move(g, Nearest(g, o.Pk), o.NewPk, o.Elevation);
                case GradeOperation.Acuerdo:
                    return o.Value <= 0 ? GradeEdit.SetCurve(g, Nearest(g, o.Pk), GradeCurve.None, GradeCurveBy.Parameter, 0)
                        : GradeEdit.SetCurve(g, Nearest(g, o.Pk), CurveOf(o.Kind), (GradeCurveBy)(int)o.Basis, o.Value);
                case GradeOperation.PuntoDePaso: return GradeEdit.SetCurveThroughPoint(g, Nearest(g, o.Pk), o.Pk, o.Elevation);
                case GradeOperation.DesplazarPk: return GradeEdit.ShiftPk(g, o.Delta);
                case GradeOperation.DesplazarCotas: return GradeEdit.ShiftElevation(g, o.Delta);
                default: return GradeEdit.Reverse(g);
            }
        }

        internal static string RunEdit(Database db, ObjectId gradeId, GradeEditOptions o, double maxSlope, out ObjectId created)
        {
            var sb = new StringBuilder();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ProfileFrame frame; string warn;
                var g = GradeService.Load(tr, gradeId, out frame, out warn);
                if (warn != null) sb.Append("** ").Append(warn).Append("\n");
                var prof = GradeService.ProfileOf(tr, db, gradeId, frame);
                string layer = ((Entity)tr.GetObject(gradeId, OpenMode.ForRead)).Layer;
                bool labels = HasLabels(tr, db, gradeId);
                var ng = ApplyEdit(g, o);
                GradeService.Erase(tr, db, gradeId);
                created = GradeService.Draw(tr, db, ng, prof, layer, labels);
                tr.Commit();
                sb.Append("Rasante «").Append(ng.Name).Append("» editada (").Append(o.Operation).Append("): ").Append(ng.Vertices.Count).Append(" vértices.");
                CheckText(ng, maxSlope, sb);
            }
            return sb.ToString();
        }

        internal static bool HasLabels(Transaction tr, Database db, ObjectId gradeId)
        {
            string h = gradeId.Handle.ToString();
            foreach (ObjectId e in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var t = tr.GetObject(e, OpenMode.ForRead) as DBText;
                if (t == null || CadUtil.XKind(t) != GradeService.TextKind) continue;
                var x = CadUtil.GetXData(t);
                if (x != null && x.Length > 2 && (x[2].Value as string) == h) return true;
            }
            return false;
        }

        [CommandMethod("ITCP", "ITRASEDITAR", CommandFlags.Modal)]
        public void EditCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Edit;
                if (!OptionsForm.Edit("Editar rasante", ref o, "Edita la rasante designada por PK: insertar, borrar o mover vértices, cambiar el acuerdo (Kv, radio, tangente o flecha), acuerdo por punto de paso, desplazar PK o cotas, o invertir. Se redibuja.")) return;
                Cfg.Edit = o;
                var ids = Prompts.Select("Designe la rasante: ", "LWPOLYLINE");
                if (ids == null || ids.Length == 0) return;
                ObjectId created;
                CadUtil.Msg(RunEdit(db, ids[0], o, Cfg.Define.MaxSlope, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Listar

        internal static string RunList(Database db, ObjectId gradeId, GradeListOptions o)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ProfileFrame frame; string warn;
                var g = GradeService.Load(tr, gradeId, out frame, out warn);
                Func<double, double> ground = null;
                if (o.WithTerrain)
                {
                    var prof = GradeService.ProfileOf(tr, db, gradeId, frame);
                    if (!prof.TerrainId.IsNull) ground = GradeService.GroundOf(tr, prof);
                }
                tr.Commit();
                var rows = GradeReport.Rows(g, o.Vertices, o.Tangents, o.Interval, ground);
                if (rows.Count == 0) throw new InvalidOperationException("Elija listar vértices, tangentes o un intervalo.");
                return (warn != null ? "** " + warn + "\r\n" : "") + GradeReport.ToText(g, rows);
            }
        }

        [CommandMethod("ITCP", "ITRASLISTAR", CommandFlags.Modal)]
        public void ListCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.List;
                if (!OptionsForm.Edit("Listar rasante", ref o, "Lista la rasante: vértices, puntos de tangencia y un PK cada intervalo, con cota, pendiente y, con el terreno del perfil, cota roja (terreno − rasante, como el programa de referencia: desmonte +, terraplén −).")) return;
                Cfg.List = o;
                var ids = Prompts.Select("Designe la rasante: ", "LWPOLYLINE");
                if (ids == null || ids.Length == 0) return;
                string text = RunList(db, ids[0], o);
                CadUtil.Msg("\n" + text.Replace("\r\n", "\n"));
                if (o.ToFile && !string.IsNullOrWhiteSpace(o.File))
                {
                    File.WriteAllText(o.File.Trim(), text, new UTF8Encoding(false));
                    CadUtil.Msg("Listado guardado en " + o.File.Trim() + ".");
                }
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Importar y exportar

        internal static string RunImport(Database db, ObjectId terrainId, GradeImportOptions o, out ObjectId created)
        {
            if (string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .RAS.");
            var doc = RasFile.Read(o.File.Trim());
            var g = GradeRas.FromDocument(doc);
            var sb = new StringBuilder();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var prof = ProfileAt(tr, terrainId);
                created = Place(tr, db, g, prof, o.Layer, o.Labels, o.Guitar, o.GuitarSpec);
                tr.Commit();
            }
            sb.Append("Rasante «").Append(g.Name).Append("» importada: ").Append(g.Vertices.Count).Append(" vértices, PK ").Append(F(g.StartPk)).Append(" a ").Append(F(g.EndPk)).Append(".");
            foreach (var i in doc.Issues.Take(5)) sb.Append("\n  · ").Append(i.Message);
            CheckText(g, 0, sb);
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITRASIMPORTAR", CommandFlags.Modal)]
        public void ImportCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Import;
                if (!OptionsForm.Edit("Importar rasante desde .RAS", ref o, "Dibuja sobre un perfil longitudinal la rasante de un fichero .RAS de el programa de referencia (con sus acuerdos parabólicos o circulares).")) return;
                Cfg.Import = o;
                var t = Prompts.Select("Designe el terreno del perfil (la polilínea del terreno): ", "LWPOLYLINE,POLYLINE");
                if (t == null || t.Length == 0) return;
                ObjectId created;
                CadUtil.Msg(RunImport(db, t[0], o, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunExport(Database db, ObjectId gradeId, GradeExportOptions o)
        {
            if (string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .RAS de salida.");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ProfileFrame frame; string warn;
                var g = GradeService.Load(tr, gradeId, out frame, out warn);
                tr.Commit();
                RasFile.Write(GradeRas.ToDocument(g), o.File.Trim(), o.Overwrite);
                return (warn != null ? "** " + warn + "\n" : "") + "Rasante «" + g.Name + "» exportada a " + o.File.Trim() + " (" + g.Vertices.Count + " vértices).";
            }
        }

        [CommandMethod("ITCP", "ITRASEXPORTAR", CommandFlags.Modal)]
        public void ExportCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Export;
                if (!OptionsForm.Edit("Exportar rasante a .RAS", ref o, "Escribe la rasante en un fichero .RAS de el programa de referencia (seis columnas, con la rama de salida de los acuerdos asimétricos).")) return;
                Cfg.Export = o;
                var ids = Prompts.Select("Designe la rasante: ", "LWPOLYLINE");
                if (ids == null || ids.Length == 0) return;
                CadUtil.Msg(RunExport(db, ids[0], o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Copiar terreno a rasante

        internal static string RunTerrain(Database db, ObjectId terrainId, GradeTerrainOptions o, out ObjectId created)
        {
            if (string.IsNullOrWhiteSpace(o.Name)) throw new FormatException("Indique el nombre de la rasante.");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var prof = ProfileAt(tr, terrainId);
                var g = GradeBuild.FromTerrain(GradeService.TerrainPoints(tr, prof), prof.Frame.Pk0, o.Offset);
                g.Name = o.Name.Trim();
                created = Place(tr, db, g, prof, o.Layer, false, o.Guitar);
                tr.Commit();
                return "Rasante «" + g.Name + "» copiada del terreno: " + g.Vertices.Count + " vértices" + (o.Offset != 0 ? ", con un desplazamiento de cota de " + F(o.Offset) + " m" : "") + ".";
            }
        }

        [CommandMethod("ITCP", "ITRASTERRENO", CommandFlags.Modal)]
        public void TerrainCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Terrain;
                if (!OptionsForm.Edit("Copiar terreno a rasante", ref o, "Crea una rasante con un vértice por punto del terreno del perfil (con un desplazamiento de cota); luego se puede editar.")) return;
                Cfg.Terrain = o;
                var t = Prompts.Select("Designe el terreno del perfil (la polilínea del terreno): ", "LWPOLYLINE,POLYLINE");
                if (t == null || t.Length == 0) return;
                ObjectId created;
                CadUtil.Msg(RunTerrain(db, t[0], o, out created));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Rasante en planta

        internal static string RunPlan(Database db, ObjectId axisId, ObjectId gradeId, GradePlanOptions o)
        {
            if (!(o.Interval > 0)) throw new FormatException("El intervalo debe ser positivo.");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                string aw, gw; ProfileFrame frame;
                var axis = AxisService.Load(tr, axisId, out aw);
                var g = GradeService.Load(tr, gradeId, out frame, out gw);
                CadUtil.EnsureLayer(tr, db, o.Layer, 3);
                var style = CadUtil.EnsureTextStyle(tr, db, "");
                var ms = CadUtil.ModelSpace(tr, db);
                double a = Math.Max(axis.StartPk, g.StartPk), b = Math.Min(axis.EndPk, g.EndPk);
                if (b <= a) throw new InvalidOperationException("El eje y la rasante no comparten ningún tramo de PK.");
                int n = 0;
                double first = Math.Ceiling(a / o.Interval) * o.Interval;
                var pks = new List<double> { a };
                for (double pk = first; pk < b - 1e-9; pk += o.Interval) if (pk > a + 1e-9) pks.Add(pk);
                pks.Add(b);
                foreach (double pk in pks)
                {
                    var p = AxisQuery.PointAt(axis, pk);
                    double z = GradeQuery.ElevationAt(g, pk);
                    if (double.IsNaN(z)) continue;
                    double rot = (100 - p.Azimuth) * Math.PI / 200;
                    var pos = new Point3d(p.X, p.Y, 0);
                    CadUtil.AddText(tr, db, ms, CadUtil.CleanSymbolName(o.Layer), style, "PK " + GeomUtil.FormatPk(pk) + "  Z " + z.ToString("F" + Math.Max(0, Math.Min(6, o.Decimals)), Inv),
                        pos, o.TextHeight, rot + Math.PI / 2, TextHorizontalMode.TextLeft, TextVerticalMode.TextBottom);
                    double ct = Math.Cos(rot + Math.PI / 2), st = Math.Sin(rot + Math.PI / 2);
                    CadUtil.AddLine(tr, ms, CadUtil.CleanSymbolName(o.Layer), new Point3d(p.X - ct * o.TextHeight * 0.5, p.Y - st * o.TextHeight * 0.5, 0), new Point3d(p.X, p.Y, 0));
                    n++;
                }
                tr.Commit();
                return "Rasante en planta: " + n + " rótulos entre PK " + F(a) + " y " + F(b) + " en la capa " + o.Layer + "." + (aw != null ? "\n** " + aw : "") + (gw != null ? "\n** " + gw : "");
            }
        }

        [CommandMethod("ITCP", "ITRASPLANTA", CommandFlags.Modal)]
        public void PlanCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Plan;
                if (!OptionsForm.Edit("Rasante en planta", ref o, "Rotula en planta, a lo largo de un eje (ITEJE), la cota de la rasante en cada intervalo de PK.")) return;
                Cfg.Plan = o;
                var ax = Prompts.Select("Designe el eje: ", "LWPOLYLINE,POLYLINE");
                if (ax == null || ax.Length == 0) return;
                var gr = Prompts.Select("Designe la rasante: ", "LWPOLYLINE");
                if (gr == null || gr.Length == 0) return;
                CadUtil.Msg(RunPlan(db, ax[0], gr[0], o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
