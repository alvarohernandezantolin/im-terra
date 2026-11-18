using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.ImageCommands))]

namespace IMTerra.Commands
{
    public class ImageCommands
    {
        [CommandMethod("ITCP", "ITIMGINS", CommandFlags.Modal)]
        public void InsertImage()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var o = AppSettings.Current.Images;
                if (!OptionsForm.Edit("Insertar imágenes georreferenciadas", ref o,
                    "Se usa el fichero de mundo (.jgw, .tfw, .pgw, .wld...) o la georreferencia GeoTIFF.")) return;
                AppSettings.Current.Images = o;
                AppSettings.Save();
                // Diálogo de archivos de AutoCAD (el de ENLAZARIMAGEN): abre al momento y recuerda la última carpeta
                var dlg = new Autodesk.AutoCAD.Windows.OpenFileDialog("Imágenes a insertar", null, ImageService.Extensions, "IMTerraImagenes",
                    Autodesk.AutoCAD.Windows.OpenFileDialog.OpenFileDialogFlags.AllowMultiple | Autodesk.AutoCAD.Windows.OpenFileDialog.OpenFileDialogFlags.AllowAnyExtension);
                if (dlg.ShowDialog() != DialogResult.OK) return;
                var files = dlg.GetFilenames();
                if (files == null || files.Length == 0) return;
                Point3d? min = null, max = null;
                var noGeo = new List<string>();
                foreach (var f in files)
                {
                    WorldFile wf;
                    string src;
                    try { wf = ImageService.FindGeoreference(f, out src); }
                    catch (System.Exception ex) { CadUtil.Msg(Path.GetFileName(f) + ": " + ex.Message); continue; }
                    if (wf != null)
                    {
                        var issues = wf.Check(o.CheckTolerance);
                        if (issues.Any(i => i.StartsWith("!"))) { CadUtil.Msg(Path.GetFileName(f) + ": fichero de mundo no válido (" + string.Join("; ", issues) + "); se trata como imagen sin georreferencia."); wf = null; }
                        else if (issues.Count > 0 && !o.IgnoreChecks && !AcceptSuspect(Path.GetFileName(f), issues, ref _acceptAll)) wf = null;
                    }
                    if (wf == null && o.WithoutWorld != SinGeorreferencia.Preguntar) { noGeo.Add(f); continue; }
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        var def = ImageService.GetOrCreateDef(tr, db, f);
                        int w = (int)Math.Round(def.Size.X), h = (int)Math.Round(def.Size.Y);
                        if (w <= 0 || h <= 0) { CadUtil.Msg("No se puede leer el tamaño de " + f); continue; }
                        Point3d org; Vector3d u, v;
                        if (wf != null)
                        {
                            wf.ToImageFrame(w, h, out var o0, out var u0, out var v0);
                            org = new Point3d(o0.X, o0.Y, 0); u = new Vector3d(u0.X, u0.Y, 0); v = new Vector3d(v0.X, v0.Y, 0);
                            CadUtil.Msg(string.Format(CultureInfo.InvariantCulture, "{0}: {1}x{2} px, {3:G6} m/px (georreferencia: {4})", Path.GetFileName(f), w, h, Math.Sqrt(wf.A * wf.A + wf.D * wf.D), src));
                        }
                        else
                        {
                            CadUtil.Msg(Path.GetFileName(f) + " no tiene georreferencia.");
                            if (!Prompts.Point("Esquina inferior izquierda: ", out org)) { tr.Abort(); continue; }
                            if (!Prompts.Double("Tamaño de píxel (m/px) <1>: ", 1, out double px)) { tr.Abort(); continue; }
                            u = new Vector3d(w * px, 0, 0); v = new Vector3d(0, h * px, 0);
                        }
                        ImageService.Insert(tr, db, f, org, u, v, o);
                        tr.Commit();
                        var a = org; var b = org + u + v;
                        min = new Point3d(Math.Min(min?.X ?? a.X, Math.Min(a.X, b.X)), Math.Min(min?.Y ?? a.Y, Math.Min(a.Y, b.Y)), 0);
                        max = new Point3d(Math.Max(max?.X ?? a.X, Math.Max(a.X, b.X)), Math.Max(max?.Y ?? a.Y, Math.Max(a.Y, b.Y)), 0);
                    }
                }
                _acceptAll = false;
                if (noGeo.Count > 0 && o.WithoutWorld == SinGeorreferencia.Omitir)
                    CadUtil.Msg(noGeo.Count + " imágenes sin georreferencia no insertadas: " + string.Join(", ", noGeo.Select(Path.GetFileName)));
                else if (noGeo.Count > 0)
                {
                    // Como IMAGESATTACH de GeoRefImg: una debajo de otra, con el tamaño de píxel indicado
                    CadUtil.Msg(noGeo.Count + " imágenes sin georreferencia: se colocan una debajo de otra.");
                    if (Prompts.Point("Esquina superior izquierda de la primera imagen: ", out var top) && Prompts.Double("Tamaño de píxel (m/px) <1>: ", 1, out double px))
                    {
                        double y = top.Y;
                        foreach (var f in noGeo)
                            using (var tr = db.TransactionManager.StartTransaction())
                            {
                                var def = ImageService.GetOrCreateDef(tr, db, f);
                                int w = (int)Math.Round(def.Size.X), h = (int)Math.Round(def.Size.Y);
                                if (w <= 0 || h <= 0) { CadUtil.Msg("No se puede leer el tamaño de " + f); tr.Abort(); continue; }
                                var org = new Point3d(top.X, y - h * px, 0);
                                ImageService.Insert(tr, db, f, org, new Vector3d(w * px, 0, 0), new Vector3d(0, h * px, 0), o);
                                tr.Commit();
                                min = new Point3d(Math.Min(min?.X ?? org.X, org.X), Math.Min(min?.Y ?? org.Y, org.Y), 0);
                                max = new Point3d(Math.Max(max?.X ?? org.X + w * px, org.X + w * px), Math.Max(max?.Y ?? y, y), 0);
                                y = org.Y - 0.05 * h * px;
                            }
                    }
                }
                if (min.HasValue && !(ViewportService.InLayout && !ViewportService.InFloatingModel))
                {
                    ImageService.HideGrid();
                    Prompts.ZoomTo(min.Value, max.Value);
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>
        /// Designa una imagen. Con IMAGEFRAME=0 AutoCAD no permite designarlas, así que se muestran
        /// los marcos temporalmente (valor 2: visibles pero no se trazan). Admite clic en el marco o ventana;
        /// si en el dibujo hay una sola imagen, Intro la elige.
        /// </summary>
        static ObjectId PickImage(string msg)
        {
            object oldFrame = null;
            try
            {
                oldFrame = AcApp.GetSystemVariable("IMAGEFRAME");
                if (Convert.ToInt32(oldFrame) == 0) AcApp.SetSystemVariable("IMAGEFRAME", 2);
                else oldFrame = null;

                var all = CadUtil.SelectAll(new TypedValue((int)DxfCode.Start, "IMAGE"));
                if (all.Length == 0) { CadUtil.Msg("No hay imágenes en el dibujo."); return ObjectId.Null; }
                var pso = new PromptSelectionOptions
                {
                    MessageForAdding = "\n" + msg + (all.Length == 1 ? "<Intro = la única imagen del dibujo> " : ""),
                    SingleOnly = true,
                    SinglePickInSpace = true
                };
                var r = CadUtil.Ed.GetSelection(pso, new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "IMAGE") }));
                if (r.Status == PromptStatus.OK && r.Value.Count > 0) return r.Value[0].ObjectId;
                if (r.Status != PromptStatus.Cancel && all.Length == 1) return all[0];
                return ObjectId.Null;
            }
            finally
            {
                if (oldFrame != null) AcApp.SetSystemVariable("IMAGEFRAME", oldFrame);
            }
        }

        static bool _acceptAll;

        /// <summary>¿Aplicar un fichero de mundo sospechoso? Sí / No / Todos (sí a los siguientes de esta ejecución).</summary>
        static bool AcceptSuspect(string name, List<string> issues, ref bool all)
        {
            if (all) return true;
            CadUtil.Msg(name + ": fichero de mundo sospechoso: " + string.Join("; ", issues) + ".");
            var k = Prompts.Keyword("¿Situar la imagen igualmente? [Si/No/Todas]", "No", "Si", "No", "Todas");
            if (k == "Todas") { all = true; return true; }
            return k == "Si";
        }

        /// <summary>Designa imágenes (marcos visibles temporalmente si IMAGEFRAME=0). Intro = todas las del dibujo.</summary>
        static ObjectId[] PickImages(string msg)
        {
            object oldFrame = null;
            try
            {
                oldFrame = AcApp.GetSystemVariable("IMAGEFRAME");
                if (Convert.ToInt32(oldFrame) == 0) AcApp.SetSystemVariable("IMAGEFRAME", 2);
                else oldFrame = null;
                var all = CadUtil.SelectAll(new TypedValue((int)DxfCode.Start, "IMAGE"));
                if (all.Length == 0) { CadUtil.Msg("No hay imágenes en el dibujo."); return new ObjectId[0]; }
                var ids = Prompts.SelectOrAll(msg + "<Intro = las " + all.Length + " imágenes del dibujo> ", "IMAGE");
                if (ids == null) return new ObjectId[0];
                return ids.Length == 0 ? all : ids;
            }
            finally
            {
                if (oldFrame != null) AcApp.SetSystemVariable("IMAGEFRAME", oldFrame);
            }
        }

        /// <summary>
        /// Como GEOREFIMG: sitúa (posición, escala y giro) las imágenes designadas según su fichero de mundo, buscado
        /// junto a cada imagen (.tfw, .tfwx, .jgw, .jpw, .pgw, .j2w, .gfw, .bpw, .sdw, .eww, .wld...) o su GeoTIFF.
        /// </summary>
        [CommandMethod("ITCP", "ITIMGGEO", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void PlaceByWorld()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var o = AppSettings.Current.Images;
                var ids = PickImages("Seleccione las imágenes a situar con su fichero de mundo ");
                if (ids.Length == 0) return;
                int ok = 0, none = 0, bad = 0;
                bool all = false;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var id in ids)
                    {
                        var img = (RasterImage)tr.GetObject(id, OpenMode.ForRead);
                        var r = ImageService.PlaceByWorld(tr, img, o.CheckTolerance, (n, issues) => o.IgnoreChecks || AcceptSuspect(n, issues, ref all), out string info);
                        CadUtil.Msg("  " + info);
                        if (r == ImageService.GeorefResult.Situada) ok++;
                        else if (r == ImageService.GeorefResult.SinFichero) none++;
                        else bad++;
                    }
                    tr.Commit();
                }
                if (ok > 0) ImageService.HideGrid();
                CadUtil.Msg(ok + " imágenes situadas" + (none > 0 ? ", " + none + " sin fichero de mundo" : "") + (bad > 0 ? ", " + bad + " no situadas (fichero no válido o rechazado)" : "") + ".");
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>Activa o desactiva la georreferencia automática al enlazar imágenes (como AGRI de GeoRefImg).</summary>
        [CommandMethod("ITCP", "ITIMGAUTO", CommandFlags.Modal)]
        public void ToggleAuto()
        {
            var o = AppSettings.Current.Images;
            o.AutoGeoref = !ImageAutoGeoref.Enabled;
            ImageAutoGeoref.Enable(o.AutoGeoref);
            AppSettings.Save();
            CadUtil.Msg("Georreferencia automática " + (o.AutoGeoref
                ? "ACTIVADA: las imágenes que se enlacen (ENLAZARIMAGEN, ENLAZAR...) se situarán con su fichero de mundo al terminar el comando."
                : "DESACTIVADA."));
        }

        [CommandMethod("ITCP", "ITIMGLREF", CommandFlags.Modal)]
        public void ReferenceLines()
        {
            var db = CadUtil.Doc.Database;
            string layer = AppSettings.Current.Images.RefLayer;
            int n = 0;
            while (Prompts.Point("Punto en la imagen (Intro para terminar): ", out var a))
            {
                if (!Prompts.Point("Punto destino en el terreno (designe o teclee X,Y): ", out var b, a)) break;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    CadUtil.EnsureLayer(tr, db, layer, 1);
                    CadUtil.AddLine(tr, CadUtil.ModelSpace(tr, db), layer, new Point3d(a.X, a.Y, 0), new Point3d(b.X, b.Y, 0));
                    tr.Commit();
                }
                n++;
            }
            if (n > 0) CadUtil.Msg(n + " líneas de referencia creadas en la capa " + layer + ".");
        }

        [CommandMethod("ITCP", "ITIMGREF", CommandFlags.Modal)]
        public void Georeference()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var imgId = PickImage("Seleccione la imagen a georreferenciar: ");
                if (imgId.IsNull) return;
                string refLayer = AppSettings.Current.Images.RefLayer;
                var src = new List<XYZ>();
                var dst = new List<XYZ>();
                var lineIds = new List<ObjectId>();

                var mode = Prompts.Keyword("Pares de puntos", "Lineas", "Lineas", "Designar");
                if (mode == null) return;
                if (mode == "Lineas")
                {
                    CadUtil.Msg("Líneas de referencia: origen en la imagen, final en el terreno (capa " + refLayer + ").");
                    var ids = Prompts.SelectOrAll("Seleccione líneas de referencia <Intro = todas las de la capa " + refLayer + ">: ", "LINE");
                    if (ids == null) return;
                    if (ids.Length == 0)
                        ids = CadUtil.SelectAll(new TypedValue((int)DxfCode.Start, "LINE"), new TypedValue((int)DxfCode.LayerName, refLayer));
                    using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        foreach (var id in ids)
                        {
                            var l = (Line)tr.GetObject(id, OpenMode.ForRead);
                            src.Add(new XYZ(l.StartPoint.X, l.StartPoint.Y, 0));
                            dst.Add(new XYZ(l.EndPoint.X, l.EndPoint.Y, 0));
                            lineIds.Add(id);
                        }
                        tr.Commit();
                    }
                }
                else
                {
                    while (Prompts.Point("Punto " + (src.Count + 1) + " en la imagen (Intro para terminar): ", out var a))
                    {
                        if (!Prompts.Point("Coordenadas terreno del punto " + (src.Count + 1) + " (designe o teclee X,Y): ", out var b, a)) break;
                        src.Add(new XYZ(a.X, a.Y, 0));
                        dst.Add(new XYZ(b.X, b.Y, 0));
                        using (var tr = db.TransactionManager.StartTransaction())
                        {
                            CadUtil.EnsureLayer(tr, db, refLayer, 1);
                            var l = CadUtil.AddLine(tr, CadUtil.ModelSpace(tr, db), refLayer, new Point3d(a.X, a.Y, 0), new Point3d(b.X, b.Y, 0));
                            lineIds.Add(l.ObjectId);
                            tr.Commit();
                        }
                    }
                }
                if (src.Count < 2) { CadUtil.Msg("Se necesitan al menos 2 pares de puntos."); return; }

                var type = TransformType.Helmert;
                if (src.Count >= 3)
                {
                    var k = Prompts.Keyword("Transformación", "Helmert", "Helmert", "Afin");
                    if (k == null) return;
                    if (k == "Afin") type = TransformType.Afin;
                }
                var t = Transform2D.Fit(src, dst, type);
                CadUtil.Msg("Transformación " + (type == TransformType.Helmert ? "HELMERT 2D" : "AFÍN") + " con " + src.Count + " pares:");
                for (int i = 0; i < src.Count; i++)
                    CadUtil.Msg(string.Format(CultureInfo.InvariantCulture, "  Par {0}: residuo {1:F3} m", i + 1, t.Residuals[i]));
                CadUtil.Msg(string.Format(CultureInfo.InvariantCulture, "  ECM = {0:F3} m   Residuo máx. = {1:F3} m   Escala X = {2:F6}   Escala Y = {3:F6}   Giro = {4:F4}°",
                    t.Rms, t.MaxResidual, t.ScaleX, t.ScaleY, t.RotationDeg));
                if (!Prompts.YesNo("¿Aplicar la transformación a la imagen?", true)) return;

                string imgPath;
                WorldFile wf;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var img = (RasterImage)tr.GetObject(imgId, OpenMode.ForWrite);
                    ImageService.Transform(img, t);
                    imgPath = ImageService.ImagePath(tr, img);
                    wf = ImageService.ToWorldFile(tr, img);
                    tr.Commit();
                }
                CadUtil.Msg("Imagen georreferenciada.");

                if (!string.IsNullOrEmpty(imgPath) && Prompts.YesNo("¿Guardar fichero de mundo junto a la imagen?", true))
                    SaveWorld(imgPath, wf);

                if (lineIds.Count > 0 && Prompts.YesNo("¿Borrar las líneas de referencia usadas?", true))
                {
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        foreach (var id in lineIds) if (!id.IsErased) tr.GetObject(id, OpenMode.ForWrite).Erase();
                        tr.Commit();
                    }
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        static void SaveWorld(string imgPath, WorldFile wf)
        {
            string path = WorldFile.DefaultPath(imgPath);
            try
            {
                if (File.Exists(path)) File.Copy(path, path + ".bak", true);
                wf.Write(path);
                CadUtil.Msg("Fichero de mundo guardado: " + path + (File.Exists(path + ".bak") ? " (copia del anterior en .bak)" : ""));
            }
            catch (System.Exception ex)
            {
                CadUtil.Msg("No se pudo escribir " + path + ": " + ex.Message);
            }
        }

        [CommandMethod("ITCP", "ITIMGMUNDO", CommandFlags.Modal)]
        public void WriteWorldFile()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var ids = PickImages("Seleccione las imágenes (ya situadas en sus coordenadas) ");
                foreach (var imgId in ids)
                    using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        var img = (RasterImage)tr.GetObject(imgId, OpenMode.ForRead);
                        var path = ImageService.ImagePath(tr, img);
                        var wf = ImageService.ToWorldFile(tr, img);
                        tr.Commit();
                        CadUtil.Msg(string.Format(CultureInfo.InvariantCulture, "{0}: píxel {1:G6} x {2:G6} m, esquina sup. izq. (centro píxel) {3:F3}, {4:F3}", Path.GetFileName(path), wf.A, -wf.E, wf.C, wf.F));
                        SaveWorld(path, wf);
                    }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }
    }
}
