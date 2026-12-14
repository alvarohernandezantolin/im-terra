using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>
    /// Movimientos de tierras en el dibujo (spec 043, RF-9, RF-10): carga la superficie de partida (la actual o una del conjunto), calcula con
    /// <c>IMTerra.Core.Earthworks</c>, escribe la superficie nueva como un <c>.SUP</c> nuevo (nunca se sobrescribe nada), la suma al conjunto de
    /// superficies del trabajo y dibuja la explanada, el contacto y los puntos de inflexión.
    /// </summary>
    public static class EarthworksService
    {
        /// <summary>Superficie de partida: la actual (nombre vacío) o una del conjunto; devuelve la malla y la ruta del fichero (o vacía).</summary>
        public static TriMesh LoadMesh(Database db, string name, out string sourcePath, out string label)
        {
            ISurface s;
            if (string.IsNullOrWhiteSpace(name))
            {
                s = SurfaceManager.Get(db);
                if (s == null) throw new InvalidOperationException("No hay superficie actual: use ITSUPACT o indique una superficie del conjunto.");
            }
            else
            {
                var set = SurfaceSetService.Load(db, new List<string>());
                var ws = set.Find(name.Trim());
                if (ws == null) throw new InvalidOperationException("La superficie «" + name.Trim() + "» no está en el conjunto (ITSUPCONJUNTO).");
                s = SurfaceSetService.Resolve(db, ws);
            }
            var tin = s as Tin;
            if (tin == null) throw new InvalidOperationException("La superficie de partida debe ser una triangulación (.SUP, LandXML), no una malla regular.");
            sourcePath = tin.SourcePath ?? "";
            label = string.IsNullOrWhiteSpace(tin.Name) ? Path.GetFileNameWithoutExtension(sourcePath) : tin.Name;
            return SurfaceMeshCache.Get(tin);
        }

        /// <summary>Un nombre de fichero que no existe: «&lt;partida&gt;&lt;sufijo&gt;.SUP» (y _2, _3… si ya está), junto a la superficie de partida o a falta de ella junto al dibujo.</summary>
        public static string NextFile(Database db, string sourcePath, string suffix)
        {
            string dir = null, baseName = "Superficie";
            if (!string.IsNullOrWhiteSpace(sourcePath)) { dir = Path.GetDirectoryName(Path.GetFullPath(sourcePath)); baseName = Path.GetFileNameWithoutExtension(sourcePath); }
            if (string.IsNullOrEmpty(dir))
            {
                try { dir = Path.GetDirectoryName(db.Filename); } catch { }
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) dir = Path.GetTempPath();
            }
            string path = Path.Combine(dir, baseName + suffix + ".SUP");
            for (int i = 2; File.Exists(path); i++) path = Path.Combine(dir, baseName + suffix + "_" + i.ToString(CultureInfo.InvariantCulture) + ".SUP");
            return path;
        }

        /// <summary>Taludes por lado de «2=1.5/1;4=0.5/1» (lado numerado desde 1 en el orden de la polilínea): una lista con un valor por lado (null = el general).</summary>
        public static List<SlopePair> ParsePerSide(string text, int sides)
        {
            var res = new List<SlopePair>();
            for (int i = 0; i < sides; i++) res.Add(null);
            if (string.IsNullOrWhiteSpace(text)) return res;
            var inv = CultureInfo.InvariantCulture;
            foreach (string part in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string p = part.Trim().Replace(',', '.');
                int eq = p.IndexOf('=');
                int slash = p.IndexOf('/');
                int side; double cut, fill;
                if (eq < 0 || slash < eq || !int.TryParse(p.Substring(0, eq).Trim(), NumberStyles.Integer, inv, out side)
                    || !double.TryParse(p.Substring(eq + 1, slash - eq - 1).Trim(), NumberStyles.Float, inv, out cut) || !double.TryParse(p.Substring(slash + 1).Trim(), NumberStyles.Float, inv, out fill))
                    throw new FormatException("«" + part.Trim() + "» no es un talud por lado válido: use «lado=desmonte/terraplén», por ejemplo «2=1.5/1».");
                if (side < 1 || side > sides) throw new FormatException("La polilínea tiene " + sides + " lados: el lado " + side + " no existe.");
                if (cut < 0 || fill < 0) throw new FormatException("Los taludes no pueden ser negativos (lado " + side + ").");
                res[side - 1] = new SlopePair(cut, fill);
            }
            return res;
        }

        /// <summary>Escribe la superficie nueva, la suma al conjunto como «Proyecto» y, si se pide, la hace la actual. Devuelve la ruta y un texto.</summary>
        public static string Finish(Database db, TriMesh mesh, string path, bool addToSet, bool makeCurrent)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (File.Exists(path)) throw new IOException("El fichero «" + path + "» ya existe: no se sobrescribe.");
            SupWriter.Write(path, mesh, new SupWriteOptions { Name = Path.GetFileNameWithoutExtension(path), Overwrite = false });
            var sb = new System.Text.StringBuilder("  Superficie nueva en " + path + ".");
            if (addToSet)
            {
                var w = new List<string>();
                var set = SurfaceSetService.Load(db, w);
                var ws = set.AddFile(path);
                ws.Function = SurfaceFunction.Project;
                SurfaceSetService.Save(db, set);
                sb.Append(" Añadida al conjunto como «").Append(ws.Name).Append("» (Proyecto).");
            }
            if (makeCurrent)
            {
                var tin = (Tin)SurfaceIO.Load(path);
                SurfaceMeshCache.Set(tin, mesh);
                using (var tr = db.TransactionManager.StartTransaction()) { SurfaceManager.Set(tr, db, tin); tr.Commit(); }
                sb.Append(" Es la superficie actual.");
            }
            return sb.ToString();
        }

        /// <summary>Dibuja la explanada (SUP-EXPLANADA), el contacto (SUP-CONTACTOS) y los puntos de inflexión (SUP-INFLEXION).</summary>
        public static int DrawContact(Transaction tr, Database db, EarthContact ct, EarthSurfaceResult sf)
        {
            var o = new EarthSurfaceOptions();
            CadUtil.EnsureLayer(tr, db, o.ExplanadaLayer, (short)o.ExplanadaColor);
            CadUtil.EnsureLayer(tr, db, o.ContactLayer, (short)o.ContactColor);
            CadUtil.EnsureLayer(tr, db, o.InflexionLayer, (short)o.InflexionColor);
            var ms = CadUtil.ModelSpace(tr, db);
            int n = 0;
            foreach (var ring in ct.ExplanadaRings) { AddPoly3d(tr, ms, o.ExplanadaLayer, ring, true); n++; }
            AddPoly3d(tr, ms, o.ContactLayer, sf != null && sf.Contact != null ? sf.Contact : ct.Rings[0], true); n++;
            foreach (var line in ct.OpenLines) { AddPoly3d(tr, ms, o.ContactLayer, line, false); n++; }
            var seen = new HashSet<string>();
            foreach (var p in ct.Hips.Select(h => h[1]))
            {
                if (!seen.Add(Math.Round(p.X, 4).ToString(CultureInfo.InvariantCulture) + "," + Math.Round(p.Y, 4).ToString(CultureInfo.InvariantCulture))) continue;
                var pt = new DBPoint(new Point3d(p.X, p.Y, p.Z)) { Layer = o.InflexionLayer };
                ms.AppendEntity(pt); tr.AddNewlyCreatedDBObject(pt, true);
            }
            return n;
        }

        /// <summary>Polilíneas 3D en una capa (que se crea si falta); devuelve cuántas.</summary>
        public static int DrawLines(Database db, string layer, short color, IList<IList<XYZ>> lines, IList<bool> closed)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, layer, color);
                var ms = CadUtil.ModelSpace(tr, db);
                for (int i = 0; i < lines.Count; i++)
                {
                    if (lines[i].Count < 2) continue;
                    AddPoly3d(tr, ms, layer, lines[i], closed[i]); n++;
                }
                tr.Commit();
            }
            return n;
        }

        internal static void AddPoly3d(Transaction tr, BlockTableRecord ms, string layer, IList<XYZ> pts, bool closed)
        {
            var col = new Point3dCollection();
            foreach (var p in pts) col.Add(new Point3d(p.X, p.Y, p.Z));
            var pl = new Polyline3d(Poly3dType.SimplePoly, col, closed) { Layer = layer };
            ms.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
        }

        /// <summary>Vértices de la polilínea cerrada (arcos discretizados con flecha de 1 cm); lanza si no es cerrada.</summary>
        public static List<XYZ> ClosedVertices(Transaction tr, ObjectId id)
        {
            var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
            if (c == null) throw new InvalidOperationException("Hay que designar una polilínea.");
            if (!c.Closed && c.StartPoint.DistanceTo(c.EndPoint) > 1e-6) throw new InvalidOperationException("La polilínea no es cerrada.");
            var v = CadUtil.CurveVertices(c, 0.01);
            if (v.Count > 1 && Math.Abs(v[0].X - v[v.Count - 1].X) < 1e-9 && Math.Abs(v[0].Y - v[v.Count - 1].Y) < 1e-9) v.RemoveAt(v.Count - 1);
            return v;
        }
    }
}
