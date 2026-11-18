using System;
using System.Collections.Generic;
using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>
    /// Superficie actual de cada dibujo. Se guarda en memoria y la ruta del fichero se almacena
    /// en el diccionario del dibujo para recargarla al volver a abrirlo.
    /// </summary>
    public static class SurfaceManager
    {
        const string DictName = "INGEMISUR_TCP";
        const string KeyCurrent = "SUPERFICIE_ACTUAL";

        static readonly Dictionary<IntPtr, ISurface> _cache = new Dictionary<IntPtr, ISurface>();

        static IntPtr Key(Database db) => db.UnmanagedObject;

        public static ISurface Get(Database db)
        {
            if (_cache.TryGetValue(Key(db), out var s) && s != null) return s;
            string path = GetStoredPath(db);
            if (string.IsNullOrEmpty(path)) return null;
            if (!File.Exists(path))
            {
                // Probar en la carpeta del dibujo
                try
                {
                    string alt = Path.Combine(Path.GetDirectoryName(db.Filename) ?? "", Path.GetFileName(path));
                    if (File.Exists(alt)) path = alt; else return null;
                }
                catch { return null; }
            }
            try
            {
                s = SurfaceIO.Load(path);
                _cache[Key(db)] = s;
                CadUtil.Msg("Superficie actual cargada: " + path);
                return s;
            }
            catch (Exception ex)
            {
                CadUtil.Msg("No se pudo cargar la superficie actual (" + path + "): " + ex.Message);
                return null;
            }
        }

        public static void Set(Transaction tr, Database db, ISurface s)
        {
            _cache[Key(db)] = s;
            SetStoredPath(tr, db, s?.SourcePath ?? "");
        }

        /// <summary>Superficie sólo en memoria (p. ej. recién triangulada y no guardada).</summary>
        public static void SetInMemory(Database db, ISurface s) => _cache[Key(db)] = s;

        public static void Forget(Database db) => _cache.Remove(Key(db));

        public static string GetStoredPath(Database db)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
                if (!nod.Contains(DictName)) return null;
                var d = (DBDictionary)tr.GetObject(nod.GetAt(DictName), OpenMode.ForRead);
                if (!d.Contains(KeyCurrent)) return null;
                var x = (Xrecord)tr.GetObject(d.GetAt(KeyCurrent), OpenMode.ForRead);
                var arr = x.Data?.AsArray();
                tr.Commit();
                return arr != null && arr.Length > 0 ? arr[0].Value as string : null;
            }
        }

        static void SetStoredPath(Transaction tr, Database db, string path)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            DBDictionary d;
            if (nod.Contains(DictName)) d = (DBDictionary)tr.GetObject(nod.GetAt(DictName), OpenMode.ForWrite);
            else
            {
                nod.UpgradeOpen();
                d = new DBDictionary();
                nod.SetAt(DictName, d);
                tr.AddNewlyCreatedDBObject(d, true);
            }
            Xrecord x;
            if (d.Contains(KeyCurrent)) x = (Xrecord)tr.GetObject(d.GetAt(KeyCurrent), OpenMode.ForWrite);
            else
            {
                x = new Xrecord();
                d.SetAt(KeyCurrent, x);
                tr.AddNewlyCreatedDBObject(x, true);
            }
            x.Data = new ResultBuffer(new TypedValue((int)DxfCode.Text, path ?? ""));
        }
    }
}
