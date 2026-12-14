using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>
    /// Presentaciones de las hojas (spec 029a, RF-7 y D-D): una presentación por hoja con el texto de la hoja como nombre, el papel estándar más pequeño que
    /// contiene la hoja a la escala del esquema, una ventana gráfica encuadrada al marco (a esa escala si cabe) y, si se indica, un bloque de cajetín con atributos.
    /// </summary>
    internal static class SheetLayouts
    {
        static readonly Regex MediaRx = new Regex(@"\((?<a>\d+(\.\d+)?)_x_(?<b>\d+(\.\d+)?)_MM\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>Número de una hoja: las cifras finales de su texto («h07» → 7); −1 si no tiene.</summary>
        public static int NumberOf(string label)
        {
            var m = Regex.Match(label ?? "", @"(\d+)\s*$");
            int n;
            return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out n) ? n : -1;
        }

        /// <summary>Papel más pequeño de la lista de medios del CAD que contiene el marco (mm de papel); devuelve su nombre y si hay que girarlo.</summary>
        internal static string PickMedia(IEnumerable<string> media, double needW, double needH, out double paperW, out double paperH, out bool rotate, bool largestIfNone = false)
        {
            string best = null; double bestArea = double.MaxValue; paperW = paperH = 0; rotate = false;
            string biggest = null; double bigArea = 0, bw = 0, bh = 0; bool brot = false;
            foreach (var name in media)
            {
                var m = MediaRx.Match(name ?? "");
                if (!m.Success) continue;
                double a = double.Parse(m.Groups["a"].Value, CultureInfo.InvariantCulture), b = double.Parse(m.Groups["b"].Value, CultureInfo.InvariantCulture);
                double w = Math.Max(a, b), h = Math.Min(a, b); // horizontal
                if (w * h > bigArea) { bigArea = w * h; biggest = name; bw = w; bh = h; brot = a < b; }
                if (w + 1e-6 < needW || h + 1e-6 < needH) continue;
                // a igualdad de área se prefiere el papel ya horizontal (no hace falta girarlo)
                if (w * h < bestArea - 1e-6 || (Math.Abs(w * h - bestArea) <= 1e-6 && rotate && a >= b)) { bestArea = w * h; best = name; paperW = w; paperH = h; rotate = a < b; }
            }
            if (best == null && largestIfNone && biggest != null) { paperW = bw; paperH = bh; rotate = brot; return biggest; }
            return best;
        }

        /// <summary>Altura (en horizontal, mm) del papel más alto que el CAD ofrece para la presentación; 0 si no ofrece papeles en milímetros.
        /// La presentación tiene que estar abierta para escritura: RefreshLists la modifica y, si está solo para lectura, AutoCAD se cierra con eNotOpenForWrite (BricsCAD lo deja pasar).</summary>
        internal static double TallestPaper(Layout lay)
        {
            var psv = PlotSettingsValidator.Current;
            psv.RefreshLists(lay);
            double tallest = 0;
            foreach (var name in psv.GetCanonicalMediaNameList(lay).Cast<string>())
            {
                var m = MediaRx.Match(name ?? "");
                if (m.Success) tallest = Math.Max(tallest, Math.Min(double.Parse(m.Groups["a"].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups["b"].Value, CultureInfo.InvariantCulture)));
            }
            return tallest;
        }

        static void SetPaper(Layout lay, double needW, double needH, out double paperW, out double paperH, List<string> warnings)
        {
            paperW = needW; paperH = needH;
            try
            {
                var psv = PlotSettingsValidator.Current;
                psv.RefreshLists(lay);
                var list = psv.GetCanonicalMediaNameList(lay).Cast<string>().ToList();
                bool rotate;
                double pw, ph;
                string media = PickMedia(list, needW, needH, out pw, out ph, out rotate);
                if (media == null)
                {
                    media = PickMedia(list, needW, needH, out pw, out ph, out rotate, true);
                    if (media == null) { warnings.Add("El CAD no ofrece papeles en milímetros; se deja el papel por defecto."); return; }
                    warnings.Add("No hay un papel estándar de al menos " + needW.ToString("0.#", CultureInfo.InvariantCulture) + " × " + needH.ToString("0.#", CultureInfo.InvariantCulture) + " mm; se usa el mayor (" + pw.ToString("0.#", CultureInfo.InvariantCulture) + " × " + ph.ToString("0.#", CultureInfo.InvariantCulture) + " mm).");
                }
                try { psv.SetCanonicalMediaName(lay, media); }
                catch (System.Exception ex)
                {
                    // BricsCAD aplica el papel y aun así lanza eNullObjectId (sin dispositivo de trazado): se comprueba que se haya aplicado
                    string now = null;
                    try { now = lay.CanonicalMediaName; } catch { }
                    if (!string.Equals(now, media, StringComparison.OrdinalIgnoreCase)) { warnings.Add("No se pudo fijar el papel " + media + " (" + ex.Message + "); se deja el papel por defecto."); return; }
                }
                paperW = pw; paperH = ph;
                // el papel se elige horizontal siempre que existe; solo se gira si el CAD únicamente lo ofrece vertical
                if (rotate)
                {
                    try { psv.SetPlotRotation(lay, PlotRotation.Degrees090); }
                    catch (System.Exception ex) { warnings.Add("No se pudo girar el papel (" + ex.Message + "); la presentación puede salir en vertical."); }
                }
                try { psv.SetPlotType(lay, PlotType.Layout); } catch { /* sin dispositivo de trazado BricsCAD lanza eNullObjectId; no afecta a la presentación */ }
            }
            catch (System.Exception ex) { warnings.Add("No se pudo fijar el papel (" + ex.Message + "); se deja el papel por defecto."); }
        }

        static void SetAttr(BlockReference br, Transaction tr, BlockTableRecord def, IDictionary<string, string> values)
        {
            foreach (ObjectId id in def)
            {
                var ad = tr.GetObject(id, OpenMode.ForRead) as AttributeDefinition;
                if (ad == null || ad.Constant) continue;
                var ar = new AttributeReference();
                ar.SetAttributeFromBlock(ad, br.BlockTransform);
                string v;
                ar.TextString = values.TryGetValue(ad.Tag.ToUpperInvariant(), out v) ? v : ad.TextString;
                br.AttributeCollection.AppendAttribute(ar);
                tr.AddNewlyCreatedDBObject(ar, true);
            }
        }

        /// <summary>
        /// Crea las presentaciones de las hojas dadas. <paramref name="margin"/> es el margen de la ventana respecto al papel (mm); si el marco no cabe a la escala del
        /// esquema, la escala se reduce para que quepa y se avisa. Devuelve el número de presentaciones creadas.
        /// </summary>
        public static int Create(Database db, IList<SheetRec> recs, bool update, double margin, string titleBlock, IList<string> warnings, out int skipped)
        {
            var lm = LayoutManager.Current;
            string original = lm.CurrentLayout;
            try { return CreateCore(db, recs, update, margin, titleBlock, warnings, out skipped); }
            finally
            {
                // volver siempre a la presentación de partida (si ya no existe, al modelo), aunque algo falle
                try
                {
                    var dict = db.TransactionManager.StartTransaction();
                    bool ok;
                    try { ok = ((DBDictionary)dict.GetObject(db.LayoutDictionaryId, OpenMode.ForRead)).Contains(original ?? ""); } finally { dict.Commit(); dict.Dispose(); }
                    string target = ok ? original : "Model";
                    if (!string.Equals(lm.CurrentLayout, target, StringComparison.OrdinalIgnoreCase)) lm.CurrentLayout = target;
                }
                catch (System.Exception) { }
            }
        }

        static bool IsNotInPaperspace(System.Exception ex)
        {
            return ex.ToString().IndexOf("NotInPaperspace", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static int CreateCore(Database db, IList<SheetRec> recs, bool update, double margin, string titleBlock, IList<string> warnings, out int skipped)
        {
            skipped = 0;
            var lm = LayoutManager.Current;
            // AutoCAD no deja encender una ventana en una presentación que no se ha activado nunca (BricsCAD sí): si falla, se deja pendiente y se enciende al final,
            // activando entonces cada presentación fuera de cualquier transacción; así no se cambia de presentación mientras se crea ni se borra otra.
            var pending = new List<KeyValuePair<string, ObjectId>>();
            var names = SheetNames.Unique(recs.Select(r => SheetNames.LayoutName(r.Label)));
            int total = recs.Count, made = 0;
            var w = (List<string>)warnings;
            for (int i = 0; i < recs.Count; i++)
            {
                var r = recs[i];
                string name = names[i];
                if (string.IsNullOrWhiteSpace(name)) { w.Add("La hoja " + r.Id + " no tiene texto: no se crea su presentación."); skipped++; continue; }
                bool exists;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                    exists = dict.Contains(name);
                    tr.Commit();
                }
                if (exists)
                {
                    if (!update) { skipped++; continue; }
                    if (!string.Equals(lm.CurrentLayout, "Model", StringComparison.OrdinalIgnoreCase)) lm.CurrentLayout = "Model";   // nunca borrar con una presentación activa
                    lm.DeleteLayout(name);
                }
                double sc = r.Scale > 0 ? r.Scale : 1000;
                double mw = r.Sheet.X1 - r.Sheet.X0, mh = r.Sheet.Y1 - r.Sheet.Y0;      // unidades del dibujo
                double needW = mw * 1000.0 / sc, needH = mh * 1000.0 / sc;               // mm de papel a la escala del esquema
                ObjectId lid = lm.CreateLayout(name);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lay = (Layout)tr.GetObject(lid, OpenMode.ForWrite);
                    double pw, ph;
                    SetPaper(lay, needW + 2 * margin, needH + 2 * margin, out pw, out ph, w);
                    var btr = (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, OpenMode.ForWrite);
                    // quitar las ventanas que cree el CAD por defecto (la del papel, número 1, no se toca)
                    foreach (ObjectId vid in lay.GetViewports())
                    {
                        var ov = tr.GetObject(vid, OpenMode.ForRead) as Viewport;
                        if (ov != null && ov.Number != 1) { ov.UpgradeOpen(); ov.Erase(); }
                    }
                    double vw = Math.Max(1, pw - 2 * margin), vh = Math.Max(1, ph - 2 * margin);
                    double cs = 1000.0 / sc;
                    if (needW > vw + 1e-6 || needH > vh + 1e-6)
                    {
                        cs = Math.Min(vw / mw, vh / mh);
                        w.Add("Hoja " + r.Label + ": el marco no cabe a la escala 1:" + sc.ToString("0.##", CultureInfo.InvariantCulture) + " en el papel; la ventana se ajusta a 1:" + (1000.0 / cs).ToString("0.##", CultureInfo.InvariantCulture) + ".");
                    }
                    var vp = new Viewport();
                    btr.AppendEntity(vp);
                    tr.AddNewlyCreatedDBObject(vp, true);
                    vp.CenterPoint = new Point3d(pw / 2, ph / 2, 0);
                    vp.Width = vw;
                    vp.Height = vh;
                    vp.ViewDirection = Vector3d.ZAxis;
                    vp.ViewTarget = new Point3d((r.Sheet.X0 + r.Sheet.X1) / 2, (r.Sheet.Y0 + r.Sheet.Y1) / 2, 0);
                    vp.ViewCenter = Point2d.Origin;
                    vp.CustomScale = cs;
                    try { vp.On = true; }
                    catch (System.Exception ex) { if (IsNotInPaperspace(ex)) pending.Add(new KeyValuePair<string, ObjectId>(name, vp.ObjectId)); else throw; }
                    if (!string.IsNullOrWhiteSpace(titleBlock))
                    {
                        var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        if (!bt.Has(titleBlock.Trim())) { if (i == 0) w.Add("No existe el bloque de cajetín «" + titleBlock.Trim() + "» en el dibujo: las presentaciones se crean sin él."); }
                        else
                        {
                            var def = (BlockTableRecord)tr.GetObject(bt[titleBlock.Trim()], OpenMode.ForRead);
                            var br = new BlockReference(Point3d.Origin, bt[titleBlock.Trim()]);
                            btr.AppendEntity(br);
                            tr.AddNewlyCreatedDBObject(br, true);
                            int n = NumberOf(r.Label);
                            SetAttr(br, tr, def, new Dictionary<string, string>
                            {
                                { "HOJA", (n >= 0 ? n : i + 1).ToString(CultureInfo.InvariantCulture) },
                                { "NHOJAS", total.ToString(CultureInfo.InvariantCulture) },
                                { "ESCALAS", "1:" + sc.ToString("0.##", CultureInfo.InvariantCulture) },
                                { "DESIGNACION", r.Label },
                                { "FECHA", DateTime.Now.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) },
                            });
                        }
                    }
                    tr.Commit();
                }
                made++;
            }
            foreach (var pv in pending)
            {
                try
                {
                    lm.CurrentLayout = pv.Key;
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        var vp = tr.GetObject(pv.Value, OpenMode.ForWrite) as Viewport;
                        if (vp != null) vp.On = true;
                        tr.Commit();
                    }
                }
                catch (System.Exception ex) { w.Add("No se pudo encender la ventana de la presentación «" + pv.Key + "»: " + ex.Message); }
            }
            return made;
        }
    }
}
