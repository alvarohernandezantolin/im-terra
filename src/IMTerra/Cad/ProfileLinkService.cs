using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>
    /// Vínculo de los perfiles longitudinales dibujados (spec 064b, RF-1 y RF-7; D-9, P-1): un <c>Xrecord</c> por perfil en el diccionario <c>ITCP_PERLON</c>
    /// del dibujo, con el texto de <see cref="ProfileLink"/>. La clave va también al final de los datos <c>PERFIL</c> del terreno.
    /// </summary>
    public static class ProfileLinkService
    {
        public const string DictName = "ITCP_PERLON";

        static DBDictionary GetDict(Transaction tr, Database db, bool create)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (nod.Contains(DictName)) return (DBDictionary)tr.GetObject(nod.GetAt(DictName), create ? OpenMode.ForWrite : OpenMode.ForRead);
            if (!create) return null;
            nod.UpgradeOpen();
            var d = new DBDictionary();
            nod.SetAt(DictName, d);
            tr.AddNewlyCreatedDBObject(d, true);
            return d;
        }

        static ResultBuffer ToBuffer(string text)
        {
            var rb = new ResultBuffer();
            for (int i = 0; i < text.Length; i += 250) rb.Add(new TypedValue((int)DxfCode.Text, text.Substring(i, Math.Min(250, text.Length - i))));
            return rb;
        }

        /// <summary>Guarda el vínculo; con el mismo nombre se añade «_2», «_3»… Devuelve la clave.</summary>
        public static string Save(Transaction tr, Database db, ProfileLink link)
        {
            var d = GetDict(tr, db, true);
            string key = CadUtil.CleanSymbolName(string.IsNullOrWhiteSpace(link.Name) ? "Perfil" : link.Name);
            string k = key; int n = 2;
            while (d.Contains(k)) k = key + "_" + n++;
            var xr = new Xrecord { Data = ToBuffer(link.ToText()) };
            d.SetAt(k, xr);
            tr.AddNewlyCreatedDBObject(xr, true);
            return k;
        }

        public static void Update(Transaction tr, Database db, string key, ProfileLink link)
        {
            var d = GetDict(tr, db, true);
            if (d.Contains(key)) { var xr = (Xrecord)tr.GetObject(d.GetAt(key), OpenMode.ForWrite); xr.Data = ToBuffer(link.ToText()); }
            else { var xr = new Xrecord { Data = ToBuffer(link.ToText()) }; d.SetAt(key, xr); tr.AddNewlyCreatedDBObject(xr, true); }
        }

        public static void Delete(Transaction tr, Database db, string key)
        {
            var d = GetDict(tr, db, false);
            if (d == null || !d.Contains(key)) return;
            d.UpgradeOpen();
            tr.GetObject(d.GetAt(key), OpenMode.ForWrite).Erase();
            d.Remove(key);
        }

        public static Dictionary<string, ProfileLink> LoadAll(Transaction tr, Database db)
        {
            var res = new Dictionary<string, ProfileLink>(StringComparer.OrdinalIgnoreCase);
            var d = GetDict(tr, db, false);
            if (d == null) return res;
            foreach (DBDictionaryEntry en in d)
            {
                var xr = tr.GetObject(en.Value, OpenMode.ForRead) as Xrecord;
                if (xr == null || xr.Data == null) continue;
                var sb = new StringBuilder();
                foreach (TypedValue v in xr.Data.AsArray()) sb.Append(v.Value as string);
                try { res[en.Key] = ProfileLink.Parse(sb.ToString()); } catch (FormatException) { }
            }
            return res;
        }

        /// <summary>El perfil al que pertenece una entidad (por su manejador, en la base o en lo añadido); null si no es de ninguno.</summary>
        public static ProfileLink LinkOf(Transaction tr, Database db, ObjectId id, out string key)
        {
            key = null;
            if (id.IsNull) return null;
            string h = id.Handle.ToString();
            foreach (var kv in LoadAll(tr, db))
                if (kv.Value.AllHandles().Contains(h, StringComparer.OrdinalIgnoreCase)) { key = kv.Key; return kv.Value; }
            return null;
        }

        /// <summary>Añade las entidades a lo registrado del perfil y lo guarda.</summary>
        public static void Register(Transaction tr, Database db, string key, ProfileLink link, string kind, string name, IEnumerable<ObjectId> ids)
        {
            var hs = ids.Where(i => !i.IsNull).Select(i => i.Handle.ToString()).ToList();
            if (hs.Count == 0) return;
            link.Extras.Add(new ProfileLinkExtra { Kind = kind, Name = name ?? "", Handles = hs });
            Update(tr, db, key, link);
        }

        /// <summary>Las entidades del espacio modelo creadas desde que el contador de manejadores valía <paramref name="seed"/>.</summary>
        public static List<ObjectId> CreatedSince(Transaction tr, Database db, long seed)
        {
            var res = new List<ObjectId>();
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                if (id.Handle.Value >= seed && !id.IsErased) res.Add(id);
            return res;
        }

        /// <summary>Borra las entidades con esos manejadores; devuelve cuántas (las que ya no existen se ignoran).</summary>
        public static int EraseHandles(Transaction tr, Database db, IEnumerable<string> handles)
        {
            int n = 0;
            foreach (string h in handles)
            {
                long v;
                if (!long.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) continue;
                ObjectId id;
                if (!db.TryGetObjectId(new Handle(v), out id) || id.IsNull || id.IsErased) continue;
                tr.GetObject(id, OpenMode.ForWrite).Erase();
                n++;
            }
            return n;
        }
    }
}
