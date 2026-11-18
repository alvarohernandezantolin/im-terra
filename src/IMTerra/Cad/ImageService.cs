using System;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    public static class ImageService
    {
        public const string Filter = "Imágenes|*.jpg;*.jpeg;*.png;*.tif;*.tiff;*.bmp;*.ecw;*.jp2;*.sid|Todos (*.*)|*.*";

        /// <summary>Extensiones para el diálogo de archivos de AutoCAD (la primera es la que se muestra al abrir).</summary>
        public const string Extensions = "jpg;tif;png;jpeg;tiff;ecw;jp2;sid;bmp;gif";

        /// <summary>
        /// Apaga la rejilla de AutoCAD (F7) en la ventana actual: se dibuja por encima de las imágenes y parece una
        /// cuadrícula sobre la ortofoto.
        /// </summary>
        public static void HideGrid()
        {
            try
            {
                if (Convert.ToInt32(Autodesk.AutoCAD.ApplicationServices.Core.Application.GetSystemVariable("GRIDMODE")) == 0) return;
                Autodesk.AutoCAD.ApplicationServices.Core.Application.SetSystemVariable("GRIDMODE", 0);
                CadUtil.Msg("Rejilla de AutoCAD desactivada para ver la imagen limpia (F7 la vuelve a mostrar).");
            }
            catch { }
        }

        /// <summary>Busca la georreferencia de una imagen: fichero de mundo o etiquetas GeoTIFF.</summary>
        public static WorldFile FindGeoreference(string path, out string source)
        {
            var wf = WorldFile.TryFind(path, out source);
            if (wf != null) return wf;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".tif" || ext == ".tiff")
            {
                try
                {
                    wf = GeoTiff.ReadGeoreference(path, out _, out _);
                    if (wf != null) { source = "GeoTIFF"; return wf; }
                }
                catch { }
            }
            source = null;
            return null;
        }

        public static RasterImageDef GetOrCreateDef(Transaction tr, Database db, string path)
        {
            var dictId = RasterImageDef.GetImageDictionary(db);
            if (dictId.IsNull) dictId = RasterImageDef.CreateImageDictionary(db);
            var dict = (DBDictionary)tr.GetObject(dictId, OpenMode.ForRead);
            foreach (DBDictionaryEntry e in dict)
            {
                if (tr.GetObject(e.Value, OpenMode.ForRead) is RasterImageDef d &&
                    string.Equals(d.SourceFileName, path, StringComparison.OrdinalIgnoreCase))
                {
                    if (!d.IsLoaded) { d.UpgradeOpen(); d.Load(); }
                    return d;
                }
            }
            dict.UpgradeOpen();
            var def = new RasterImageDef { SourceFileName = path };
            def.Load();
            string key = RasterImageDef.SuggestName(dict, path);
            dict.SetAt(key, def);
            tr.AddNewlyCreatedDBObject(def, true);
            return def;
        }

        /// <summary>Inserta una imagen con el marco indicado (origen inferior izquierdo y vectores u, v).</summary>
        public static RasterImage Insert(Transaction tr, Database db, string path, Point3d origin, Vector3d u, Vector3d v, ImageOptions o)
        {
            var def = GetOrCreateDef(tr, db, path);
            string layer = o.LayerFromFile ? CadUtil.CleanSymbolName(Path.GetFileNameWithoutExtension(path)) : CadUtil.CleanSymbolName(o.Layer);
            CadUtil.EnsureLayer(tr, db, layer, 7);
            var img = new RasterImage
            {
                ImageDefId = def.ObjectId,
                ShowImage = true,
                Layer = layer,
                Orientation = new CoordinateSystem3d(origin, u, v)
            };
            var ms = CadUtil.ModelSpace(tr, db);
            CadUtil.Add(tr, ms, img);
            RasterImage.EnableReactors(true);
            img.AssociateRasterDef(def);
            if (o.SendToBack)
            {
                var dot = (DrawOrderTable)tr.GetObject(ms.DrawOrderTableId, OpenMode.ForWrite);
                dot.MoveToBottom(new ObjectIdCollection(new[] { img.ObjectId }));
            }
            return img;
        }

        public static void PixelSize(Transaction tr, RasterImage img, out int w, out int h)
        {
            var def = (RasterImageDef)tr.GetObject(img.ImageDefId, OpenMode.ForRead);
            w = (int)Math.Round(def.Size.X);
            h = (int)Math.Round(def.Size.Y);
        }

        public static string ImagePath(Transaction tr, RasterImage img)
        {
            var def = (RasterImageDef)tr.GetObject(img.ImageDefId, OpenMode.ForRead);
            string p = def.ActiveFileName;
            return string.IsNullOrEmpty(p) ? def.SourceFileName : p;
        }

        public enum GeorefResult { Situada, SinFichero, Rechazada, Error }

        /// <summary>
        /// Sitúa una imagen ya enlazada según su fichero de mundo (o GeoTIFF), como GEOREFIMG: el fichero se busca junto
        /// a la imagen. Los ficheros sospechosos (ver <see cref="WorldFile.Check"/>) sólo se aplican si
        /// <paramref name="accept"/> lo autoriza; los erróneos nunca.
        /// </summary>
        public static GeorefResult PlaceByWorld(Transaction tr, RasterImage img, double tol, Func<string, System.Collections.Generic.List<string>, bool> accept, out string info)
        {
            string path = ImagePath(tr, img);
            string name = string.IsNullOrEmpty(path) ? "(imagen sin fichero)" : Path.GetFileName(path);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) { info = name + ": no se encuentra el fichero de la imagen (" + path + ")."; return GeorefResult.Error; }
            WorldFile wf;
            string src;
            try { wf = FindGeoreference(path, out src); }
            catch (Exception ex) { info = name + ": " + ex.Message; return GeorefResult.Error; }
            if (wf == null) { info = name + ": no tiene fichero de mundo (" + string.Join(", ", WorldFile.CandidatePaths(path).Select(Path.GetExtension).Distinct()) + ") ni georreferencia GeoTIFF."; return GeorefResult.SinFichero; }
            var issues = wf.Check(tol);
            if (issues.Any(i => i.StartsWith("!"))) { info = name + ": fichero de mundo no válido (" + string.Join("; ", issues.Select(i => i.TrimStart('!', ' '))) + ")."; return GeorefResult.Rechazada; }
            if (issues.Count > 0 && (accept == null || !accept(name, issues))) { info = name + ": fichero de mundo sospechoso, no se aplica (" + string.Join("; ", issues) + ")."; return GeorefResult.Rechazada; }
            var def = (RasterImageDef)tr.GetObject(img.ImageDefId, OpenMode.ForRead);
            if (!def.IsLoaded) { def.UpgradeOpen(); def.Load(); }
            int w = (int)Math.Round(def.Size.X), h = (int)Math.Round(def.Size.Y);
            if (w <= 0 || h <= 0) { info = name + ": no se puede leer el tamaño de la imagen."; return GeorefResult.Error; }
            wf.ToImageFrame(w, h, out var o, out var u, out var v);
            if (!img.IsWriteEnabled) img.UpgradeOpen();
            img.Orientation = new CoordinateSystem3d(new Point3d(o.X, o.Y, 0), new Vector3d(u.X, u.Y, 0), new Vector3d(v.X, v.Y, 0));
            info = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}: {1}x{2} px, {3:G6} m/px ({4}){5}", name, w, h,
                Math.Sqrt(wf.A * wf.A + wf.D * wf.D), src == "GeoTIFF" ? "GeoTIFF" : Path.GetFileName(src) + (Math.Abs(wf.RotationDeg) > 1e-6 ? ", girada " + wf.RotationDeg.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "°" : ""), issues.Count > 0 ? " - aviso: " + string.Join("; ", issues) : "");
            return GeorefResult.Situada;
        }

        /// <summary>Fichero de mundo equivalente a la posición actual de la imagen en el dibujo.</summary>
        public static WorldFile ToWorldFile(Transaction tr, RasterImage img)
        {
            PixelSize(tr, img, out int w, out int h);
            var cs = img.Orientation;
            return WorldFile.FromImageFrame(w, h,
                new XYZ(cs.Origin.X, cs.Origin.Y, 0),
                new XYZ(cs.Xaxis.X, cs.Xaxis.Y, 0),
                new XYZ(cs.Yaxis.X, cs.Yaxis.Y, 0));
        }

        // ------------------------------------------------------------------ Muestreo de colores

        static readonly System.Collections.Generic.Dictionary<string, RgbRaster> _rasterCache =
            new System.Collections.Generic.Dictionary<string, RgbRaster>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Primera imagen visible del espacio modelo que cubre el punto (o null).</summary>
        public static RasterImage FindImageAt(Transaction tr, Database db, double x, double y)
        {
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            var rx = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(RasterImage));
            RasterImage best = null;
            double bestPix = double.MaxValue;
            foreach (ObjectId id in ms)
            {
                if (!id.ObjectClass.IsDerivedFrom(rx)) continue;
                var img = (RasterImage)tr.GetObject(id, OpenMode.ForRead);
                if (!img.Visible || !img.ShowImage) continue;
                var layer = (LayerTableRecord)tr.GetObject(img.LayerId, OpenMode.ForRead);
                if (layer.IsOff || layer.IsFrozen) continue;
                var cs = img.Orientation;
                // Coordenadas (u, v) del punto en el marco de la imagen
                double ux = cs.Xaxis.X, uy = cs.Xaxis.Y, vx = cs.Yaxis.X, vy = cs.Yaxis.Y;
                double det = ux * vy - uy * vx;
                if (Math.Abs(det) < 1e-12) continue;
                double px = x - cs.Origin.X, py = y - cs.Origin.Y;
                double s = (px * vy - py * vx) / det, t = (ux * py - uy * px) / det;
                if (s < 0 || s > 1 || t < 0 || t > 1) continue;
                // Preferir la de más resolución
                PixelSize(tr, img, out int w, out int h);
                double pix = w > 0 ? Math.Sqrt(ux * ux + uy * uy) / w : double.MaxValue;
                if (pix < bestPix) { bestPix = pix; best = img; }
            }
            return best;
        }

        /// <summary>
        /// Imagen en memoria para muestrear colores, decodificada con un tamaño de píxel de al menos
        /// <paramref name="pixel"/> m (la decodificación reducida de WIC hace manejables ortofotos muy grandes).
        /// </summary>
        public static RgbRaster LoadRaster(Transaction tr, RasterImage img, double pixel)
        {
            string path = ImagePath(tr, img);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            PixelSize(tr, img, out int w, out int h);
            var cs = img.Orientation;
            double widthM = Math.Sqrt(cs.Xaxis.X * cs.Xaxis.X + cs.Xaxis.Y * cs.Xaxis.Y);
            int target = (int)Math.Min(w, Math.Ceiling(widthM / pixel));
            string key = path + "|" + target + "|" + cs.Origin + "|" + cs.Xaxis + "|" + cs.Yaxis;
            if (_rasterCache.TryGetValue(key, out var cached)) return cached;

            var bi = new System.Windows.Media.Imaging.BitmapImage();
            bi.BeginInit();
            bi.UriSource = new Uri(path);
            bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bi.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreColorProfile;
            if (target < w) bi.DecodePixelWidth = target;
            bi.EndInit();
            bi.Freeze();
            var conv = new System.Windows.Media.Imaging.FormatConvertedBitmap(bi, System.Windows.Media.PixelFormats.Bgra32, null, 0);
            int W = conv.PixelWidth, H = conv.PixelHeight;
            var buf = new byte[W * H * 4];
            conv.CopyPixels(buf, W * 4, 0);
            var wf = WorldFile.FromImageFrame(W, H,
                new XYZ(cs.Origin.X, cs.Origin.Y, 0), new XYZ(cs.Xaxis.X, cs.Xaxis.Y, 0), new XYZ(cs.Yaxis.X, cs.Yaxis.Y, 0));
            var r = new RgbRaster(W, H, buf, wf);
            if (_rasterCache.Count > 4) _rasterCache.Clear();
            _rasterCache[key] = r;
            return r;
        }

        /// <summary>Aplica una transformación plana a la imagen (posición, escala, giro, afinidad).</summary>
        public static void Transform(RasterImage img, Transform2D t)
        {
            var cs = img.Orientation;
            t.Apply(cs.Origin.X, cs.Origin.Y, out double ox, out double oy);
            t.ApplyVector(cs.Xaxis.X, cs.Xaxis.Y, out double ux, out double uy);
            t.ApplyVector(cs.Yaxis.X, cs.Yaxis.Y, out double vx, out double vy);
            img.Orientation = new CoordinateSystem3d(new Point3d(ox, oy, cs.Origin.Z), new Vector3d(ux, uy, 0), new Vector3d(vx, vy, 0));
        }
    }
}
