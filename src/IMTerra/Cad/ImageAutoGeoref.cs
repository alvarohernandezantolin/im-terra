using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace IMTerra.Cad
{
    /// <summary>
    /// Georreferencia automática (como AGRI de GeoRefImg): mientras dura un comando de enlazar imágenes de AutoCAD
    /// (ENLAZARIMAGEN, ENLAZAR, -IMAGEN...) se apuntan las imágenes nuevas y, al terminar, se sitúan con su fichero de
    /// mundo. Copiar o deshacer no las mueve: sólo se vigilan esos comandos.
    /// </summary>
    public static class ImageAutoGeoref
    {
        static bool _on;
        static readonly Dictionary<Database, List<ObjectId>> _pending = new Dictionary<Database, List<ObjectId>>();
        static readonly HashSet<Database> _watching = new HashSet<Database>();

        public static bool Enabled => _on;

        public static void Enable(bool on)
        {
            if (on == _on) return;
            _on = on;
            var dm = AcApp.DocumentManager;
            foreach (Document d in dm) { if (on) Hook(d); else Unhook(d); }
            if (on) dm.DocumentCreated += OnCreated; else dm.DocumentCreated -= OnCreated;
        }

        static void OnCreated(object s, DocumentCollectionEventArgs e) { if (e.Document != null) Hook(e.Document); }

        static void Hook(Document d)
        {
            d.CommandWillStart += WillStart;
            d.CommandEnded += Ended;
            d.CommandCancelled += Ended;
            d.CommandFailed += Ended;
            d.Database.ObjectAppended += Appended;
        }

        static void Unhook(Document d)
        {
            d.CommandWillStart -= WillStart;
            d.CommandEnded -= Ended;
            d.CommandCancelled -= Ended;
            d.CommandFailed -= Ended;
            d.Database.ObjectAppended -= Appended;
        }

        /// <summary>Comandos de AutoCAD que enlazan imágenes (nombre global). ITIMGINS ya las sitúa.</summary>
        static bool IsAttach(string cmd)
        {
            cmd = (cmd ?? "").TrimStart('-', '_', '.').ToUpperInvariant();
            return cmd.Contains("ATTACH") || cmd == "IMAGE" || cmd == "CLASSICIMAGE";
        }

        static void WillStart(object sender, CommandEventArgs e)
        {
            var db = (sender as Document)?.Database;
            if (db != null && IsAttach(e.GlobalCommandName)) _watching.Add(db);
        }

        static void Appended(object sender, ObjectEventArgs e)
        {
            var db = sender as Database;
            if (db == null || !_watching.Contains(db) || !(e.DBObject is RasterImage)) return;
            if (!_pending.TryGetValue(db, out var l)) _pending[db] = l = new List<ObjectId>();
            l.Add(e.DBObject.ObjectId);
        }

        static void Ended(object sender, CommandEventArgs e)
        {
            var doc = sender as Document;
            if (doc == null || !_watching.Remove(doc.Database)) return;
            if (!_pending.TryGetValue(doc.Database, out var ids) || ids.Count == 0) return;
            _pending.Remove(doc.Database);
            try
            {
                var o = AppSettings.Current.Images;
                using (doc.LockDocument())
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    foreach (var id in ids)
                    {
                        if (id.IsErased || !id.IsValid) continue;
                        var img = (RasterImage)tr.GetObject(id, OpenMode.ForRead);
                        var r = ImageService.PlaceByWorld(tr, img, o.CheckTolerance, (n, issues) => o.IgnoreChecks, out string info);
                        CadUtil.Msg((r == ImageService.GeorefResult.Situada ? "Georreferencia automática: " : "Georreferencia automática, sin cambios: ") + info
                            + (r == ImageService.GeorefResult.Rechazada ? " Use ITIMGGEO para decidir." : ""));
                    }
                    tr.Commit();
                }
            }
            catch (System.Exception ex) { CadUtil.Msg("Georreferencia automática: " + ex.Message); }
        }
    }
}
