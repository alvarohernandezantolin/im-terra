using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>
    /// Puntos topográficos: bloque "ITCP_PUNTO" con atributos NUMERO, COTA y CODIGO.
    /// Los valores exactos (nombre, Z, código) se guardan además en XData.
    /// </summary>
    public static class PointService
    {
        public const string BlockName = "ITCP_PUNTO";
        public const string TagName = "NUMERO";
        public const string TagZ = "COTA";
        public const string TagCode = "CODIGO";
        const string Kind = "PUNTO";

        // Posición (Y de la línea base) de cada atributo, en unidades de altura de texto
        static readonly Dictionary<string, double> AttY = new Dictionary<string, double>
        {
            { TagName, 0.4 }, { TagZ, -0.9 }, { TagCode, -2.2 }
        };

        public static ObjectId EnsureBlock(Transaction tr, Database db)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (bt.Has(BlockName))
            {
                // Actualizar definiciones antiguas (atributos solapados en la versión 0.1)
                var old = (BlockTableRecord)tr.GetObject(bt[BlockName], OpenMode.ForRead);
                foreach (ObjectId eid in old)
                {
                    if (tr.GetObject(eid, OpenMode.ForRead) is AttributeDefinition ad &&
                        AttY.TryGetValue(ad.Tag, out double y) && Math.Abs(ad.Position.Y - y) > 1e-9)
                    {
                        ad.UpgradeOpen();
                        ad.Position = new Point3d(0.5, y, 0);
                    }
                }
                return bt[BlockName];
            }
            bt.UpgradeOpen();
            var btr = new BlockTableRecord { Name = BlockName, Origin = Point3d.Origin };
            var id = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);

            void Ent(Entity e)
            {
                e.Layer = "0";
                e.ColorIndex = 0; // PorBloque
                btr.AppendEntity(e);
                tr.AddNewlyCreatedDBObject(e, true);
            }
            const double s = 0.3;
            Ent(new Line(new Point3d(-s, -s, 0), new Point3d(s, s, 0)));
            Ent(new Line(new Point3d(-s, s, 0), new Point3d(s, -s, 0)));
            Ent(new DBPoint(Point3d.Origin));

            AttributeDefinition Att(string tag, string prompt, double y)
            {
                var a = new AttributeDefinition(new Point3d(0.5, y, 0), "", tag, prompt, db.Textstyle)
                {
                    Height = 1.0,
                    Layer = "0",
                    ColorIndex = 0,
                    LockPositionInBlock = false,
                };
                btr.AppendEntity(a);
                tr.AddNewlyCreatedDBObject(a, true);
                return a;
            }
            Att(TagName, "Nombre", AttY[TagName]);
            Att(TagZ, "Cota", AttY[TagZ]);
            Att(TagCode, "Código", AttY[TagCode]);
            return id;
        }

        /// <summary>Inserta puntos en lote.</summary>
        public static List<ObjectId> Insert(Transaction tr, Database db, IList<PointRecord> pts, PointDrawOptions o)
        {
            var ids = new List<ObjectId>(pts.Count);
            var btrId = EnsureBlock(tr, db);
            CadUtil.EnsureRegApp(tr, db);
            CadUtil.EnsureLayer(tr, db, o.Layer, 7);
            var btr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForRead);
            var defs = new List<AttributeDefinition>();
            foreach (ObjectId eid in btr)
                if (tr.GetObject(eid, OpenMode.ForRead) is AttributeDefinition ad && !ad.Constant) defs.Add(ad);
            var ms = CadUtil.ModelSpace(tr, db);
            string layer = CadUtil.CleanSymbolName(o.Layer);

            foreach (var p in pts)
            {
                double z = p.HasZ ? p.Z : 0;
                var br = new BlockReference(new Point3d(p.X, p.Y, o.Draw3D ? z : 0), btrId)
                {
                    ScaleFactors = new Scale3d(o.TextHeight),
                    Layer = layer
                };
                var id = CadUtil.Add(tr, ms, br);
                foreach (var ad in defs)
                {
                    var ar = new AttributeReference();
                    ar.SetAttributeFromBlock(ad, br.BlockTransform);
                    switch (ad.Tag)
                    {
                        case TagName: ar.TextString = p.Name ?? ""; ar.Invisible = !o.ShowName; break;
                        case TagZ: ar.TextString = p.HasZ ? CadUtil.F(p.Z, o.DecimalsZ) : ""; ar.Invisible = !o.ShowZ; break;
                        case TagCode: ar.TextString = p.Code ?? ""; ar.Invisible = !o.ShowCode; break;
                    }
                    br.AttributeCollection.AppendAttribute(ar);
                    tr.AddNewlyCreatedDBObject(ar, true);
                }
                CadUtil.SetXData(br, Kind,
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, p.Name ?? ""),
                    new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)(p.HasZ ? 1 : 0)),
                    new TypedValue((int)DxfCode.ExtendedDataReal, z),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, p.Code ?? ""));
                ids.Add(id);
            }
            return ids;
        }

        public static bool IsPoint(Transaction tr, BlockReference br)
        {
            var btr = (BlockTableRecord)tr.GetObject(br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord, OpenMode.ForRead); // BricsCAD devuelve un id nulo en DynamicBlockTableRecord si el bloque no es dinámico
            return btr.Name.Equals(BlockName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Lee un punto ITCP (XData o, en su defecto, atributos).</summary>
        public static PointRecord Read(Transaction tr, BlockReference br)
        {
            var p = new PointRecord { X = br.Position.X, Y = br.Position.Y, Z = br.Position.Z };
            var x = CadUtil.GetXData(br);
            if (x != null && x.Length >= 6 && (x[1].Value as string) == Kind)
            {
                p.Name = x[2].Value as string;
                p.Z = Convert.ToInt16(x[3].Value) != 0 ? Convert.ToDouble(x[4].Value) : double.NaN;
                p.Code = x[5].Value as string;
                return p;
            }
            foreach (ObjectId aid in br.AttributeCollection)
            {
                var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead);
                switch (ar.Tag.ToUpperInvariant())
                {
                    case TagName: p.Name = ar.TextString; break;
                    case TagCode: p.Code = ar.TextString; break;
                    case TagZ:
                        if (GeomUtil.TryParseDouble(ar.TextString, ar.TextString.Contains(","), out double z)) p.Z = z;
                        break;
                }
            }
            return p;
        }

        // ------------------------------------------------------------- Edición de puntos (spec 021)

        /// <summary>Nivel de el programa de referencia (0-4) guardado como 7.º valor de la XData; los puntos sin ese dato valen 0.</summary>
        public static int ReadLevel(BlockReference br)
        {
            var x = CadUtil.GetXData(br);
            if (x != null && x.Length >= 7 && (x[1].Value as string) == Kind && x[6].Value != null)
            {
                try { return Levels.Normalize(Convert.ToInt32(x[6].Value)); } catch { }
            }
            return Levels.Default;
        }

        /// <summary>Lee un punto ITCP como punto editable (con su capa y su nivel); la etiqueta es el identificador del objeto.</summary>
        public static EditPoint ReadEdit(Transaction tr, BlockReference br)
        {
            var p = Read(tr, br);
            return EditPoint.From(p, br.Layer, ReadLevel(br), br.ObjectId);
        }

        /// <summary>Escribe la XData del punto: nombre, ¿tiene cota?, cota, código y, solo si no es el de por defecto, el nivel (así los puntos de siempre no cambian).</summary>
        public static void WriteData(BlockReference br, string name, bool hasZ, double z, string code, int level)
        {
            var vals = new List<TypedValue>
            {
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, name ?? ""),
                new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)(hasZ ? 1 : 0)),
                new TypedValue((int)DxfCode.ExtendedDataReal, hasZ ? z : 0.0),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, code ?? "")
            };
            if (Levels.Normalize(level) != Levels.Default) vals.Add(new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)level));
            CadUtil.SetXData(br, Kind, vals.ToArray());
        }

        /// <summary>Todos los puntos ITCP del dibujo como puntos editables.</summary>
        public static List<EditPoint> AllEditPoints(Transaction tr, Database db)
        {
            var res = new List<EditPoint>();
            foreach (var id in AllPointIds(tr, db)) res.Add(ReadEdit(tr, (BlockReference)tr.GetObject(id, OpenMode.ForRead)));
            return res;
        }

        /// <summary>Todos los puntos ITCP del espacio modelo.</summary>
        public static List<ObjectId> AllPointIds(Transaction tr, Database db)
        {
            var res = new List<ObjectId>();
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (!bt.Has(BlockName)) return res;
            var btrId = bt[BlockName];
            var rxBr = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in ms)
            {
                if (!id.ObjectClass.IsDerivedFrom(rxBr)) continue;
                var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (br.BlockTableRecord == btrId) res.Add(id);
            }
            return res;
        }

        /// <summary>Siguiente número libre (mayor nombre numérico + 1).</summary>
        public static int NextNumber(Transaction tr, Database db)
        {
            int max = 0;
            foreach (var id in AllPointIds(tr, db))
            {
                var p = Read(tr, (BlockReference)tr.GetObject(id, OpenMode.ForRead));
                if (int.TryParse(p.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > max) max = n;
            }
            return max + 1;
        }

        /// <summary>Cambia la visibilidad / altura de los atributos de los puntos indicados.</summary>
        public static int SetVisibility(Transaction tr, IEnumerable<ObjectId> ids, PointDrawOptions o, bool changeHeight)
        {
            int n = 0;
            foreach (var id in ids)
            {
                var br = (BlockReference)tr.GetObject(id, OpenMode.ForWrite);
                if (changeHeight)
                {
                    var pos = br.Position;
                    br.TransformBy(Matrix3d.Scaling(o.TextHeight / br.ScaleFactors.X, pos));
                }
                var defs = new Dictionary<string, AttributeDefinition>(StringComparer.OrdinalIgnoreCase);
                foreach (ObjectId eid in (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead))
                    if (tr.GetObject(eid, OpenMode.ForRead) is AttributeDefinition ad) defs[ad.Tag] = ad;
                foreach (ObjectId aid in br.AttributeCollection)
                {
                    var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForWrite);
                    // Recolocar según la definición del bloque (conserva el texto)
                    if (defs.TryGetValue(ar.Tag, out var def))
                    {
                        string text = ar.TextString;
                        ar.SetAttributeFromBlock(def, br.BlockTransform);
                        ar.TextString = text;
                    }
                    switch (ar.Tag.ToUpperInvariant())
                    {
                        case TagName: ar.Invisible = !o.ShowName; break;
                        case TagZ: ar.Invisible = !o.ShowZ; break;
                        case TagCode: ar.Invisible = !o.ShowCode; break;
                    }
                }
                n++;
            }
            return n;
        }

        // ------------------------------------------------------------- Conversión de entidades

        public class CollectOptions
        {
            public bool IncludeAllEntities = true;
            public bool TextAsZ;
            public double ArcStep = 1;
            public double Densify;
            public double MinVertexDistance;
        }

        /// <summary>
        /// Extrae puntos de entidades: puntos ITCP, bloques, puntos de AutoCAD, vértices de polilíneas,
        /// líneas, caras 3D, círculos y textos (opcionalmente con la cota leída del texto).
        /// </summary>
        public static List<PointRecord> Collect(Transaction tr, IEnumerable<ObjectId> ids, CollectOptions o)
        {
            var res = new List<PointRecord>();
            foreach (var id in ids)
            {
                var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (ent == null) continue;
                switch (ent)
                {
                    case BlockReference br:
                        if (IsPoint(tr, br)) res.Add(Read(tr, br));
                        else if (o.IncludeAllEntities) res.Add(new PointRecord { X = br.Position.X, Y = br.Position.Y, Z = br.Position.Z, Code = br.Name });
                        break;
                    case DBPoint dp:
                        if (o.IncludeAllEntities) res.Add(new PointRecord { X = dp.Position.X, Y = dp.Position.Y, Z = dp.Position.Z });
                        break;
                    case Face f:
                        if (!o.IncludeAllEntities) break;
                        for (short i = 0; i < 4; i++)
                        {
                            var v = f.GetVertexAt(i);
                            if (i == 3 && v.IsEqualTo(f.GetVertexAt(2))) break;
                            res.Add(new PointRecord { X = v.X, Y = v.Y, Z = v.Z });
                        }
                        break;
                    case Circle ci:
                        if (o.IncludeAllEntities) res.Add(new PointRecord { X = ci.Center.X, Y = ci.Center.Y, Z = ci.Center.Z });
                        break;
                    case DBText tx:
                        if (o.IncludeAllEntities) res.Add(TextPoint(tx.Position, tx.TextString, o.TextAsZ));
                        break;
                    case MText mt:
                        if (o.IncludeAllEntities) res.Add(TextPoint(mt.Location, mt.Text, o.TextAsZ));
                        break;
                    case Curve c:
                        if (!o.IncludeAllEntities) break;
                        var vs = CadUtil.CurveVertices(c, o.ArcStep, o.Densify);
                        XYZ? last = null;
                        foreach (var v in vs)
                        {
                            if (o.MinVertexDistance > 0 && last.HasValue &&
                                Math.Abs(v.X - last.Value.X) + Math.Abs(v.Y - last.Value.Y) < o.MinVertexDistance) continue;
                            res.Add(new PointRecord { X = v.X, Y = v.Y, Z = v.Z });
                            last = v;
                        }
                        break;
                }
            }
            return res;
        }

        static PointRecord TextPoint(Point3d p, string text, bool textAsZ)
        {
            var r = new PointRecord { X = p.X, Y = p.Y, Z = p.Z, Code = text };
            if (textAsZ)
            {
                string s = (text ?? "").Trim();
                if (GeomUtil.TryParseDouble(s, s.Contains(",") && !s.Contains("."), out double z)) { r.Z = z; r.Code = ""; }
                else r.Z = double.NaN;
            }
            return r;
        }

        /// <summary>Asigna nombres numéricos a los puntos que no lo tienen.</summary>
        public static void AutoName(IList<PointRecord> pts, int start, string prefix = "")
        {
            int n = start;
            var used = new HashSet<string>(pts.Where(p => !string.IsNullOrEmpty(p.Name)).Select(p => p.Name));
            foreach (var p in pts)
            {
                if (!string.IsNullOrEmpty(p.Name)) continue;
                string name;
                do { name = prefix + n.ToString(CultureInfo.InvariantCulture); n++; } while (used.Contains(name));
                p.Name = name;
                used.Add(name);
            }
        }

        public static List<PointRecord> RemoveDuplicates(IList<PointRecord> pts, double tol = 0.0005)
        {
            var seen = new HashSet<string>();
            var res = new List<PointRecord>();
            foreach (var p in pts)
            {
                string k = Math.Round(p.X / tol).ToString(CultureInfo.InvariantCulture) + "|" +
                           Math.Round(p.Y / tol).ToString(CultureInfo.InvariantCulture) + "|" +
                           (p.HasZ ? Math.Round(p.Z / tol).ToString(CultureInfo.InvariantCulture) : "n");
                if (seen.Add(k)) res.Add(p);
            }
            return res;
        }
    }
}
