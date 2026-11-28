using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>
    /// Superficies del trabajo guardadas en el dibujo (spec 042, RF-7, D-2): el texto del <see cref="SurfaceSet"/> va en un Xrecord del diccionario propio
    /// <c>ITCP_SUPERFICIES</c> (sin tocar los identificadores heredados) y cada superficie se carga del fichero o de la actual de <see cref="SurfaceManager"/>.
    /// </summary>
    public static class SurfaceSetService
    {
        public const string DictName = "ITCP_SUPERFICIES", Key = "CONJUNTO";
        static readonly Dictionary<string, KeyValuePair<DateTime, ISurface>> Cache = new Dictionary<string, KeyValuePair<DateTime, ISurface>>(StringComparer.OrdinalIgnoreCase);

        public static SurfaceSet Load(Database db, List<string> warnings)
        {
            string text = "";
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
                if (nod.Contains(DictName))
                {
                    var d = (DBDictionary)tr.GetObject(nod.GetAt(DictName), OpenMode.ForRead);
                    if (d.Contains(Key))
                    {
                        var xr = (Xrecord)tr.GetObject(d.GetAt(Key), OpenMode.ForRead);
                        var sb = new StringBuilder();
                        if (xr.Data != null) foreach (TypedValue v in xr.Data) if (v.Value is string) sb.Append((string)v.Value);
                        text = sb.ToString();
                    }
                }
                tr.Commit();
            }
            return SurfaceSet.Parse(text, warnings);
        }

        public static void Save(Database db, SurfaceSet set)
        {
            string text = set.ToText();
            var rb = new ResultBuffer();
            for (int i = 0; i < text.Length; i += 250) rb.Add(new TypedValue((int)DxfCode.Text, text.Substring(i, Math.Min(250, text.Length - i))));
            using (var tr = db.TransactionManager.StartTransaction())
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
                var xr = new Xrecord { Data = rb };
                d.SetAt(Key, xr);
                tr.AddNewlyCreatedDBObject(xr, true);
                tr.Commit();
            }
        }

        /// <summary>Carga una superficie del trabajo: la actual del dibujo o un fichero (si no está en su ruta, en la carpeta del dibujo).</summary>
        public static ISurface Resolve(Database db, WorkSurface s)
        {
            if (s.Origin == SurfaceOrigin.Current)
            {
                var cur = SurfaceManager.Get(db);
                if (cur == null) throw new InvalidOperationException("La superficie «" + s.Name + "» es la actual, pero no hay superficie actual: use ITSUPACT.");
                return cur;
            }
            if (s.Origin == SurfaceOrigin.Drawing) throw new NotSupportedException("La superficie «" + s.Name + "» es del dibujo: todavía no se puede usar; guárdela como fichero con ITSUPGUARDAR.");
            string path = s.Path;
            if (!File.Exists(path))
            {
                string alt = null;
                try { alt = Path.Combine(Path.GetDirectoryName(db.Filename) ?? "", Path.GetFileName(path ?? "")); } catch { }
                if (alt != null && File.Exists(alt)) path = alt;
                else throw new FileNotFoundException("No existe el fichero de la superficie «" + s.Name + "»: " + s.Path, s.Path);
            }
            DateTime stamp = File.GetLastWriteTimeUtc(path);
            KeyValuePair<DateTime, ISurface> hit;
            if (Cache.TryGetValue(path, out hit) && hit.Key == stamp) return hit.Value;
            var surf = SurfaceIO.Load(path);
            Cache[path] = new KeyValuePair<DateTime, ISurface>(stamp, surf);
            return surf;
        }

        public static List<ISurface> ResolveAll(Database db, IEnumerable<WorkSurface> surfaces)
        {
            return surfaces.Select(x => Resolve(db, x)).ToList();
        }
    }
}
