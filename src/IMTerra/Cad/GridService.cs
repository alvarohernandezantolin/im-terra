using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Servicios CAD de la edición de mallas (spec 022a): elegir la malla, guardar el .MDE sin pisar nada, polilíneas, puntos y caras del dibujo.</summary>
    public static class GridService
    {
        /// <summary>
        /// Malla de entrada: la superficie actual (si es una malla) o un fichero (.MDE, GeoTIFF, ASC). Devuelve null si se cancela.
        /// </summary>
        public static GridDem PickGrid(Database db, string which)
        {
            var current = SurfaceManager.Get(db);
            bool canCurrent = current is GridDem;
            string def = canCurrent ? "Actual" : "Fichero";
            string k = canCurrent
                ? Prompts.Keyword("Malla " + which + " [Actual/Fichero] <" + def + ">: ", def, "Actual", "Fichero")
                : Prompts.Keyword("Malla " + which + " [Fichero] <Fichero>: ", def, "Fichero");
            if (k == null) return null;
            if (k == "Actual") return (GridDem)current;
            using (var dlg = new OpenFileDialog { Filter = "Mallas de el programa de referencia, GeoTIFF y ASC (*.mde;*.tif;*.tiff;*.asc)|*.mde;*.tif;*.tiff;*.asc|Todos los ficheros|*.*", Title = "Malla " + which })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return null;
                CadUtil.Msg("Leyendo " + dlg.FileName + " ...");
                return LoadGrid(dlg.FileName);
            }
        }

        public static GridDem LoadGrid(string path)
        {
            var s = SurfaceIO.Load(path);
            var g = s as GridDem;
            if (g == null) throw new InvalidOperationException(path + " no es una malla (es " + s.Describe() + ").");
            return g;
        }

        /// <summary>Ruta del .MDE de salida (cuadro de guardar con aviso de sobrescritura).</summary>
        public static string AskOutput(string suggestion)
        {
            using (var dlg = new SaveFileDialog { Title = "Malla resultado", Filter = "Malla binaria de el programa de referencia (*.MDE)|*.MDE", FileName = suggestion, OverwritePrompt = true, DefaultExt = "MDE" })
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
        }

        /// <summary>Guarda la malla y, si se pide, la carga como superficie actual. Devuelve el mensaje de resultado.</summary>
        public static string Save(Database db, GridDem g, string path, bool loadAsCurrent)
        {
            g.UpdateStats();
            MdeWriter.Write(path, g);
            g.SourcePath = path; g.Name = Path.GetFileNameWithoutExtension(path);
            string msg = "Malla guardada en " + path + ": " + g.Cols + " × " + g.Rows + " nodos de " + g.Dx.ToString("0.###", CultureInfo.InvariantCulture) + " m, " + g.ValidCount + " con cota.";
            if (loadAsCurrent)
            {
                using (var tr = db.TransactionManager.StartTransaction()) { SurfaceManager.Set(tr, db, g); tr.Commit(); }
                msg += " Cargada como superficie actual.";
            }
            return msg;
        }

        /// <summary>Polilíneas cerradas designadas (anillos; las interiores son islas por la regla par-impar). Null si se cancela.</summary>
        public static List<IList<XYZ>> PickRings(string prompt)
        {
            var ids = Prompts.Select(prompt, "LWPOLYLINE,POLYLINE");
            if (ids == null || ids.Length == 0) { CadUtil.Msg("** No se ha designado ninguna polilínea."); return null; }
            var rings = new List<IList<XYZ>>();
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var id in ids)
                {
                    var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                    if (c == null) continue;
                    if (!c.Closed) CadUtil.Msg("Aviso: una polilínea no está cerrada; se cierra entre sus extremos.");
                    var pts = CadUtil.CurveVertices(c, 1.0);
                    if (pts.Count >= 3) rings.Add(pts);
                }
                tr.Commit();
            }
            if (rings.Count == 0) { CadUtil.Msg("** Ninguna de las entidades designadas es una polilínea válida."); return null; }
            return rings;
        }

        /// <summary>Puntos de IM-Terra del dibujo (de una capa o todos) con cota.</summary>
        public static List<XYZ> ReadPoints(Database db, string layer)
        {
            var res = new List<XYZ>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in PointService.AllPointIds(tr, db))
                {
                    var br = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    if (!string.IsNullOrWhiteSpace(layer) && !string.Equals(br.Layer, layer, StringComparison.OrdinalIgnoreCase)) continue;
                    var p = PointService.Read(tr, br);
                    if (p.HasZ) res.Add(new XYZ(p.X, p.Y, p.Z));
                }
                tr.Commit();
            }
            return res;
        }

        /// <summary>Vértices de las curvas de nivel designadas (con su cota).</summary>
        public static List<XYZ> ReadCurveVertices(ObjectId[] ids)
        {
            var res = new List<XYZ>();
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var id in ids)
                {
                    var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                    if (c != null) res.AddRange(CadUtil.CurveVertices(c, 0.5));
                }
                tr.Commit();
            }
            return res;
        }

        /// <summary>Caras 3D de una capa (cuatro vértices cada una).</summary>
        public static List<XYZ[]> ReadFaces(Database db, string layer)
        {
            var res = new List<XYZ[]>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    var f = tr.GetObject(id, OpenMode.ForRead) as Face;
                    if (f == null || !string.Equals(f.Layer, layer, StringComparison.OrdinalIgnoreCase)) continue;
                    var v = new XYZ[4];
                    for (short i = 0; i < 4; i++) { var p = f.GetVertexAt(i); v[i] = new XYZ(p.X, p.Y, p.Z); }
                    res.Add(v);
                }
                tr.Commit();
            }
            return res;
        }

        /// <summary>Aviso de tamaño antes de crear una malla grande (RF-16).</summary>
        public static bool ConfirmSize(double cols, double rows)
        {
            double n = cols * rows;
            if (n <= 4000000) return true;
            return Prompts.YesNo("La malla tendrá unos " + n.ToString("0", CultureInfo.InvariantCulture) + " nodos (" + (n * 4 / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture) + " MB). ¿Continuar?", false);
        }
    }
}
