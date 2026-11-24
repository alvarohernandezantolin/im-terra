using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>
    /// Lectura del dibujo para crear transversales (spec 034c): puntos, líneas de corte en planta, perfiles dibujados por vínculo y por capas.
    /// Solo lee; los ficheros los escriben los comandos.
    /// </summary>
    public static class CrossConvertService
    {
        static ISet<string> LayerSet(string text)
        {
            return new HashSet<string>((text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Puntos de IM-Terra y <c>POINT</c> del espacio modelo, o las entidades designadas, con cota.</summary>
        public static List<PointRecord> ReadPoints(Transaction tr, Database db, IEnumerable<ObjectId> designated)
        {
            IEnumerable<ObjectId> ids = designated;
            if (ids == null)
            {
                var list = PointService.AllPointIds(tr, db);
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                    if (id.ObjectClass.DxfName == "POINT") list.Add(id);
                ids = list;
            }
            var pts = PointService.Collect(tr, ids, new PointService.CollectOptions { IncludeAllEntities = true, TextAsZ = true });
            PointService.AutoName(pts, 1);
            return pts.Where(p => p.HasZ).ToList();
        }

        /// <summary>Líneas de corte: <c>LINE</c> y polilíneas de dos vértices de las capas (o las designadas).</summary>
        public static List<PlanCut> ReadCutLines(Transaction tr, Database db, string layers, IEnumerable<ObjectId> designated)
        {
            var res = new List<PlanCut>();
            IEnumerable<ObjectId> ids = designated;
            if (ids == null)
            {
                var set = LayerSet(layers);
                var l = new List<ObjectId>();
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && set.Contains(e.Layer)) l.Add(id);
                }
                ids = l;
            }
            foreach (var id in ids)
            {
                var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                if (c == null) continue;
                var v = CadUtil.CurveVertices(c, 0.5);
                if (v.Count < 2) continue;
                res.Add(new PlanCut { X1 = v[0].X, Y1 = v[0].Y, X2 = v[v.Count - 1].X, Y2 = v[v.Count - 1].Y });
            }
            return res;
        }

        static ObjectId IdOfHandle(Database db, string h)
        {
            long v; ObjectId id;
            if (!long.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) || !db.TryGetObjectId(new Handle(v), out id) || id.IsNull || id.IsErased) return ObjectId.Null;
            return id;
        }

        /// <summary>Polilínea del terreno de cada perfil de una matriz vinculada (por número de perfil), con los vértices que tenga ahora el dibujo.</summary>
        public static Dictionary<int, IList<XYZ>> ReadLinkedTerrain(Transaction tr, Database db, CrossLink link)
        {
            var res = new Dictionary<int, IList<XYZ>>();
            foreach (var p in link.Profiles)
                foreach (string h in p.Handles)
                {
                    var id = IdOfHandle(db, h);
                    if (id.IsNull) continue;
                    var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                    if (c == null || !c.Layer.EndsWith("TERRENO", StringComparison.OrdinalIgnoreCase)) continue;
                    res[p.Number] = CadUtil.CurveVertices(c, 0.5);
                    break;
                }
            return res;
        }

        /// <summary>Entidades de otro software por capas: terreno, textos y líneas de eje.</summary>
        public static DrawnLayers ReadLayers(Transaction tr, Database db, string terrain, string texts, string axes)
        {
            var d = new DrawnLayers();
            var textSet = LayerSet(texts);
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null) continue;
                if (string.Equals(e.Layer, terrain, StringComparison.OrdinalIgnoreCase) && e is Curve)
                    d.Terrain.Add(CadUtil.CurveVertices((Curve)e, 0.5));
                else if (textSet.Contains(e.Layer))
                {
                    var t = e as DBText; var m = e as MText;
                    string s = t != null ? t.TextString : m != null ? m.Text : null;
                    if (s == null) continue;
                    var at = t != null ? (t.Justify == AttachmentPoint.BaseLeft ? t.Position : t.AlignmentPoint) : m.Location;
                    var item = new DrawnTextItem { Text = s, X = at.X, Y = at.Y };
                    d.PkTexts.Add(item); d.ZTexts.Add(item); // el filtro por prefijo separa unos de otros
                }
                else if (string.Equals(e.Layer, axes, StringComparison.OrdinalIgnoreCase) && e is Curve)
                {
                    var v = CadUtil.CurveVertices((Curve)e, 0.5);
                    if (v.Count >= 2) d.Axes.Add(new[] { v[0], v[v.Count - 1] });
                }
            }
            return d;
        }

        /// <summary>Plataforma designada: vértices (X = distancia al eje, Y = cota respecto del eje) de una polilínea.</summary>
        public static List<KeyValuePair<double, double>> ReadPlatform(Transaction tr, ObjectId id)
        {
            var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
            if (c == null) throw new InvalidOperationException("La plataforma debe ser una polilínea.");
            return CadUtil.CurveVertices(c, 0.5).Select(p => new KeyValuePair<double, double>(p.X, p.Y)).ToList();
        }
    }
}
