using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.VegetationCommands))]

namespace IMTerra.Commands
{
    /// <summary>Árboles y zonas verdes a partir del MDS de dron (superficie actual) y la ortofoto insertada.</summary>
    public class VegetationCommands
    {
        public const string KindTree = "ARBOL";
        public const string KindZone = "ZONA_VERDE";
        const string DefaultBlock = "ITCP_ARBOL";

        [CommandMethod("ITCP", "ITVEGETACION", CommandFlags.Modal)]
        public void Detect()
        {
            var doc = CadUtil.Doc;
            var db = doc.Database;
            try
            {
                var surf = Prompts.CurrentSurface(db);
                if (surf == null) return;
                var o = AppSettings.Current.Vegetation;
                if (!OptionsForm.Edit("Árboles y zonas verdes", ref o,
                    "La superficie actual debe ser el MDS del vuelo (con la vegetación, no el terreno limpio) y debe haber una ortofoto insertada en la zona. Árboles: máximos de altura sobre el terreno dentro de la vegetación (verde de la ortofoto). Zonas verdes: manchas de vegetación.")) return;
                AppSettings.Current.Vegetation = o;
                AppSettings.Save();
                if (!o.DrawTrees && !o.DrawZones) { CadUtil.Msg("No hay nada marcado para dibujar."); return; }

                var zone = Prompts.PickZone(doc.Editor, db);
                if (zone == null) return;
                var b = Bounds2.Of(zone);

                RgbRaster ortho;
                string imageName;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var img = ImageService.FindImageAt(tr, db, (b.MinX + b.MaxX) / 2, (b.MinY + b.MaxY) / 2);
                    if (img == null) { CadUtil.Msg("No hay ninguna ortofoto insertada en la zona (ITIMGINS): hace falta para distinguir la vegetación."); return; }
                    ortho = ImageService.LoadRaster(tr, img, Math.Min(0.25, o.Resolution / 2));
                    imageName = System.IO.Path.GetFileName(ImageService.ImagePath(tr, img));
                    tr.Commit();
                }
                CadUtil.Msg("Analizando vegetación con la ortofoto " + imageName + "...");
                var res = Vegetation.Detect(surf, ortho, b, zone, o.ToCore());

                using (var tr = db.TransactionManager.StartTransaction())
                {
                    DrawResult(tr, db, res, o, b, out int trees, out int skipped, out int zones);
                    tr.Commit();
                    CadUtil.Msg(string.Format("Vegetación: {0:F0} m² (umbral de verde {1:F3}). {2} árboles{3}, {4} zonas verdes.",
                        res.VegetationArea, res.GreenThreshold, trees, skipped > 0 ? " (" + skipped + " ya estaban)" : "", zones));
                    if (res.Trees.Count == 0 && o.DrawTrees)
                        CadUtil.Msg("No se han encontrado copas: compruebe que la superficie actual es el MDS (con vegetación) y no el terreno, o baje la altura mínima.");
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>Dibuja los árboles (bloques) y las zonas verdes detectados.</summary>
        internal static void DrawResult(Transaction tr, Database db, VegetationResult res, VegetationOptions o, Bounds2 b, out int trees, out int skipped, out int zones)
        {
            var ms = CadUtil.ModelSpace(tr, db);
            CadUtil.EnsureRegApp(tr, db);
            trees = 0; skipped = 0; zones = 0;
            if (o.DrawTrees)
            {
                string layer = CadUtil.CleanSymbolName(o.LayerTrees);
                CadUtil.EnsureLayer(tr, db, layer, o.ColorTrees);
                string blockName = string.IsNullOrWhiteSpace(o.BlockName) ? MostUsedBlock(tr, db, layer) ?? DefaultBlock : o.BlockName.Trim();
                var blockId = EnsureBlock(tr, db, blockName);
                CadUtil.Msg("Bloque de árbol: " + blockName);
                var existing = o.AvoidExisting ? ExistingTrees(tr, db, layer, b) : new List<XYZ>();
                double unit = BlockRadius(tr, blockId);
                foreach (var t in res.Trees)
                {
                    if (existing.Any(e => (e.X - t.X) * (e.X - t.X) + (e.Y - t.Y) * (e.Y - t.Y) < o.MinTreeSpacing * o.MinTreeSpacing)) { skipped++; continue; }
                    double scale = o.ScaleByCrown ? t.Radius / unit : o.FixedScale;
                    var br = new BlockReference(new Point3d(t.X, t.Y, o.Draw3D ? t.Ground : 0), blockId)
                    {
                        Layer = layer,
                        ScaleFactors = new Scale3d(scale)
                    };
                    CadUtil.Add(tr, ms, br);
                    CadUtil.SetXData(br, KindTree, new TypedValue((int)DxfCode.ExtendedDataReal, t.Height),
                        new TypedValue((int)DxfCode.ExtendedDataReal, t.Radius));
                    trees++;
                }
            }
            if (o.DrawZones)
            {
                string layer = CadUtil.CleanSymbolName(o.LayerZones);
                CadUtil.EnsureLayer(tr, db, layer, o.ColorZones);
                foreach (var z in res.Zones)
                {
                    // Borde suave: los contornos de la malla son escalonados
                    var pts = RasterOps.SmoothLine(z.Concat(z.Take(3)).ToList(), 2).Skip(2).Take(z.Count).ToList();
                    if (pts.Count < 3) pts = z;
                    var pl = new Polyline(pts.Count);
                    for (int i = 0; i < pts.Count; i++) pl.AddVertexAt(i, new Point2d(pts[i].X, pts[i].Y), 0, 0, 0);
                    pl.Closed = true;
                    pl.Layer = layer;
                    var id = CadUtil.Add(tr, ms, pl);
                    CadUtil.SetXData(pl, KindZone, new TypedValue((int)DxfCode.ExtendedDataReal, Math.Abs(pl.Area)));
                    if (o.HatchZones)
                    {
                        var h = new Hatch { Layer = layer };
                        CadUtil.Add(tr, ms, h);
                        h.SetHatchPattern(HatchPatternType.PreDefined, "GRASS");
                        h.PatternScale = 0.5;
                        h.Associative = false;
                        h.AppendLoop(HatchLoopTypes.Outermost, new ObjectIdCollection { id });
                        h.EvaluateHatch(true);
                    }
                    zones++;
                }
            }
        }

        /// <summary>Bloque del árbol: el que haya en el dibujo con ese nombre o uno sencillo (copa de radio 1 con ramas).</summary>
        static ObjectId EnsureBlock(Transaction tr, Database db, string name)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (bt.Has(name)) return bt[name];
            bt.UpgradeOpen();
            var btr = new BlockTableRecord { Name = CadUtil.CleanSymbolName(name), Origin = Point3d.Origin };
            var id = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);
            void Ent(Entity e)
            {
                e.Layer = "0";
                e.ColorIndex = 0;
                btr.AppendEntity(e);
                tr.AddNewlyCreatedDBObject(e, true);
            }
            // Copa ondulada (arcos hacia fuera) y ramas, como el símbolo de árbol habitual en planta
            var crown = new Polyline();
            int lobes = 8;
            for (int k = 0; k < lobes; k++)
            {
                double a = 2 * Math.PI * k / lobes;
                crown.AddVertexAt(k, new Point2d(Math.Cos(a) * 0.87, Math.Sin(a) * 0.87), 0.42, 0, 0); // lóbulos hacia fuera hasta radio ≈ 1
            }
            crown.Closed = true;
            Ent(crown);
            for (int k = 0; k < 6; k++)
            {
                double a = 2 * Math.PI * k / 6 + 0.3;
                Ent(new Line(Point3d.Origin, new Point3d(Math.Cos(a) * 0.55, Math.Sin(a) * 0.55, 0)));
            }
            Ent(new DBPoint(Point3d.Origin));
            return id;
        }

