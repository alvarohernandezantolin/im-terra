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

[assembly: CommandClass(typeof(IMTerra.Commands.UtilCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Utilidades de dibujo de uso diario (spec 029b): elevar entidades a la superficie actual, rotular la pendiente, medir y rotular la longitud de polilíneas y
    /// aislar o limpiar capas con listas .CAP. El cálculo está en <c>IMTerra.Core\Utilities</c>; aquí se piden los datos y se modifica el dibujo.
    /// </summary>
    public class UtilCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static UtilSettings Cfg { get { return AppSettings.Current.Utils; } }

        // ------------------------------------------------------------------ Elevar a la superficie

        internal static string RunElevate(Database db, ISurface s, IEnumerable<ObjectId> ids, ElevOptions o)
        {
            if (s == null) throw new InvalidOperationException("No hay superficie actual: cárguela con ITSUPACT o créela con ITSUPCREAR.");
            ElevReport rep;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                rep = UtilService.Elevate(tr, s, ids, o);
                tr.Commit();
            }
            if (rep.Total == 0 && rep.Skipped + rep.Skipped3D == 0) throw new InvalidOperationException("No se ha designado ninguna entidad.");
            var sb = new StringBuilder();
            sb.Append(rep.Total).Append(" entidades elevadas (").Append(rep.Lines).Append(" líneas, ").Append(rep.Polylines).Append(" polilíneas pasadas a 3D, ")
              .Append(rep.Arcs).Append(" arcos y ").Append(rep.Polylines3D).Append(" polilíneas 3D).");
            if (rep.Outside > 0) sb.Append("\n** ").Append(rep.Outside).Append(" de ").Append(rep.Points).Append(" puntos quedan fuera de la superficie y conservan su cota");
            if (rep.Untouched > 0) sb.Append("; ").Append(rep.Untouched).Append(" entidades no tienen ningún punto dentro");
            if (rep.Outside > 0) sb.Append(".");
            if (rep.Skipped3D > 0) sb.Append("\n** ").Append(rep.Skipped3D).Append(" polilíneas 3D no se han tocado (active «Elevar también las polilíneas 3D»).");
            if (rep.Skipped > 0) sb.Append("\n** ").Append(rep.Skipped).Append(" entidades no son líneas, polilíneas ni arcos planos y se han ignorado.");
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITELEVSUP", CommandFlags.Modal)]
        public void ElevCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var s = Prompts.CurrentSurface(db);
                if (s == null) return;
                var o = Cfg.Elev;
                if (!OptionsForm.Edit("Elevar entidades a la superficie", ref o, "Asigna a cada vértice de líneas, polilíneas y arcos la cota de la superficie actual (las polilíneas 2D y los arcos pasan a polilínea 3D). Los vértices fuera de la superficie conservan su cota.")) return;
                Cfg.Elev = o;
                var ids = Prompts.Select("Designe las entidades que quiere elevar: ", "LINE,LWPOLYLINE,POLYLINE,ARC");
                if (ids == null || ids.Length == 0) return;
                CadUtil.Msg(RunElevate(db, s, ids, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Rotular pendiente

        internal static string RunSlopes(Database db, IList<double[]> segs, SlopeMarkOptions o)
        {
            if (segs.Count == 0) throw new InvalidOperationException("No hay ningún tramo: designe una línea o polilínea con cota o dos puntos con cota.");
            int n, skipped;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                n = UtilService.DrawSlopes(tr, db, segs, o, out skipped);
                tr.Commit();
            }
            return n + " pendientes rotuladas" + (skipped > 0 ? "; " + skipped + " tramos sin longitud en planta se han saltado" : "") + ".";
        }

        [CommandMethod("ITCP", "ITPENDIENTE", CommandFlags.Modal)]
        public void SlopeCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Slope;
                if (!OptionsForm.Edit("Rotular pendiente", ref o, "Rotula la pendiente en % (un decimal) de cada tramo de una línea o polilínea con cota, o entre dos puntos con cota, con una flecha hacia la cota menor.")) return;
                Cfg.Slope = o;
                var ids = Prompts.Select("Designe una línea o polilínea con cota o pulse Intro para dos puntos: ", "LINE,LWPOLYLINE,POLYLINE", true);
                if (ids == null) return;
                List<double[]> segs;
                if (ids.Length > 0)
                {
                    using (var tr = db.TransactionManager.StartTransaction()) { segs = UtilService.SlopeSegments(tr, ids); tr.Commit(); }
                }
                else
                {
                    Autodesk.AutoCAD.Geometry.Point3d p1, p2;
                    if (!Prompts.Point("Punto inicial (con cota): ", out p1)) return;
                    if (!Prompts.Point("Punto final (con cota): ", out p2, p1)) return;
                    segs = new List<double[]> { new[] { p1.X, p1.Y, p1.Z, p2.X, p2.Y, p2.Z } };
                }
                CadUtil.Msg(RunSlopes(db, segs, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Longitud de polilíneas

        static string F3(double v) { return v.ToString("0.000", Inv).PadLeft(12); }

        internal static string RunLength(Database db, IEnumerable<ObjectId> ids, LengthOptions o)
        {
            List<LengthRow> rows;
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                rows = UtilService.Measure(tr, ids);
                if (rows.Count == 0) throw new InvalidOperationException("No se ha designado ninguna polilínea.");
                if (o.Draw) n = UtilService.DrawLengthLabels(tr, db, rows, o);
                tr.Commit();
            }
            var sb = new StringBuilder("Longitud de Polilíneas: " + rows.Count + " entidades seleccionadas\n   Pol       Dist 2D       Dist 3D");
            foreach (var r in rows) sb.Append("\n").Append(("Pol " + r.N).PadRight(7)).Append(F3(r.L2)).Append(F3(r.L3));
            sb.Append("\nLongitud Total en 2D: ").Append(rows.Sum(r => r.L2).ToString("0.000", Inv));
            sb.Append("\nLongitud Total en 3D: ").Append(rows.Sum(r => r.L3).ToString("0.000", Inv));
            if (o.Draw) sb.Append("\n").Append(n).Append(" rótulos dibujados.");
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITLONGPOL", CommandFlags.Modal)]
        public void LengthCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Length;
                if (!OptionsForm.Edit("Longitud de polilíneas", ref o, "Calcula la longitud 2D y 3D de las polilíneas designadas, muestra el listado y rotula en el primer vértice de cada una «Pol n / Dist 2D / Dist 3D».")) return;
                Cfg.Length = o;
                var ids = Prompts.Select("Designe las polilíneas: ", "LWPOLYLINE,POLYLINE,LINE");
                if (ids == null || ids.Length == 0) return;
                CadUtil.Msg(RunLength(db, ids, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Aislar y limpiar capas

        /// <summary>Capas elegidas: la lista del cuadro, el .CAP cargado y las capas de las entidades designadas, resueltas contra las del dibujo.</summary>
        static List<string> ChosenLayers(Database db, LayerPickOptions o, IEnumerable<ObjectId> picked, List<string> warnings)
        {
            var wanted = LayerListEditor.SplitLayers(o.Layers);
            if (!string.IsNullOrWhiteSpace(o.LoadFile)) wanted.AddRange(LayerList.Read(o.LoadFile.Trim()));
            List<string> existing;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                existing = UtilService.ExistingLayers(tr, db);
                if (picked != null) wanted.AddRange(UtilService.LayersOf(tr, picked));
                tr.Commit();
            }
            var distinct = new List<string>();
            foreach (var w in wanted) if (!distinct.Contains(w, StringComparer.OrdinalIgnoreCase)) distinct.Add(w);
            List<string> found, missing;
            LayerList.Resolve(distinct, existing, out found, out missing);
            foreach (var m in missing) warnings.Add("La capa «" + m + "» no existe en el dibujo.");
            found = found.Where(f => f.IndexOf('|') < 0 || !warnings.Add2("La capa «" + f + "» es de una referencia externa y no se modifica.")).ToList();
            if (!string.IsNullOrWhiteSpace(o.SaveFile)) LayerList.Write(o.SaveFile.Trim(), found);
            return found;
        }

        static string WarningText(IList<string> warnings, int max = 6)
        {
            if (warnings.Count == 0) return "";
            var sb = new StringBuilder("\n** " + warnings.Count + " avisos:");
            foreach (string w in warnings.Take(max)) sb.Append("\n  · ").Append(w);
            if (warnings.Count > max) sb.Append("\n  · … y ").Append(warnings.Count - max).Append(" más");
            return sb.ToString();
        }

        internal static string RunLayers(Database db, LayerPickOptions o, IEnumerable<ObjectId> picked, bool isolate)
        {
            var warnings = new List<string>();
            var names = ChosenLayers(db, o, picked, warnings);
            if (names.Count == 0) throw new InvalidOperationException("No hay ninguna capa elegida" + (warnings.Count > 0 ? ":" + WarningText(warnings) : "."));
            string msg;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                if (isolate)
                {
                    string cur;
                    int n = UtilService.Isolate(tr, db, names, out cur);
                    msg = "Aislar capas: " + names.Count + " capas visibles y " + n + " congeladas" + (cur != null ? "; la capa actual pasa a ser «" + cur + "»" : "") + ".";
                }
                else
                {
                    int n = UtilService.Clean(tr, db, names);
                    msg = "Limpiar capas: " + n + " entidades borradas de " + names.Count + " capas.";
                }
                tr.Commit();
            }
            return msg + WarningText(warnings);
        }

        static void LayersCmd(bool isolate)
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = isolate ? Cfg.Isolate : Cfg.Clean;
                string title = isolate ? "Aislar capas" : "Limpiar capas";
                string help = isolate ? "Deja visibles solo las capas elegidas: congela todas las demás (menos la 0). Las listas .CAP se pueden guardar y cargar."
                                      : "Borra todas las entidades de las capas elegidas sin borrar las capas (también en capas congeladas o bloqueadas).";
                if (!OptionsForm.Edit(title, ref o, help)) return;
                if (isolate) Cfg.Isolate = o; else Cfg.Clean = o;
                ObjectId[] picked = null;
                if (o.PickEntities)
                {
                    picked = Prompts.Select("Designe entidades de las capas: ", null, true);
                    if (picked == null) return;
                }
                CadUtil.Msg(RunLayers(db, o, picked, isolate));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITCAPASAISLAR", CommandFlags.Modal)]
        public void IsolateCmd() { LayersCmd(true); }

        [CommandMethod("ITCP", "ITCAPASLIMPIAR", CommandFlags.Modal)]
        public void CleanCmd() { LayersCmd(false); }
    }

    static class UtilListExt
    {
        /// <summary>Añade el aviso y devuelve falso (para usarlo dentro de un filtro).</summary>
        public static bool Add2(this IList<string> l, string s) { l.Add(s); return false; }
    }
}
