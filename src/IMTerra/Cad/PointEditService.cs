using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Lo que ha hecho <see cref="PointEditService.Apply"/>.</summary>
    public class ApplyReport
    {
        public int Modified, Erased, Added;
        public List<ObjectId> NewIds = new List<ObjectId>();
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Edición de puntos <c>ITCP_PUNTO</c> en el dibujo (spec 021): lee los puntos como <see cref="EditPoint"/> y aplica los resultados del núcleo
    /// (<see cref="EditResult"/>) en la transacción que se le da, de modo que cada operación es un solo paso de deshacer. El nivel va como
    /// 7.º valor de la XData del punto y los grupos en el diccionario <c>ITCP_GRUPOS</c> (un <see cref="Xrecord"/> por grupo).
    /// </summary>
    public static class PointEditService
    {
        public const string GroupsDictionary = "ITCP_GRUPOS";

        /// <summary>De los objetos dados, los que son puntos ITCP, como puntos editables.</summary>
        public static List<EditPoint> ReadIds(Transaction tr, IEnumerable<ObjectId> ids)
        {
            var res = new List<EditPoint>();
            foreach (var id in ids)
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                if (br != null && PointService.IsPoint(tr, br)) res.Add(PointService.ReadEdit(tr, br));
            }
            return res;
        }

        /// <summary>Cota de una superficie como la que usa el núcleo.</summary>
        public static SurfaceZ SurfaceDelegate(ISurface s)
        {
            if (s == null) return null;
            return delegate (double x, double y, out double z) { return s.TryGetZ(x, y, out z); };
        }

        // ------------------------------------------------------------- Aplicar resultados

        /// <summary>
        /// Aplica un resultado del núcleo: modifica los puntos (nombre, código, cota, posición, capa y nivel), borra y añade. Crea las capas que
        /// faltan. Los puntos en capas bloqueadas se modifican igualmente (como hace el programa de referencia al editar).
        /// </summary>
        public static ApplyReport Apply(Transaction tr, Database db, EditResult r, PointDrawOptions draw)
        {
            var rep = new ApplyReport();
            foreach (string l in r.Layers) CadUtil.EnsureLayer(tr, db, l);

            foreach (var m in r.Modified)
            {
                var br = tr.GetObject((ObjectId)m.Tag, OpenMode.ForWrite, false, true) as BlockReference;
                if (br == null) { rep.Warnings.Add("El punto " + m.Name + " ya no existe."); continue; }
                Modify(tr, br, m, draw);
                rep.Modified++;
            }
            foreach (var e in r.Erased)
            {
                var br = tr.GetObject((ObjectId)e.Tag, OpenMode.ForWrite, false, true);
                if (br == null || br.IsErased) continue;
                br.Erase();
                rep.Erased++;
            }
            if (r.Added.Count > 0)
            {
                foreach (var grp in r.Added.GroupBy(p => string.IsNullOrEmpty(p.Layer) ? draw.Layer : p.Layer))
                {
                    var o = AppSettings.Clone(draw);
                    o.Layer = grp.Key;
                    var list = grp.ToList();
                    var ids = PointService.Insert(tr, db, list.Select(p => p.ToRecord()).ToList(), o);
                    for (int i = 0; i < ids.Count; i++)
                    {
                        if (list[i].Level != Levels.Default)
                        {
                            var br = (BlockReference)tr.GetObject(ids[i], OpenMode.ForWrite);
                            PointService.WriteData(br, list[i].Name, list[i].HasZ, list[i].Z, list[i].Code, list[i].Level);
                        }
                        rep.NewIds.Add(ids[i]);
                    }
                    rep.Added += ids.Count;
                }
            }
            return rep;
        }

        static void Modify(Transaction tr, BlockReference br, EditPoint m, PointDrawOptions draw)
        {
            var old = PointService.Read(tr, br);
            // Los puntos dibujados en planta (posición Z = 0 con cota distinta de 0) siguen en planta; los demás siguen a la cota
            bool flat = old.HasZ ? (Math.Abs(br.Position.Z) < 1e-12 && Math.Abs(old.Z) > 1e-9) : !draw.Draw3D;
            var target = new Point3d(m.X, m.Y, flat ? 0 : (m.HasZ ? m.Z : 0));
            var delta = target - br.Position;

            // Primero los textos (tras mover el bloque, algunos CAD cierran los atributos abiertos) y después la posición
            var ids = new List<ObjectId>();
            var before = new List<Point3d>();
            foreach (ObjectId aid in br.AttributeCollection)
            {
                var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForWrite, false, true);
                ids.Add(aid);
                before.Add(ar.Position);
                switch (ar.Tag.ToUpperInvariant())
                {
                    case PointService.TagName: if (ar.TextString != m.Name) ar.TextString = m.Name ?? ""; break;
                    case PointService.TagCode: if (ar.TextString != m.Code) ar.TextString = m.Code ?? ""; break;
                    case PointService.TagZ:
                        string z = m.HasZ ? CadUtil.F(m.Z, draw.DecimalsZ) : "";
                        if (ar.TextString != z) ar.TextString = z;
                        break;
                }
            }
            if (delta.Length > 1e-12)
            {
                br.TransformBy(Matrix3d.Displacement(delta));
                // Algunos CAD no arrastran los atributos con el bloque: se comprueba y se corrige
                for (int i = 0; i < ids.Count; i++)
                {
                    var ar = (AttributeReference)tr.GetObject(ids[i], OpenMode.ForWrite, false, true);
                    var off = (before[i] + delta) - ar.Position;
                    if (off.Length > 1e-9) ar.TransformBy(Matrix3d.Displacement(off));
                }
            }
            if (!string.Equals(br.Layer, m.Layer, StringComparison.Ordinal) && !string.IsNullOrEmpty(m.Layer)) br.Layer = CadUtil.CleanSymbolName(m.Layer);
            PointService.WriteData(br, m.Name, m.HasZ, m.Z, m.Code, m.Level);
        }

        // ------------------------------------------------------------- Grupos (diccionario ITCP_GRUPOS)

        /// <summary>Lee los grupos del dibujo: un <see cref="Xrecord"/> por grupo, con el nombre y luego los nombres de punto como textos.</summary>
        public static PointGroups ReadGroups(Transaction tr, Database db)
        {
            var recs = new List<IList<string>>();
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (nod.Contains(GroupsDictionary))
            {
                var dic = (DBDictionary)tr.GetObject(nod.GetAt(GroupsDictionary), OpenMode.ForRead);
                foreach (DBDictionaryEntry e in dic)
                {
                    var xr = tr.GetObject(e.Value, OpenMode.ForRead) as Xrecord;
                    if (xr == null || xr.Data == null) continue;
                    recs.Add(xr.Data.AsArray().Select(v => Convert.ToString(v.Value)).ToList());
                }
            }
            return PointGroups.FromRecords(recs);
        }

        /// <summary>Guarda los grupos (sustituye el contenido del diccionario; si no queda ninguno, el diccionario se vacía).</summary>
        public static void WriteGroups(Transaction tr, Database db, PointGroups groups)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForWrite);
            DBDictionary dic;
            if (nod.Contains(GroupsDictionary)) dic = (DBDictionary)tr.GetObject(nod.GetAt(GroupsDictionary), OpenMode.ForWrite);
            else
            {
                if (groups.Items.Count == 0) return;
                dic = new DBDictionary();
                nod.SetAt(GroupsDictionary, dic);
                tr.AddNewlyCreatedDBObject(dic, true);
            }
            foreach (string key in dic.Cast<DBDictionaryEntry>().Select(e => e.Key).ToList())
            {
                var old = tr.GetObject(dic.GetAt(key), OpenMode.ForWrite);
                dic.Remove(key);
                old.Erase();
            }
            foreach (var rec in groups.ToRecords())
            {
                var xr = new Xrecord { Data = new ResultBuffer(rec.Select(t => new TypedValue((int)DxfCode.Text, t)).ToArray()) };
                dic.SetAt(rec[0], xr);
                tr.AddNewlyCreatedDBObject(xr, true);
            }
        }
    }
}