        /// <summary>Radio del bloque (para escalarlo al radio de la copa).</summary>
        static double BlockRadius(Transaction tr, ObjectId blockId)
        {
            var btr = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            double r = 0;
            foreach (ObjectId id in btr)
            {
                try
                {
                    var e = ((Entity)tr.GetObject(id, OpenMode.ForRead)).GeometricExtents;
                    r = Math.Max(r, Math.Max(Math.Max(Math.Abs(e.MinPoint.X), Math.Abs(e.MaxPoint.X)), Math.Max(Math.Abs(e.MinPoint.Y), Math.Abs(e.MaxPoint.Y))));
                }
                catch { }
            }
            return r > 1e-6 ? r : 1;
        }

        /// <summary>Bloque más insertado en la capa (el árbol que ya se usa en los planos).</summary>
        static string MostUsedBlock(Transaction tr, Database db, string layer)
        {
            var count = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var rx = RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                if (!id.ObjectClass.IsDerivedFrom(rx)) continue;
                var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (!br.Layer.Equals(layer, StringComparison.OrdinalIgnoreCase)) continue;
                var name = ((BlockTableRecord)tr.GetObject(br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord, OpenMode.ForRead)).Name;
                count[name] = count.TryGetValue(name, out int c) ? c + 1 : 1;
            }
            return count.Count == 0 ? null : count.OrderByDescending(kv => kv.Value).First().Key;
        }

        static List<XYZ> ExistingTrees(Transaction tr, Database db, string layer, Bounds2 b)
        {
            var res = new List<XYZ>();
            var rx = RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                if (!id.ObjectClass.IsDerivedFrom(rx)) continue;
                var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (!br.Layer.Equals(layer, StringComparison.OrdinalIgnoreCase)) continue;
                if (!b.Contains(br.Position.X, br.Position.Y, 10)) continue;
                res.Add(new XYZ(br.Position.X, br.Position.Y, 0));
            }
            return res;
        }
    }
}
