using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.LonSheetCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Longitudinales ▸ Dibujo (spec 064d): <c>ITPERHOJAS</c> (Dibujar Hojas de Cartografía: los marcos de las hojas de papel del perfil sobre la planta del
    /// eje, como el programa de referencia) e <c>ITPERSECCION</c> (Dibujar Sección en Perfil: la sección terminada de un PK del segmento sobre su perfil compuesto). El cálculo está
    /// en <see cref="CartoSheets"/>, <see cref="PaperFormats"/> y <see cref="ProfileSection"/>.
    /// </summary>
    public class LonSheetCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        internal const string SheetKind = "HOJACARTO";
        internal const string SectionKind = "SECCION";
        static LonToolsSettings Cfg { get { return AppSettings.Current.Longitudinales; } }
        static string F(double v) { return v.ToString("0.###", Inv); }

        /// <summary>Formatos de papel: los de <c>HOJAS.DAT</c> de el programa de referencia si está instalado; si no, los mismos valores.</summary>
        internal static List<PaperFormat> Formats() { return PaperFormats.Load(BdcLocator.Defaultel programa de referenciaRoots(), BdcLocator.DefaultLanguages()); }

        // ------------------------------------------------------------------ Dibujar Hojas de Cartografía

        /// <summary>Dibuja los marcos de las hojas sobre el eje. Devuelve el mensaje y, en <paramref name="sheets"/>, las hojas calculadas.</summary>
        internal static string RunSheets(Database db, PlanAxis axis, LonSheetsOptions o, IList<PaperFormat> formats, out List<CartoSheet> sheets)
        {
            var f = PaperFormats.ByName(formats, o.Paper);
            if (f == null) throw new ArgumentException("No hay un formato de papel «" + o.Paper + "». Los que hay: " + string.Join(", ", formats.Select(x => x.Name)) + ".");
            double len = o.LengthPerSheet > 0 ? o.LengthPerSheet : CartoSheets.LengthPerSheet(f, o.HorizontalScale);
            double occ = o.Occupation > 0 ? o.Occupation : CartoSheets.Occupation(f);
            if (occ > f.Height + 1e-9) throw new ArgumentException("La altura del recinto de la cartografía no puede ser superior a la altura de la hoja (" + F(f.Height) + " mm).");
            sheets = CartoSheets.Build(axis, axis.StartPk, axis.EndPk, len, o.Before, o.After, occ, o.HorizontalScale);
            int paper = formats.ToList().IndexOf(f);
            int cleaned = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                string layer = LonDrawnCommands.LayerOr(tr, db, o.Layer);
                CadUtil.EnsureRegApp(tr, db); // con el eje de un fichero el dibujo puede no tenerla, y AutoCAD no admite datos extendidos sin registrar
                var ms = CadUtil.ModelSpace(tr, db);
                if (o.CleanLayer)
                    foreach (ObjectId id in ms)
                    {
                        if (id.IsErased) continue;
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (e == null || !string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase) || CadUtil.XKind(e) != SheetKind) continue;
                        e.UpgradeOpen(); e.Erase(); cleaned++;
                    }
                foreach (var s in sheets)
                {
                    var xd = new[]
                    {
                        new TypedValue((int)DxfCode.ExtendedDataReal, o.HorizontalScale), new TypedValue((int)DxfCode.ExtendedDataReal, o.VerticalScale),
                        new TypedValue((int)DxfCode.ExtendedDataReal, o.Before), new TypedValue((int)DxfCode.ExtendedDataReal, o.After),
                        new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)Math.Max(0, paper)), new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)s.Index)
                    };
                    var pl = new Polyline { Layer = layer, Closed = true };
                    for (int k = 0; k < 4; k++) pl.AddVertexAt(k, new Point2d(s.Corners[k][0], s.Corners[k][1]), 0, 0, 0);
                    ms.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
                    CadUtil.SetXData(pl, SheetKind, xd);
                    if (o.NumberHeight > 0)
                    {
                        double cx = s.Corners.Average(q => q[0]), cy = s.Corners.Average(q => q[1]);
                        double rot = Math.Atan2(s.Corners[1][1] - s.Corners[0][1], s.Corners[1][0] - s.Corners[0][0]);
                        var t = CadUtil.AddText(tr, db, ms, layer, db.Textstyle, (s.Index + 1).ToString(Inv), new Point3d(cx, cy, 0), o.NumberHeight * o.HorizontalScale / 1000.0, rot,
                            TextHorizontalMode.TextCenter, TextVerticalMode.TextVerticalMid);
                        CadUtil.SetXData(t, SheetKind, xd);
                    }
                }
                tr.Commit();
            }
            return sheets.Count + " hojas " + f.Name + " a 1:" + F(o.HorizontalScale) + ": " + F(len) + " m de perfil por hoja, solapes " + F(o.Before) + " y " + F(o.After)
                + " m, ocupación " + F(occ) + " mm" + (cleaned > 0 ? " (borradas " + cleaned + " entidades de hojas anteriores)" : "") + ".";
        }

        [CommandMethod("ITCP", "ITPERHOJAS", CommandFlags.Modal)]
        public void SheetsCmd()
        {
            try
            {
                var o = Cfg.Sheets;
                var formats = Formats();
                if (!OptionsForm.Edit("Hojas de Cartografía", ref o, "Dibuja sobre la planta del eje los marcos de las hojas de papel del perfil (formatos de HOJAS.DAT de el programa de referencia), con su solape, como «Dibujar Hojas de Cartografía» de el programa de referencia. Formatos: " + string.Join(", ", formats.Select(x => x.Name)) + ".")) return;
                Cfg.Sheets = o;
                AppSettings.Save();
                var axis = AxisNormCommands.PickAxisOrFile(CadUtil.Doc.Database, "Seleccione eje/Fichero: ");
                if (axis == null) return;
                List<CartoSheet> sheets;
                CadUtil.Msg(RunSheets(CadUtil.Doc.Database, axis, o, formats, out sheets));
            }
            catch (System.Exception ex) { LonDrawnCommands.Fail(ex); }
        }

        // ------------------------------------------------------------------ Dibujar Sección en Perfil

        /// <summary>Dibuja la sección del PK del punto (<paramref name="x"/>, <paramref name="y"/>) del perfil y la registra en su vínculo. Devuelve el texto.</summary>
        internal static ProfileSectionResult RunSection(Database db, LonDrawnCommands.Picked p, SegmentData d, double x, double y, LonSectionOptions o)
        {
            double pk, z;
            p.Frame.FromDrawing(x, y, out pk, out z);
            var r = ProfileSection.At(d, pk, new AreaOptions());
            var g = ProfileSection.Drawing(r, x, y, p.Frame.Exaggeration, o.Margin, o.TextHeight);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                long seed = db.Handseed.Value;
                string layer = LonDrawnCommands.LayerOr(tr, db, o.Layer);
                var ms = CadUtil.ModelSpace(tr, db);
                BlockTableRecord owner = ms;
                double dx = 0, dy = 0;
                if (o.AsBlock)
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
                    owner = new BlockTableRecord { Name = "*U", Origin = Point3d.Origin };
                    bt.Add(owner); tr.AddNewlyCreatedDBObject(owner, true);
                    dx = -x; dy = -y;
                }
                Action<IList<double[]>, bool> Poly = (pts, closed) =>
                {
                    if (pts.Count < 2) return;
                    var pl = new Polyline { Layer = layer, Closed = closed };
                    for (int k = 0; k < pts.Count; k++) pl.AddVertexAt(k, new Point2d(pts[k][0] + dx, pts[k][1] + dy), 0, 0, 0);
                    owner.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
                };
                if (o.Terrain) Poly(g.Terrain, false);
                if (o.Section) Poly(g.Section, false);
                if (o.Frame) Poly(g.Frame, true);
                if (o.Texts)
                    CadUtil.AddText(tr, db, owner, layer, db.Textstyle, r.Text, new Point3d(g.TextAt[0] + dx, g.TextAt[1] + dy, 0), o.TextHeight, 0,
                        TextHorizontalMode.TextCenter, TextVerticalMode.TextVerticalMid);
                if (o.AsBlock)
                {
                    var br = new BlockReference(new Point3d(x, y, 0), owner.ObjectId) { Layer = layer };
                    ms.AppendEntity(br); tr.AddNewlyCreatedDBObject(br, true);
                    CadUtil.SetXData(br, SectionKind, new TypedValue((int)DxfCode.ExtendedDataReal, r.UsedPk));
                }
                if (p.Link != null)
                    ProfileLinkService.Register(tr, db, p.Key, p.Link, SectionKind, "PK " + F(r.UsedPk), ProfileLinkService.CreatedSince(tr, db, seed));
                tr.Commit();
            }
            return r;
        }

        /// <summary>El segmento del perfil: el de su vínculo (lo guarda <c>ITSEGPERFILES</c>) o uno elegido, que se guarda en el vínculo.</summary>
        internal static SegmentData SegmentOf(Database db, LonDrawnCommands.Picked p, string path)
        {
            string folder;
            var seg = SegmentCommands.LoadSegment(path, out folder);
            if (p.Link != null && !string.Equals(p.Link.SegmentPath, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    p.Link.SegmentPath = Path.GetFullPath(path);
                    ProfileLinkService.Update(tr, db, p.Key, p.Link);
                    tr.Commit();
                }
            return SegmentFiles.Load(seg, folder);
        }

        [CommandMethod("ITCP", "ITPERSECCION", CommandFlags.Modal)]
        public void SectionCmd()
        {
            try
            {
                var o = Cfg.Section;
                if (!OptionsForm.Edit("Dibujar Sección en Perfil", ref o, "Dibuja sobre el perfil compuesto (ITSEGPERFILES) la sección terminada del PK de cada punto que se designe, con «P.K.: … Sd: … St: …» (superficies de desmonte y terraplén, como el Listado de Áreas), marco y, si se quiere, como bloque.")) return;
                Cfg.Section = o;
                AppSettings.Save();
                var p = LonDrawnCommands.PickProfile("Seleccione longitudinal: ", false);
                if (p == null) return;
                var db = CadUtil.Doc.Database;
                string path = p.Link != null ? p.Link.SegmentPath : "";
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                    using (var dlg = new OpenFileDialog { Title = "Segmento del perfil", Filter = "Segmento de IM-Terra (*.ITSEG)|*.ITSEG|Todos los ficheros|*.*" })
                    {
                        if (dlg.ShowDialog() != DialogResult.OK) return;
                        path = dlg.FileName;
                    }
                var d = SegmentOf(db, p, path);
                CadUtil.Msg("Segmento: " + path);
                Point3d q;
                while (Prompts.Point("Punto del perfil donde dibujar la sección (Intro para terminar): ", out q))
                {
                    try { CadUtil.Msg(RunSection(db, p, d, q.X, q.Y, o).Text); }
                    catch (InvalidOperationException ex) { CadUtil.Msg("** " + ex.Message); }
                }
            }
            catch (System.Exception ex) { LonDrawnCommands.Fail(ex); }
        }
    }
}
