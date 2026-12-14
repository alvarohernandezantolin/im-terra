using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>Una base dibujada en el plano: su bloque y los datos que se leen de él.</summary>
    public sealed class StakeBaseRef
    {
        public ObjectId Id;
        public StakeBase Base;
    }

    /// <summary>Opciones de dibujo de las bases (spec 027a, RF-10, D-2).</summary>
    public sealed class StakeBaseDrawOptions
    {
        public string Layer = StakeBaseService.DefaultLayer;
        /// <summary>Insertar el bloque a la cota de la base (3D) o a cota 0 con la cota solo en el atributo.</summary>
        public bool Draw3D = true;
        public int DecimalsZ = 2;
    }

    /// <summary>
    /// Bases de replanteo en el dibujo como las de el programa de referencia (spec 027a, RF-10, D-2): bloque <c>BASE</c> en la capa <c>TOPO-BASES</c>, insertado en X, Y, Z de la base,
    /// con los atributos <c>NOMBRE</c>, <c>COTA</c>, <c>ANAMORF</c> (anamorfosis) y <c>COMENT</c> (código) de 1,5 de alto [APP §57].
    /// Si el dibujo ya trae el bloque <c>BASE</c> de el programa de referencia se usa tal cual.
    /// </summary>
    public static class StakeBaseService
    {
        public const string BlockName = "BASE", DefaultLayer = "TOPO-BASES";
        public const string TagName = "NOMBRE", TagZ = "COTA", TagScale = "ANAMORF", TagCode = "COMENT";
        const double H = 1.5;

        // desplazamiento de cada atributo respecto del punto de inserción [APP §57]
        static readonly string[] Tags = { TagName, TagZ, TagScale, TagCode };
        static readonly double[] TagY = { 1.5, -0.75, -3.0, -5.25 };

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static ObjectId EnsureBlock(Transaction tr, Database db)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (bt.Has(BlockName)) return bt[BlockName];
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
            // símbolo propio de la estación: un triángulo con un punto en el centro
            var tri = new Polyline();
            tri.AddVertexAt(0, new Point2d(-0.8, -0.6), 0, 0, 0);
            tri.AddVertexAt(1, new Point2d(0.8, -0.6), 0, 0, 0);
            tri.AddVertexAt(2, new Point2d(0, 0.8), 0, 0, 0);
            tri.Closed = true;
            Ent(tri);
            Ent(new DBPoint(Point3d.Origin));
            for (int i = 0; i < Tags.Length; i++)
            {
                var a = new AttributeDefinition(new Point3d(1.5, TagY[i], 0), "", Tags[i], Tags[i] == TagName ? "Nombre" : Tags[i] == TagZ ? "Cota" : Tags[i] == TagScale ? "Anamorfosis" : "Código", db.Textstyle)
                {
                    Height = H, Layer = "0", ColorIndex = 0, LockPositionInBlock = false
                };
                btr.AppendEntity(a);
                tr.AddNewlyCreatedDBObject(a, true);
            }
            return id;
        }

        /// <summary>Inserta las bases en el espacio modelo y devuelve los bloques.</summary>
        public static List<ObjectId> Insert(Transaction tr, Database db, IEnumerable<StakeBase> bases, StakeBaseDrawOptions o)
        {
            o = o ?? new StakeBaseDrawOptions();
            var ids = new List<ObjectId>();
            var btrId = EnsureBlock(tr, db);
            CadUtil.EnsureLayer(tr, db, o.Layer, 5);
            var btr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForRead);
            var defs = new List<AttributeDefinition>();
            foreach (ObjectId eid in btr)
                if (tr.GetObject(eid, OpenMode.ForRead) is AttributeDefinition ad && !ad.Constant) defs.Add(ad);
            var ms = CadUtil.ModelSpace(tr, db);
            string layer = CadUtil.CleanSymbolName(o.Layer);
            foreach (var b in bases)
            {
                var br = new BlockReference(new Point3d(b.X, b.Y, o.Draw3D ? b.Z : 0), btrId) { ScaleFactors = new Scale3d(b.Scale), Layer = layer };
                var id = CadUtil.Add(tr, ms, br);
                foreach (var ad in defs)
                {
                    var ar = new AttributeReference();
                    ar.SetAttributeFromBlock(ad, br.BlockTransform);
                    ar.TextString = AttributeText(ad.Tag, b, o);
                    br.AttributeCollection.AppendAttribute(ar);
                    tr.AddNewlyCreatedDBObject(ar, true);
                }
                ids.Add(id);
            }
            return ids;
        }

        static string AttributeText(string tag, StakeBase b, StakeBaseDrawOptions o)
        {
            switch (tag)
            {
                case TagName: return b.Name ?? "";
                case TagZ: return b.Z.ToString("F" + Math.Max(0, o.DecimalsZ), Inv);
                case TagScale: return b.Scale.ToString("0.00000000", Inv);
                case TagCode: return b.Code ?? "";
                default: return null;
            }
        }

        public static bool IsBase(Transaction tr, BlockReference br)
        {
            return string.Equals(BlockNameOf(tr, br), BlockName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Definición del bloque: la dinámica si existe y, si no, la normal (BricsCAD devuelve un id nulo en los bloques no dinámicos).</summary>
        static ObjectId BlockOf(BlockReference br) { return br.DynamicBlockTableRecord.IsNull ? br.BlockTableRecord : br.DynamicBlockTableRecord; }

        static string BlockNameOf(Transaction tr, BlockReference br)
        {
            var btr = (BlockTableRecord)tr.GetObject(BlockOf(br), OpenMode.ForRead);
            return btr.Name;
        }

        /// <summary>Lee una base de su bloque: nombre, anamorfosis y código de los atributos; la cota de la inserción (o del atributo <c>COTA</c> si la inserción está a 0).</summary>
        public static StakeBase Read(Transaction tr, BlockReference br)
        {
            var b = new StakeBase { X = br.Position.X, Y = br.Position.Y, Z = br.Position.Z, Name = "" };
            double zAtt = 0; bool hasZAtt = false;
            foreach (ObjectId aid in br.AttributeCollection)
            {
                var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead);
                string v = (ar.TextString ?? "").Trim();
                switch ((ar.Tag ?? "").ToUpperInvariant())
                {
                    case TagName: b.Name = v; break;
                    case TagCode: b.Code = v; break;
                    case TagScale: { double s; if (TryNum(v, out s) && s > 0) b.Scale = s; break; }
                    case TagZ: hasZAtt = TryNum(v, out zAtt); break;
                }
            }
            if (Math.Abs(b.Z) < 1e-12 && hasZAtt) b.Z = zAtt;
            return b;
        }

        static bool TryNum(string s, out double v)
        {
            return double.TryParse(s, NumberStyles.Float, Inv, out v) || double.TryParse(s.Replace(',', '.'), NumberStyles.Float, Inv, out v);
        }

        /// <summary>Todas las bases del espacio modelo (bloques <c>BASE</c>), en el orden del dibujo.</summary>
        public static List<StakeBaseRef> ReadAll(Transaction tr, Database db)
        {
            var res = new List<StakeBaseRef>();
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            foreach (ObjectId id in ms)
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                if (br == null || !IsBase(tr, br)) continue;
                res.Add(new StakeBaseRef { Id = id, Base = Read(tr, br) });
            }
            return res;
        }

        /// <summary>Cambia nombre, posición, cota, anamorfosis y código de una base ya dibujada y redibuja sus atributos.</summary>
        public static void Update(Transaction tr, ObjectId id, StakeBase b, StakeBaseDrawOptions o)
        {
            o = o ?? new StakeBaseDrawOptions();
            var br = (BlockReference)tr.GetObject(id, OpenMode.ForWrite);
            br.Position = new Point3d(b.X, b.Y, o.Draw3D ? b.Z : 0);
            br.ScaleFactors = new Scale3d(b.Scale);
            var btr = (BlockTableRecord)tr.GetObject(BlockOf(br), OpenMode.ForRead);
            var defs = new Dictionary<string, AttributeDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId eid in btr)
            {
                var ad = tr.GetObject(eid, OpenMode.ForRead) as AttributeDefinition;
                if (ad != null) defs[ad.Tag] = ad;
            }
            foreach (ObjectId aid in br.AttributeCollection)
            {
                var ar = (AttributeReference)tr.GetObject(aid, OpenMode.ForWrite);
                string tag = (ar.Tag ?? "").ToUpperInvariant();
                AttributeDefinition d;
                // primero se recoloca el atributo con la inserción y la escala nuevas (esto restablece el texto) y luego se escribe el texto
                if (defs.TryGetValue(tag, out d)) ar.SetAttributeFromBlock(d, br.BlockTransform);
                string text = AttributeText(tag, b, o);
                if (text != null) ar.TextString = text;
            }
        }

        /// <summary>Borra los bloques de las bases dadas.</summary>
        public static int Delete(Transaction tr, IEnumerable<ObjectId> ids)
        {
            int n = 0;
            foreach (var id in ids)
            {
                var e = (Entity)tr.GetObject(id, OpenMode.ForWrite);
                e.Erase(); n++;
            }
            return n;
        }
    }
}
