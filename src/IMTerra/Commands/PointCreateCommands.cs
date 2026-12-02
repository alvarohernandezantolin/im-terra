using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.PointCreateCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Puntos ▸ Crear Puntos (spec 053): vértices de superficie, eje y perfiles transversales, eje y perfil longitudinal, atributos a texto y
    /// entrada de puntos. La lógica está en el núcleo (<see cref="PointConvert"/>, <see cref="AttributeText"/>, <see cref="PointEntryTable"/>);
    /// aquí se piden los datos y se dibuja en una transacción (<see cref="PointCreateService"/>).
    /// </summary>
    public class PointCreateCommands
    {
        static PointEditOptions Cfg { get { return AppSettings.Current.PointEdit; } }

        static string PointLayer { get { return CadUtil.CleanSymbolName(AppSettings.Current.Points.Layer); } }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is FormatException || ex is IOException || ex is SurfaceException || ex is InvalidDataException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static string Folder(Database db)
        {
            try { return string.IsNullOrEmpty(db.Filename) ? "" : Path.GetDirectoryName(db.Filename); } catch { return ""; }
        }

        static string AskFile(string title, string filter, string dir)
        {
            using (var dlg = new OpenFileDialog { Title = title, Filter = filter, InitialDirectory = dir ?? "" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
        }

        /// <summary>Texto de la línea de comandos: avisos y lo dibujado.</summary>
        static string Report(string what, ConvertResult r, PointCreateReport d)
        {
            var sb = new System.Text.StringBuilder(what + ": ");
            sb.Append(d.Points).Append(d.Points == 1 ? " punto creado" : " puntos creados");
            if (d.Profiles > 0) sb.Append(", ").Append(d.Profiles).Append(" perfiles en ").Append(PointCreateService.ProfileLayer);
            if (d.Contours > 0) sb.Append(" y el contorno en ").Append(PointCreateService.ContourLayer);
            sb.Append(".");
            if (r != null) foreach (string w in r.Points.Warnings) sb.Append("\n  ** ").Append(w);
            foreach (string w in d.Warnings.Take(5)) sb.Append("\n  ** ").Append(w);
            return sb.ToString();
        }

        // ------------------------------------------------------------- Vértices de superficie

        /// <summary>Puntos de los vértices de la superficie dada (la sonda y <c>ITPUNVERSUP</c>).</summary>
        internal static string RunVerSup(Database db, ISurface s, out ConvertResult res)
        {
            var o = new PointConvertOptions { Layer = PointLayer };
            var ex = PointCreateService.Existing(db);
            if (s is Tin) res = PointConvert.FromSurface((Tin)s, s.Name, ex, o);
            else if (s is GridDem) res = PointConvert.FromGrid((GridDem)s, s.Name, ex, o);
            else throw new InvalidOperationException("La superficie no es un TIN ni una malla.");
            var d = PointCreateService.Draw(db, res.Points, null, null);
            return Report("Convertir vértices de superficie", res, d);
        }

        [CommandMethod("ITCP", "ITPUNVERSUP", CommandFlags.Modal)]
        public void VerSup()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var s = Prompts.CurrentSurface(db, false);
                if (s == null)
                {
                    string p = AskFile("Elija la superficie", SurfaceIO.OpenFilter, Folder(db));
                    if (p == null) return;
                    s = SurfaceIO.Load(p);
                }
                var g = s as GridDem;
                if (g != null && g.ValidCount > 100000 && !Prompts.YesNo("La malla tiene " + g.ValidCount + " nodos con cota: ¿crear un punto por nodo?", false)) return;
                ConvertResult res;
                CadUtil.Msg(RunVerSup(db, s, out res));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Eje

        /// <summary>«Seleccione el eje [Fichero]»: un eje dibujado o un .EJE.</summary>
        static PlanAxis PickAxis(Database db, out string axisDir)
        {
            axisDir = Folder(db);
            var pe = new PromptEntityOptions("\nSeleccione el eje");
            pe.SetRejectMessage("\nTiene que ser una polilínea.");
            pe.AddAllowedClass(typeof(Polyline), true); pe.AddAllowedClass(typeof(Polyline2d), true);
            pe.Keywords.Add("Fichero");
            var r = CadUtil.Ed.GetEntity(pe);
            if (r.Status == PromptStatus.Keyword)
            {
                string p = AskFile("Fichero de eje", "Ejes de el programa de referencia (*.EJE)|*.EJE|Todos los ficheros|*.*", axisDir);
                if (p == null) return null;
                axisDir = Path.GetDirectoryName(p);
                return CrossCommands.LoadAxisFile(p);
            }
            if (r.Status != PromptStatus.OK) return null;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                string w;
                var axis = AxisService.Load(tr, r.ObjectId, out w);
                string ep = AxisService.EjePath(tr, r.ObjectId);
                tr.Commit();
                if (w != null) CadUtil.Msg("** " + w);
                if (!string.IsNullOrEmpty(ep)) try { axisDir = Path.GetDirectoryName(ep); } catch { }
                return axis;
            }
        }

        // ------------------------------------------------------------- Eje y transversales

        internal static CrossPointOptions Options(CrossPointsSettings o)
        {
            return new CrossPointOptions { PkStart = o.PkStart, PkEnd = o.PkEnd, Level = (int)o.Level, AssignCodes = o.AssignCodes, DrawProfiles = o.DrawProfiles, DrawContour = o.DrawContour, Layer = PointLayer };
        }

        internal static string RunEjeTra(Database db, PlanAxis axis, TraDocument tra, CrossPointsSettings o, out ConvertResult res)
        {
            res = PointConvert.FromCross(axis, tra, PointCreateService.Existing(db), Options(o));
            var d = PointCreateService.Draw(db, res.Points, res.Profiles, res.Contour);
            return Report("Convertir eje y perfiles transversales", res, d);
        }

        [CommandMethod("ITCP", "ITPUNEJETRA", CommandFlags.Modal)]
        public void EjeTra()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                string dir;
                var axis = PickAxis(db, out dir);
                if (axis == null) return;
                string p = AskFile("Perfiles transversales", "Perfiles transversales de el programa de referencia (*.TRA)|*.TRA|Todos los ficheros|*.*", dir);
                if (p == null) return;
                var tra = TraFile.Read(p);
                var o = Cfg.CrossPoints;
                if (!OptionsForm.Edit("Convertir eje y perfiles transversales a puntos", ref o, "Crea un punto por vértice de cada perfil del .TRA: en su PK, a su distancia del eje (positiva a la derecha) y con su cota. El nombre sigue a la fila del fichero (los puntos que coinciden a 1 mm o menos con otro no se crean). Si se pide, dibuja cada perfil en planta y el contorno.")) return;
                Cfg.CrossPoints = o; AppSettings.Save();
                ConvertResult res;
                CadUtil.Msg(RunEjeTra(db, axis, tra, o, out res));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Eje y longitudinal

        internal static string RunEjeLon(Database db, PlanAxis axis, LonDocument lon, ProfilePointsSettings o, out ConvertResult res)
        {
            res = PointConvert.FromProfile(axis, lon, PointCreateService.Existing(db), new ProfilePointOptions { PkStart = o.PkStart, PkEnd = o.PkEnd, Level = (int)o.Level, Layer = PointLayer });
            var d = PointCreateService.Draw(db, res.Points, null, null);
            return Report("Convertir eje y perfil longitudinal", res, d);
        }

        [CommandMethod("ITCP", "ITPUNEJELON", CommandFlags.Modal)]
        public void EjeLon()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                string dir;
                var axis = PickAxis(db, out dir);
                if (axis == null) return;
                string p = AskFile("Perfil longitudinal", "Perfiles longitudinales de el programa de referencia (*.LON)|*.LON|Todos los ficheros|*.*", dir);
                if (p == null) return;
                var lon = LonFile.Read(p);
                var o = Cfg.ProfilePoints;
                if (!OptionsForm.Edit("Convertir eje y perfil longitudinal a puntos", ref o, "Crea un punto por vértice del perfil longitudinal sobre el eje, en su PK, con su cota y su código. Los vértices con el PK a más de 1 mm fuera del eje no dan punto.")) return;
                Cfg.ProfilePoints = o; AppSettings.Save();
                ConvertResult res;
                CadUtil.Msg(RunEjeLon(db, axis, lon, o, out res));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Atributos a texto

        internal static string RunAttrText(Database db, IEnumerable<ObjectId> ids, AttrTextSettings o, out PointCreateReport rep)
        {
            rep = PointCreateService.AttributesToText(db, ids, PointCreateService.Options(o));
            string s = "Convertir atributos a texto: " + rep.SimplePoints + " puntos simples y " + rep.Texts + " textos";
            if (rep.Erased > 0) s += "; " + rep.Erased + " puntos borrados";
            return s + ".";
        }

        [CommandMethod("ITCP", "ITPUNATRTXT", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void AttrText()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.AttrText;
                if (!OptionsForm.Edit("Convertir atributos a texto", ref o, "Convierte cada punto de IM-Terra en un punto simple del CAD y un texto por atributo visible (nombre, cota y código), con su posición, altura y estilo, en las capas indicadas. Con «Borrar puntos» desaparecen los puntos de IM-Terra.")) return;
                Cfg.AttrText = o; AppSettings.Save();
                var ids = Prompts.SelectOrAll("Seleccione los puntos <Intro = todos>: ", "INSERT");
                if (ids == null) return;
                List<ObjectId> list;
                if (ids.Length > 0) list = ids.ToList();
                else using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { list = PointService.AllPointIds(tr, db); tr.Commit(); }
                if (list.Count == 0) { CadUtil.Msg("No hay puntos de IM-Terra."); return; }
                PointCreateReport rep;
                CadUtil.Msg(RunAttrText(db, list, o, out rep));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Entrada de puntos

        internal static string RunEntry(Database db, PointEntryTable table, out PointCreateReport rep)
        {
            var r = new EditResult();
            r.Added.AddRange(table.ToPoints(PointLayer));
            rep = PointCreateService.Draw(db, r, null, null);
            string s = "Entrada de puntos: " + rep.Points + (rep.Points == 1 ? " punto creado." : " puntos creados.");
            foreach (string w in table.Warnings()) s += "\n  ** " + w;
            return s;
        }

        [CommandMethod("ITCP", "ITPUNENTRADA", CommandFlags.Modal)]
        public void Entry()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var ex = PointCreateService.Existing(db);
                var table = new PointEntryTable(ex.Select(p => p.Name), ex.Select(p => new[] { p.X, p.Y }));
                using (var f = new PointEntryForm(table, ex))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                }
                if (table.Rows.Count == 0) { CadUtil.Msg("Entrada de puntos: la tabla está vacía."); return; }
                PointCreateReport rep;
                CadUtil.Msg(RunEntry(db, table, out rep));
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
