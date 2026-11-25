using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.SheetCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Hojas (spec 029a): dibujar el esquema de hojas sobre una zona, renumerarlo y borrar hojas; después, presentaciones, partir el dibujo y guardar cada hoja.
    /// La geometría (matriz, numeración, asignación de entidades y partido) está en <c>IMTerra.Core\Sheets</c>; aquí se piden los datos y se dibuja.
    /// </summary>
    public class SheetCommands
    {
        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static SheetSettings Cfg { get { return AppSettings.Current.Sheets; } }

        static void CheckPrefix(string prefix)
        {
            if (!SheetNames.ValidPrefix(prefix)) throw new ArgumentException("El prefijo no puede contener «:» ni «\\».");
        }

        // ------------------------------------------------------------------ Dibujar el esquema

        /// <summary>Dibuja el esquema sobre la zona (dos esquinas) y con las entidades indicadas (null = todo el espacio modelo). Devuelve el mensaje final.</summary>
        internal static string RunDraw(Database db, SheetDrawOptions o, double xa, double ya, double xb, double yb, IEnumerable<ObjectId> only, bool replaceExisting)
        {
            CheckPrefix(o.Prefix);
            if (Math.Abs(xa - xb) < 1e-9 && Math.Abs(ya - yb) < 1e-9) throw new InvalidOperationException("Debe designar una ventana.");
            double w, h;
            SheetFormats.Size(o.Format, o.Width, o.Height, out w, out h);
            var grid = SheetGrid.Create(xa, ya, xb, yb, w, h, o.Scale, o.Rounding);
            int estRows, estCols;
            SheetGrid.Estimate(xa, ya, xb, yb, w, h, o.Scale, out estRows, out estCols);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var existing = SheetService.Read(tr, db);
                if (existing.Count > 0)
                {
                    if (!replaceExisting) throw new InvalidOperationException("Ya hay un esquema de hojas en el dibujo.");
                    SheetService.Erase(tr, existing);
                }
                var items = SheetService.Items(tr, db, only);
                var touched = SheetService.Touched(grid, items);
                if (touched.Count == 0) throw new InvalidOperationException("No hay entidades en la zona designada: no se crea ninguna hoja.");
                var sheets = grid.Sheets.Where(s => touched.Contains(s.Index)).ToList();
                var nums = SheetNumbering.Number(sheets, SheetFormats.ToCore(o.Sense));
                int n = SheetService.Draw(tr, db, sheets, nums, o.Prefix, o.Layer, o.TextHeight, o.Scale);
                tr.Commit();
                return n + " hojas creadas (matriz de " + grid.Rows + " × " + grid.Cols + ", estimación " + estRows + " × " + estCols + ").";
            }
        }

        [CommandMethod("ITCP", "ITHOJAS", CommandFlags.Modal)]
        public void DrawCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Draw;
                if (!OptionsForm.Edit("Esquema de hojas", ref o, "Dibuja una matriz de hojas (marco y número) sobre la zona que indique; solo se dibujan las hojas que contienen alguna parte de alguna entidad del dibujo.")) return;
                Cfg.Draw = o;
                CheckPrefix(o.Prefix);
                double xa, ya, xb, yb;
                IEnumerable<ObjectId> only = null;
                if (o.Window == VentanaHojas.Entidades)
                {
                    var ids = Prompts.Select("Designe las entidades que cubrirán las hojas: ");
                    if (ids == null || ids.Length == 0) return;
                    xa = ya = double.MaxValue; xb = yb = double.MinValue;
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        foreach (var id in ids)
                        {
                            var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                            if (e == null) continue;
                            try
                            {
                                var ex = e.GeometricExtents;
                                xa = Math.Min(xa, ex.MinPoint.X); ya = Math.Min(ya, ex.MinPoint.Y); xb = Math.Max(xb, ex.MaxPoint.X); yb = Math.Max(yb, ex.MaxPoint.Y);
                            }
                            catch { }
                        }
                        tr.Commit();
                    }
                    if (xa > xb) throw new InvalidOperationException("Las entidades designadas no tienen extensión.");
                    only = ids;
                }
                else
                {
                    Autodesk.AutoCAD.Geometry.Point3d p1, p2;
                    if (!Prompts.Point("Origen de las hojas: ", out p1)) return;
                    if (!Prompts.Point("Fin de las hojas: ", out p2, p1)) return;
                    xa = p1.X; ya = p1.Y; xb = p2.X; yb = p2.Y;
                }
                bool replace = false;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    bool has = SheetService.Read(tr, db).Count > 0;
                    tr.Commit();
                    if (has)
                    {
                        if (!Prompts.YesNo("¿Quiere borrar los esquemas de hojas existentes?", true)) return;
                        replace = true;
                    }
                }
                CadUtil.Msg(RunDraw(db, o, xa, ya, xb, yb, only, replace));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Renumerar

        internal static string RunNumber(Database db, SheetNumberOptions o)
        {
            CheckPrefix(o.Prefix);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var recs = SheetService.Read(tr, db);
                if (recs.Count == 0) throw new InvalidOperationException("No hay hojas dibujadas.");
                int n = SheetService.Renumber(tr, db, recs, SheetFormats.ToCore(o.Sense), o.Prefix, o.TextHeight);
                tr.Commit();
                return n + " hojas numeradas.";
            }
        }

        [CommandMethod("ITCP", "ITHOJASNUM", CommandFlags.Modal)]
        public void NumberCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Number;
                if (!OptionsForm.Edit("Renumerar hojas", ref o, "Renumera las hojas del esquema (por ejemplo, tras borrar alguna) con el sentido y el prefijo elegidos.")) return;
                Cfg.Number = o;
                CadUtil.Msg(RunNumber(db, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Presentaciones

        internal static string RunLayouts(Database db, SheetLayoutOptions o)
        {
            List<SheetRec> recs;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                recs = SheetService.Read(tr, db);
                tr.Commit();
            }
            if (recs.Count == 0) throw new InvalidOperationException("No existen hojas de cartografía en el dibujo.");
            recs = recs.OrderBy(r => SheetLayouts.NumberOf(r.Label) < 0 ? int.MaxValue : SheetLayouts.NumberOf(r.Label)).ThenBy(r => r.Label, StringComparer.OrdinalIgnoreCase).ToList();
            if (o.Range == RangoHojas.Intervalo)
            {
                if (o.Last < o.First) throw new ArgumentException("La hoja final no puede ser menor que la inicial.");
                recs = recs.Where(r => { int n = SheetLayouts.NumberOf(r.Label); return n >= o.First && n <= o.Last; }).ToList();
                if (recs.Count == 0) throw new InvalidOperationException("No hay hojas en el intervalo indicado.");
            }
            var warnings = new List<string>();
            int skipped;
            int made = SheetLayouts.Create(db, recs, o.Update, o.Margin, o.TitleBlock, warnings, out skipped);
            string msg = made + " presentaciones creadas" + (skipped > 0 ? " (" + skipped + " ya existían y no se han actualizado)" : "") + ".";
            if (warnings.Count > 0) msg += "\n** " + warnings.Count + " avisos:" + string.Concat(warnings.Take(6).Select(x => "\n  · " + x)) + (warnings.Count > 6 ? "\n  · … y " + (warnings.Count - 6) + " más" : "");
            return msg;
        }

        [CommandMethod("ITCP", "ITHOJASPRES", CommandFlags.Modal)]
        public void LayoutsCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Layouts;
                if (!OptionsForm.Edit("Presentaciones en espacio papel", ref o, "Crea una presentación por hoja del esquema, con el texto de la hoja como nombre, el papel que le corresponde y una ventana encuadrada al marco a la escala del esquema.")) return;
                Cfg.Layouts = o;
                CadUtil.Msg(RunLayouts(db, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Partir y guardar

        [CommandMethod("ITCP", "ITHOJASPARTIR", CommandFlags.Modal)]
        public void SplitCmd()
        {
            try { CadUtil.Msg(SheetSaver.SplitDrawing(CadUtil.Doc.Database)); }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunSave(Database db, SheetSaveOptions o)
        {
            var warnings = new List<string>();
            string msg = SheetSaver.Save(db, o.FileBase, o.Overwrite, warnings);
            if (warnings.Count > 0) msg += "\n** " + warnings.Count + " avisos:" + string.Concat(warnings.Take(6).Select(x => "\n  · " + x)) + (warnings.Count > 6 ? "\n  · … y " + (warnings.Count - 6) + " más" : "");
            return msg;
        }

        [CommandMethod("ITCP", "ITHOJASGUARDAR", CommandFlags.Modal)]
        public void SaveCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Save;
                if (string.IsNullOrWhiteSpace(o.FileBase) && !string.IsNullOrEmpty(db.Filename))
                    o.FileBase = Path.Combine(Path.GetDirectoryName(db.Filename) ?? "", Path.GetFileNameWithoutExtension(db.Filename) + "_");
                if (!OptionsForm.Edit("Guardar hojas", ref o, "Parte el dibujo por los bordes de las hojas y guarda cada hoja en un .dwg (nombre elegido + texto de la hoja). Las entidades guardadas desaparecen del dibujo; así se ve si alguna no ha entrado en ninguna hoja.")) return;
                Cfg.Save = o;
                CadUtil.Msg(RunSave(db, o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Borrar hojas

        /// <summary>Borra las hojas a las que pertenecen las entidades dadas (marco o texto); con <c>renumber</c>, renumera las que quedan.</summary>
        internal static string RunDelete(Database db, IEnumerable<ObjectId> picked, SheetNumberOptions renumber)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var all = SheetService.Read(tr, db);
                if (all.Count == 0) throw new InvalidOperationException("No hay hojas dibujadas.");
                var ids = new HashSet<int>();
                foreach (var id in picked)
                {
                    double sc;
                    int sid = SheetService.XId(tr.GetObject(id, OpenMode.ForRead), out sc);
                    if (sid >= 0) ids.Add(sid);
                }
                if (ids.Count == 0) throw new InvalidOperationException("No se ha designado ninguna hoja (marco o número).");
                int n = SheetService.Erase(tr, all.Where(r => ids.Contains(r.Id)));
                string msg = n + " hojas borradas.";
                if (renumber != null)
                {
                    var left = all.Where(r => !ids.Contains(r.Id)).ToList();
                    if (left.Count > 0) msg += " " + SheetService.Renumber(tr, db, left, SheetFormats.ToCore(renumber.Sense), renumber.Prefix, renumber.TextHeight) + " hojas numeradas.";
                }
                tr.Commit();
                return msg;
            }
        }

        [CommandMethod("ITCP", "ITHOJASBORRAR", CommandFlags.Modal)]
        public void DeleteCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Delete;
                if (!OptionsForm.Edit("Borrar hojas", ref o, "Borra hojas del esquema: designe el marco o el número de cada hoja.")) return;
                Cfg.Delete = o;
                var ids = Prompts.Select("Designe el marco o el número de las hojas que quiere borrar: ", "LWPOLYLINE,TEXT");
                if (ids == null || ids.Length == 0) return;
                CadUtil.Msg(RunDelete(db, ids, o.Renumber ? Cfg.Number : null));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
