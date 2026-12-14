using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>
    /// Prospecciones en el dibujo (spec 048, T-1): van en un registro propio de cada punto de IM-Terra (diccionario de extensión,
    /// <c>ITCP_GEOTECNIA</c>), con una pareja capa-profundidad por entrada. Los datos extendidos del punto no cambian, así que las órdenes
    /// que lo editan no las borran, y al copiar el punto se copian con él.
    /// </summary>
    public static class GeotechService
    {
        public const string RecordName = "ITCP_GEOTECNIA";

        /// <summary>Las prospecciones de un punto (vacías si no tiene).</summary>
        public static Boreholes Read(Transaction tr, BlockReference br)
        {
            if (br.ExtensionDictionary.IsNull) return new Boreholes();
            var dic = (DBDictionary)tr.GetObject(br.ExtensionDictionary, OpenMode.ForRead);
            if (!dic.Contains(RecordName)) return new Boreholes();
            var xr = tr.GetObject(dic.GetAt(RecordName), OpenMode.ForRead) as Xrecord;
            if (xr == null || xr.Data == null) return new Boreholes();
            var records = new List<KeyValuePair<string, double>>();
            string name = null;
            foreach (TypedValue v in xr.Data.AsArray())
            {
                if (v.TypeCode == (int)DxfCode.Text) name = v.Value as string;
                else if (v.TypeCode == (int)DxfCode.Real && name != null)
                {
                    records.Add(new KeyValuePair<string, double>(name, Convert.ToDouble(v.Value, CultureInfo.InvariantCulture)));
                    name = null;
                }
            }
            return Boreholes.FromRecords(records);
        }

        /// <summary>Guarda las prospecciones del punto (abierto para escritura); sin ninguna, quita el registro.</summary>
        public static void Write(Transaction tr, BlockReference br, Boreholes data)
        {
            if (br.ExtensionDictionary.IsNull)
            {
                if (data.Count == 0) return;
                br.CreateExtensionDictionary();
            }
            var dic = (DBDictionary)tr.GetObject(br.ExtensionDictionary, OpenMode.ForWrite);
            if (data.Count == 0)
            {
                if (!dic.Contains(RecordName)) return;
                var gone = tr.GetObject(dic.GetAt(RecordName), OpenMode.ForWrite);
                dic.Remove(RecordName);
                gone.Erase();
                return;
            }
            var values = new List<TypedValue>();
            foreach (var r in data.ToRecords())
            {
                values.Add(new TypedValue((int)DxfCode.Text, r.Key));
                values.Add(new TypedValue((int)DxfCode.Real, r.Value));
            }
            var buffer = new ResultBuffer(values.ToArray());
            if (dic.Contains(RecordName)) ((Xrecord)tr.GetObject(dic.GetAt(RecordName), OpenMode.ForWrite)).Data = buffer;
            else
            {
                var xr = new Xrecord { Data = buffer };
                dic.SetAt(RecordName, xr);
                tr.AddNewlyCreatedDBObject(xr, true);
            }
        }

        /// <summary>Todos los puntos de IM-Terra del dibujo con prospecciones; la etiqueta de cada uno es su identificador.</summary>
        public static List<KeyValuePair<ObjectId, BoreholePoint>> All(Transaction tr, Database db)
        {
            var res = new List<KeyValuePair<ObjectId, BoreholePoint>>();
            foreach (var id in PointService.AllPointIds(tr, db))
            {
                var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                var data = Read(tr, br);
                if (data.Count == 0) continue;
                var p = PointService.Read(tr, br);
                res.Add(new KeyValuePair<ObjectId, BoreholePoint>(id, new BoreholePoint { Name = p.Name ?? "", X = p.X, Y = p.Y, Z = p.Z, Layers = data }));
            }
            return res;
        }

        public static List<string> Layers(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var res = BoreholeListing.AllLayers(All(tr, db).Select(p => p.Value));
                tr.Commit();
                return res;
            }
        }

        /// <summary>Los anillos cerrados dibujados en una capa del dibujo; <paramref name="open"/> cuenta las curvas sin cerrar.</summary>
        public static List<IList<XYZ>> Rings(Transaction tr, Database db, string layer, out int open)
        {
            var res = new List<IList<XYZ>>();
            open = 0;
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                if (c == null || !string.Equals(c.Layer, layer, StringComparison.OrdinalIgnoreCase)) continue;
                if (!c.Closed && c.StartPoint.DistanceTo(c.EndPoint) > 1e-6) { open++; continue; }
                var v = CadUtil.CurveVertices(c, 0.1);
                if (v.Count > 1 && Math.Abs(v[0].X - v[v.Count - 1].X) < 1e-9 && Math.Abs(v[0].Y - v[v.Count - 1].Y) < 1e-9) v.RemoveAt(v.Count - 1);
                if (v.Count >= 3) res.Add(v);
            }
            return res;
        }

        /// <summary>La superficie indicada: la del fichero, la del conjunto con ese nombre o, sin ninguno, la actual.</summary>
        public static ISurface Surface(Database db, string file, string name, out string label, out string sourcePath)
        {
            ISurface s;
            if (!string.IsNullOrWhiteSpace(file)) s = SurfaceIO.Load(System.IO.Path.GetFullPath(file.Trim()));
            else if (!string.IsNullOrWhiteSpace(name))
            {
                var ws = SurfaceSetService.Load(db, new List<string>()).Find(name.Trim());
                if (ws == null) throw new InvalidOperationException("La superficie «" + name.Trim() + "» no está en el conjunto (ITSUPCONJUNTO).");
                s = SurfaceSetService.Resolve(db, ws);
            }
            else
            {
                s = SurfaceManager.Get(db);
                if (s == null) throw new InvalidOperationException("No hay superficie actual: use ITSUPACT, indique un fichero o una superficie del conjunto.");
            }
            sourcePath = s.SourcePath ?? "";
            label = !string.IsNullOrWhiteSpace(sourcePath) ? System.IO.Path.GetFileNameWithoutExtension(sourcePath)
                : !string.IsNullOrWhiteSpace(s.Name) ? s.Name : "Superficie";
            return s;
        }
    }
}
