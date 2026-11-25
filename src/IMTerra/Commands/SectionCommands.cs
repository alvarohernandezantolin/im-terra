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

[assembly: CommandClass(typeof(IMTerra.Commands.SectionCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Plataformas y taludes (spec 007): líneas de la plataforma en planta, secciones transversales, superficie de proyecto y .TRA modificado de el programa de referencia.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Section</c>); aquí se piden los datos y se escribe el resultado en una transacción.
    /// </summary>
    public class SectionCommands
    {
        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static RoadSectionSettings Cfg { get { return AppSettings.Current.Sections; } }

        static bool Pick(out ObjectId axis, out ObjectId grade)
        {
            axis = grade = ObjectId.Null;
            var ax = Prompts.Select("Designe el eje: ", "LWPOLYLINE,POLYLINE");
            if (ax == null || ax.Length == 0) return false;
            var gr = Prompts.Select("Designe la rasante: ", "LWPOLYLINE");
            if (gr == null || gr.Length == 0) return false;
            axis = ax[0]; grade = gr[0];
            return true;
        }

        // ------------------------------------------------------------------ Planta

        internal static string RunPlan(Database db, ObjectId axisId, ObjectId gradeId, SectionPlanOptions o)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var inp = SectionService.Load(tr, db, axisId, gradeId, o);
                var secs = SectionService.Compute(inp, o.Level == NivelSeccion.Tierra);
                if (secs.Count < 2) throw new InvalidOperationException("Hacen falta al menos dos secciones.");
                int n = SectionService.DrawPlan(tr, db, inp.Axis, secs, o.LayerPrefix);
                tr.Commit();
                return "Plataforma y taludes: " + n + " líneas 3D de " + secs.Count + " secciones (PK " + SectionService.F(secs[0].Pk) + " a " + SectionService.F(secs[secs.Count - 1].Pk) + ", nivel " + o.Level + ")." + SectionService.WarningText(inp.Warnings);
            }
        }

        [CommandMethod("ITCP", "ITSECPLANTA", CommandFlags.Modal)]
        public void PlanCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                if (Prompts.CurrentSurface(db) == null) return;
                var o = Cfg.Plan;
                if (!OptionsForm.Edit("Plataforma y taludes en planta", ref o, "Calcula la sección de proyecto de cada PK (plataforma, subrasante, pie de firme y taludes hasta el terreno) y dibuja una línea 3D por código a lo largo del eje.")) return;
                Cfg.Plan = o;
                if (!Pick(out var ax, out var gr)) return;
                CadUtil.Msg(RunPlan(db, ax, gr, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Dibujar secciones

        internal static string RunDraw(Database db, ObjectId axisId, ObjectId gradeId, Point3d origin, SectionDrawOptions o)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var inp = SectionService.Load(tr, db, axisId, gradeId, o);
                var secs = SectionService.Compute(inp, o.Level == NivelSeccion.Tierra);
                int n = SectionService.DrawSections(tr, db, inp, secs, origin, o);
                tr.Commit();
                return "Secciones transversales: " + n + " dibujadas (terreno en gris, proyecto en rojo)." + SectionService.WarningText(inp.Warnings);
            }
        }

        [CommandMethod("ITCP", "ITSECDIBUJAR", CommandFlags.Modal)]
        public void DrawCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                if (Prompts.CurrentSurface(db) == null) return;
                var o = Cfg.Draw;
                if (!OptionsForm.Edit("Secciones transversales", ref o, "Dibuja, en una hoja de columnas, el terreno y la sección de proyecto de cada PK, con las cotas relativas a la rasante.")) return;
                Cfg.Draw = o;
                if (!Pick(out var ax, out var gr)) return;
                if (!Prompts.Point("Esquina superior izquierda de la hoja: ", out var p)) return;
                CadUtil.Msg(RunDraw(db, ax, gr, p, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Superficie

        internal static string RunSurface(Database db, ObjectId axisId, ObjectId gradeId, SectionSurfaceOptions o)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var inp = SectionService.Load(tr, db, axisId, gradeId, o);
                var secs = SectionService.Compute(inp, o.Level == NivelSeccion.Tierra);
                int n = SectionService.DrawSurface(tr, db, inp.Axis, secs, o.Layer);
                tr.Commit();
                return "Superficie de proyecto: " + n + " caras 3D de " + secs.Count + " secciones en la capa " + o.Layer + "." + SectionService.WarningText(inp.Warnings);
            }
        }

        [CommandMethod("ITCP", "ITSECSUPERFICIE", CommandFlags.Modal)]
        public void SurfaceCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                if (Prompts.CurrentSurface(db) == null) return;
                var o = Cfg.Surface;
                if (!OptionsForm.Edit("Superficie de proyecto", ref o, "Une las secciones consecutivas con caras 3D: plataforma, firme y taludes.")) return;
                Cfg.Surface = o;
                if (!Pick(out var ax, out var gr)) return;
                CadUtil.Msg(RunSurface(db, ax, gr, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Exportar

        internal static string RunExport(Database db, ObjectId axisId, ObjectId gradeId, SectionExportOptions o)
        {
            if (string.IsNullOrWhiteSpace(o.File)) throw new FormatException("Indique el fichero .TRA de salida.");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var inp = SectionService.Load(tr, db, axisId, gradeId, o);
                var secs = SectionService.Compute(inp, o.Level == NivelSeccion.Tierra);
                string path = o.File.Trim();
                SectionTra.Write(secs, path, AxisService.EjePath(tr, axisId), null, o.Overwrite);
                tr.Commit();
                return "Terreno modificado exportado a " + path + ": " + secs.Count + " perfiles, " + secs.Sum(s => s.Points.Count) + " puntos (nivel " + o.Level + ")." + SectionService.WarningText(inp.Warnings);
            }
        }

        [CommandMethod("ITCP", "ITSECEXPORTAR", CommandFlags.Modal)]
        public void ExportCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                if (Prompts.CurrentSurface(db) == null) return;
                var o = Cfg.Export;
                if (!OptionsForm.Edit("Exportar el terreno modificado", ref o, "Escribe un .TRA con las secciones de proyecto (PK, desplazamiento, cota y código de cada punto), como el terreno modificado de el programa de referencia.")) return;
                Cfg.Export = o;
                if (!Pick(out var ax, out var gr)) return;
                CadUtil.Msg(RunExport(db, ax, gr, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
