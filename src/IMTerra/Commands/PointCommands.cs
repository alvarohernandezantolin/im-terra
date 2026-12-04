using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.PointCommands))]

namespace IMTerra.Commands
{
    public class PointCommands
    {
        [CommandMethod("ITCP", "ITPUNIMP", CommandFlags.Modal)]
        public void ImportPoints()
        {
            var doc = CadUtil.Doc;
            var db = doc.Database;
            try
            {
                var s = AppSettings.Current;
                var draw = AppSettings.Clone(s.Points);
                string path;
                PointFormat fmt;
                bool byCodes;
                using (var f = new ImportPointsForm(s.Import, draw, s.Codes.DrawAfterImport))
                {
                    if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    path = f.FilePath;
                    fmt = f.Format;
                    byCodes = f.DrawByCodes;
                }
                s.Codes.DrawAfterImport = byCodes;
                s.Points = draw;
                s.Import.Fields = fmt.FieldsString;
                s.Import.Separator = fmt.Separator;
                s.Import.DecimalComma = fmt.DecimalComma;
                s.Import.SkipLines = fmt.SkipLines;
                s.Import.LastFile = path;
                AppSettings.Save();

                var errors = new List<string>();
                var pts = PointFile.Read(path, fmt, errors);
                foreach (var e in errors.Take(10)) CadUtil.Msg(e);
                if (errors.Count > 10) CadUtil.Msg("... y " + (errors.Count - 10) + " errores más.");
                if (pts.Count == 0) { CadUtil.Msg("No se ha leído ningún punto."); return; }

                int fromSurf = FillZ(db, pts, draw.ZFromSurface);
                MergeResult merge = null;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    int erased = 0;
                    if (draw.Operation == OperacionImportar.ReemplazarCapa)
                        erased = CadUtil.EraseOnLayer(tr, db, CadUtil.CleanSymbolName(draw.Layer),
                            e => e is BlockReference br && PointService.IsPoint(tr, br));
                    PointService.AutoName(pts, PointService.NextNumber(tr, db), draw.NamePrefix);
                    if (draw.Operation == OperacionImportar.Mezclar)
                    {
                        // Mezclar (spec 021, RF-9): solo entran los puntos con nombre y coordenadas X, Y nuevos; los existentes no cambian
                        var incoming = pts.Select(p => EditPoint.From(p)).ToList();
                        merge = MergeOps.Apply(PointService.AllEditPoints(tr, db), incoming);
                        pts = merge.Added.Select(p => p.ToRecord()).ToList();
                    }
                    PointService.Insert(tr, db, pts, draw);
                    tr.Commit();
                    if (erased > 0) CadUtil.Msg(erased + " puntos anteriores borrados de la capa " + draw.Layer + ".");
                }
                if (merge != null)
                {
                    CadUtil.Msg(merge.Info[0]);
                    foreach (var w in merge.Warnings.Take(15)) CadUtil.Msg(w);
                    if (merge.Warnings.Count > 15) CadUtil.Msg("... y " + (merge.Warnings.Count - 15) + " puntos más no importados.");
                }
                CadUtil.Msg(string.Format("{0} puntos importados de {1}{2}.", pts.Count, path,
                    fromSurf > 0 ? " (" + fromSurf + " con cota tomada de la superficie)" : ""));
                if (draw.ZoomAfter) ZoomTo(pts);
                // Dibujar por códigos los puntos recién importados, con la BDC y las opciones de ITPUNCOD (spec 010)
                if (byCodes) CodeCommands.DrawFromPoints(db, pts, s.Codes);
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        static int FillZ(Database db, List<PointRecord> pts, bool fromSurface)
        {
            if (!fromSurface || pts.All(p => p.HasZ)) return 0;
            var s = SurfaceManager.Get(db);
            if (s == null) return 0;
            int n = 0;
            foreach (var p in pts)
                if (!p.HasZ && s.TryGetZ(p.X, p.Y, out double z)) { p.Z = z; n++; }
            return n;
        }

        static void ZoomTo(IList<PointRecord> pts)
        {
            if (pts.Count == 0) return;
            Prompts.ZoomWindow(new Point3d(pts.Min(p => p.X), pts.Min(p => p.Y), 0), new Point3d(pts.Max(p => p.X), pts.Max(p => p.Y), 0));
        }

        [CommandMethod("ITCP", "ITPUNEXP", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ExportPoints()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var ids = Prompts.SelectOrAll("Seleccione puntos o entidades a exportar <Intro = todos los puntos>: ");
                if (ids == null) return;
                var s = AppSettings.Current;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    if (ids.Length == 0) ids = PointService.AllPointIds(tr, db).ToArray();
                    if (ids.Length == 0) { CadUtil.Msg("No hay puntos que exportar."); return; }
                    var sample = PointService.Collect(tr, ids.Take(200), new PointService.CollectOptions { IncludeAllEntities = true, TextAsZ = s.Export.TextAsZ });
                    var opt = AppSettings.Clone(s.Export);
                    using (var f = new ExportPointsForm(opt, sample, ids.Length))
                    {
                        if (AcApp.ShowModalDialog(null, f, false) != DialogResult.OK) return;
                    }
                    s.Export = opt;
                    AppSettings.Save();

                    var pts = PointService.Collect(tr, ids, new PointService.CollectOptions { IncludeAllEntities = opt.IncludeAllEntities, TextAsZ = opt.TextAsZ });
                    if (opt.RemoveDuplicates) pts = PointService.RemoveDuplicates(pts);
                    PointService.AutoName(pts, opt.StartNumber);
                    var fmt = new PointFormat
                    {
                        Fields = PointFormat.ParseFields(opt.Fields),
                        Separator = opt.Separator,
                        DecimalComma = opt.DecimalComma,
                        DecimalsXY = opt.DecimalsXY,
                        DecimalsZ = opt.DecimalsZ,
                        WriteHeader = opt.Header
                    };
                    PointFile.Write(opt.LastFile, pts, fmt);
                    CadUtil.Msg(string.Format("{0} puntos exportados a {1} (formato {2}).", pts.Count, opt.LastFile, fmt.FieldsString));
                    tr.Commit();
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPUNINS", CommandFlags.Modal)]
        public void InsertPoints()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var o = AppSettings.Current.Points;
                var surf = SurfaceManager.Get(db);
                string code = Prompts.String("Código para los nuevos puntos", "Insertado");
                if (code == null) return;
                int count = 0;
                while (true)
                {
                    if (!Prompts.Point("Posición del punto (Intro para terminar): ", out var p)) break;
                    double z = p.Z;
                    if (Math.Abs(z) < 1e-12)
                    {
                        double def = 0;
                        if (surf != null && surf.TryGetZ(p.X, p.Y, out double zs)) def = zs;
                        if (!Prompts.Double("Cota <" + CadUtil.F(def, 3) + ">: ", def, out z)) break;
                    }
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        var rec = new PointRecord { X = p.X, Y = p.Y, Z = z, Code = code };
                        rec.Name = (o.NamePrefix ?? "") + PointService.NextNumber(tr, db).ToString(CultureInfo.InvariantCulture);
                        PointService.Insert(tr, db, new[] { rec }, o);
                        tr.Commit();
                        CadUtil.Msg("Punto " + rec.Name + " insertado (Z=" + CadUtil.F(z, 3) + ").");
                    }
                    count++;
                }
                if (count > 0) CadUtil.Msg(count + " puntos insertados.");
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPUNCONV", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ConvertEntities()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var o = AppSettings.Current.Points;
                if (!OptionsForm.Edit("Convertir entidades a puntos", ref o,
                    "Se crea un punto en: bloques, puntos, vértices de polilíneas y líneas, caras 3D, círculos y textos.")) return;
                AppSettings.Current.Points = o;
                AppSettings.Save();
                var ids = Prompts.Select("Seleccione entidades a convertir: ");
                if (ids == null) return;
                bool textZ = Prompts.YesNo("¿Usar el valor de los textos como cota?", false);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pts = PointService.Collect(tr, ids, new PointService.CollectOptions { IncludeAllEntities = true, TextAsZ = textZ });
                    // Los puntos ITCP seleccionados no se duplican
                    pts = PointService.RemoveDuplicates(pts);
                    PointService.AutoName(pts, PointService.NextNumber(tr, db), o.NamePrefix);
                    PointService.Insert(tr, db, pts, o);
                    tr.Commit();
                    CadUtil.Msg(pts.Count + " puntos creados.");
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPUNVIS", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Visibility()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var o = AppSettings.Current.Points;
                if (!OptionsForm.Edit("Visibilidad de atributos de puntos", ref o,
                    "Se aplican 'Atributos visibles' y 'Altura de texto' a los puntos seleccionados.")) return;
                AppSettings.Current.Points = o;
                AppSettings.Save();
                var ids = Prompts.SelectOrAll("Seleccione puntos <Intro = todos>: ", "INSERT");
                if (ids == null) return;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    PointService.EnsureBlock(tr, db); // actualiza la definición si es antigua
                    var pids = ids.Length == 0 ? PointService.AllPointIds(tr, db)
                        : ids.Where(id => PointService.IsPoint(tr, (BlockReference)tr.GetObject(id, OpenMode.ForRead))).ToList();
                    int n = PointService.SetVisibility(tr, pids, o, true);
                    tr.Commit();
                    CadUtil.Msg(n + " puntos actualizados.");
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPUNINFO", CommandFlags.Modal)]
        public void Info()
        {
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var ids = PointService.AllPointIds(tr, db);
                if (ids.Count == 0) { CadUtil.Msg("No hay puntos ITCP en el dibujo."); return; }
                var pts = ids.Select(id => PointService.Read(tr, (BlockReference)tr.GetObject(id, OpenMode.ForRead))).ToList();
                var withZ = pts.Where(p => p.HasZ).ToList();
                CadUtil.Msg("Puntos: " + pts.Count + " (" + withZ.Count + " con cota)");
                CadUtil.Msg(string.Format(CultureInfo.InvariantCulture, "X: {0:F3} .. {1:F3}", pts.Min(p => p.X), pts.Max(p => p.X)));
                CadUtil.Msg(string.Format(CultureInfo.InvariantCulture, "Y: {0:F3} .. {1:F3}", pts.Min(p => p.Y), pts.Max(p => p.Y)));
                if (withZ.Count > 0)
                {
                    var lo = withZ.OrderBy(p => p.Z).First(); var hi = withZ.OrderBy(p => p.Z).Last();
                    CadUtil.Msg(string.Format(CultureInfo.InvariantCulture, "Z: {0:F3} (punto {1}) .. {2:F3} (punto {3})", lo.Z, lo.Name, hi.Z, hi.Name));
                }
                var codes = pts.GroupBy(p => p.Code ?? "").OrderByDescending(g => g.Count()).Take(15);
                CadUtil.Msg("Códigos: " + string.Join(", ", codes.Select(g => (g.Key.Length == 0 ? "(sin código)" : g.Key) + " " + g.Count())));
                int withInc = 0, withLink = 0; // spec 054
                foreach (var id in ids)
                {
                    var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    if (PointModifyService.ReadUncertainty(br) != null) withInc++;
                    if (PointModifyService.Links(br).Count > 0) withLink++;
                }
                CadUtil.Msg("Con incertidumbres: " + withInc + "; con hipervínculo: " + withLink);
                var dup = pts.GroupBy(p => p.Name).Where(g => g.Count() > 1).Select(g => g.Key).Take(10).ToList();
                if (dup.Count > 0) CadUtil.Msg("Nombres repetidos: " + string.Join(", ", dup));
                tr.Commit();
            }
        }
    }
}
