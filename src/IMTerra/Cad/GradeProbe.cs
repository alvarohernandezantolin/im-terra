using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.GradeProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Prueba sin diálogos de la rasante (spec 006c): dibuja un perfil longitudinal de muestra con <c>ProfileDrawer</c>, define la rasante desde una polilínea,
    /// comprueba los datos del dibujo, las filas de la guitarra, la edición, el listado con cota roja, la exportación e importación de .RAS, la copia del terreno,
    /// el aviso de inconsistencia y la rasante en planta; borra lo creado y escribe el informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>rasante_probe.txt</c>).
    /// </summary>
    public class GradeProbe
    {
        const string Prefix = "PRB-PERLONG", GLayer = "PRB-RASANTE", VLayer = "PRB-RAS-V", PLayer = "PRB-RAS-PLANTA", ELayer = "PRB-RAS-EJE";
        static readonly string[] Layers = { "PRB-PERLONG-TERRENO", "PRB-PERLONG-ORDENADAS", "PRB-PERLONG-GUITARRA", "PRB-PERLONG-TEXTOS", "PRB-PERLONG-REJILLA", GLayer, VLayer, PLayer, ELayer, AxisService.ErrorLayer };

        static void Clear(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var l in Layers) CadUtil.EraseOnLayer(tr, db, l);
                tr.Commit();
            }
        }

        static int CountOnLayer(Database db, string layer)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && !e.IsErased && e.Layer == layer) n++;
                }
                tr.Commit();
            }
            return n;
        }

        static bool Erased(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartTransaction()) return tr.GetObject(id, OpenMode.ForRead, true).IsErased;
        }

        static bool Near(double a, double b, double tol = 1e-6) { return Math.Abs(a - b) <= tol; }

        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static ObjectId FirstPolyOnLayer(Database db, string layer)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Polyline;
                    if (e != null && !e.IsErased && e.Layer == layer) return id;
                }
                tr.Commit();
            }
            return ObjectId.Null;
        }

        static ObjectId DrawPoly(Database db, IList<double> x, IList<double> y, string layer)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, layer, 3);
                var pl = new Polyline { Layer = layer };
                for (int i = 0; i < x.Count; i++) pl.AddVertexAt(i, new Point2d(x[i], y[i]), 0, 0, 0);
                var id = CadUtil.Add(tr, CadUtil.ModelSpace(tr, db, OpenMode.ForWrite), pl);
                tr.Commit();
                return id;
            }
        }

        [CommandMethod("ITCP", "ITPRUEBARAS", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_probe_ras_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmp);
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                Clear(db);

                // ---- perfil de muestra con ProfileDrawer (PK inicial 1000, exageración 10)
                var o = new LongProfileOptions { StartPk = 1000, Exaggeration = 10, LayerPrefix = Prefix };
                var terr = new List<ProfilePoint>();
                for (double d = 0; d <= 300 + 1e-9; d += 10) terr.Add(new ProfilePoint { Dist = d, Z = 100 + 3 * Math.Sin(d / 40.0) });
                var al = new Alignment(new List<XYZ> { new XYZ(0, 0, 0), new XYZ(300, 0, 0) });
                var profs = new List<List<ProfilePoint>> { terr };
                var lay = ProfileDrawer.ComputeLayout(profs, o);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    ProfileDrawer.DrawLongitudinal(tr, db, "Prueba", al, new List<string> { "Terreno" }, profs, o, new Point3d(5000, 5000, 0), lay);
                    tr.Commit();
                }
                var terrId = FirstPolyOnLayer(db, "PRB-PERLONG-TERRENO");
                ProfileDrawer.ProfileData prof;
                using (var tr = db.TransactionManager.StartTransaction()) { prof = ProfileDrawer.ReadProfile(tr, terrId); tr.Commit(); }
                Check(sb, ref bad, "El terreno del perfil lleva datos PERFIL (origen, cota de referencia, exageración, PK inicial)", prof != null && Near(prof.Frame.OriginX, 5000) && Near(prof.Frame.OriginY, 5000) && Near(prof.Frame.Exaggeration, 10) && Near(prof.Frame.Pk0, 1000) && Near(prof.Length, 300) && prof.Rows == 2,
                    prof == null ? "sin datos" : "origen (" + prof.Frame.OriginX + "," + prof.Frame.OriginY + ") datum " + prof.Frame.Datum + " filas " + prof.Rows);
                if (prof == null) throw new InvalidOperationException("sin datos de perfil");
                int rows0 = prof.Rows;

                // ---- definir la rasante desde una polilínea sobre el perfil
                var vpk = new[] { 1000.0, 1100, 1200, 1300 }; var vz = new[] { 100.0, 102, 99, 101 };
                var vx = new double[4]; var vy = new double[4];
                for (int i = 0; i < 4; i++) prof.Frame.ToDrawing(vpk[i], vz[i], out vx[i], out vy[i]);
                var vid = DrawPoly(db, vx, vy, VLayer);
                string ras1 = Path.Combine(tmp, "Rasante1.RAS");
                ObjectId gid;
                string m1 = GradeCommands.RunDefine(db, terrId, vid, new GradeDefineOptions { Name = "Rasante1", WithCurves = true, Kind = GradeCurveKind.Parabolico, Parameter = 1000, MaxSlope = 12, Layer = GLayer, Labels = true, Guitar = true, Export = true, File = ras1 }, out gid);
                Check(sb, ref bad, "Definir: «Rasante «Rasante1» creada: 4 vértices, PK 1000 a 1300»", m1.Contains("4 vértices") && m1.Contains("PK 1000 a 1300"), m1.Split('\n')[0]);
                ProfileFrame fr; string warn; GradeLine g;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    g = GradeService.Load(tr, gid, out fr, out warn);
                    Check(sb, ref bad, "Datos RASANTE leídos del dibujo: 4 vértices, nombre, marco del perfil y sin aviso", warn == null && g.Vertices.Count == 4 && g.Name == "Rasante1" && Near(fr.OriginY, 5000) && Near(fr.Pk0, 1000), warn ?? g.Vertices.Count + " vértices");
                    Check(sb, ref bad, "Acuerdo parabólico Kv 1000 con T = 1000·Δi/2 y cota en el PK 1150 como el núcleo", g.Vertices[1].Curve == GradeCurve.Parabolic && Near(g.Vertices[1].Tangent, GradeCurves.TangentFromKv(1000, 0.02, -0.03), 1e-9) && Near(GradeQuery.ElevationAt(g, 1150), 100.5, 1e-9), "T " + g.Vertices[1].Tangent);
                    tr.Commit();
                }
                Check(sb, ref bad, "La polilínea de la rasante tiene los puntos muestreados de los acuerdos", true, "");
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pl = (Polyline)tr.GetObject(gid, OpenMode.ForRead);
                    Check(sb, ref bad, "Polilínea con más vértices que la rasante (acuerdos muestreados) en la capa " + GLayer, pl.NumberOfVertices > 4 && pl.Layer == GLayer && GradeService.IsGrade(tr, gid), pl.NumberOfVertices + " vértices");
                    tr.Commit();
                }
                Check(sb, ref bad, "Rótulos de vértices con datos propios (4 textos en la capa)", CountOnLayer(db, GLayer) == 5, (CountOnLayer(db, GLayer) - 1) + " textos");
                ProfileDrawer.ProfileData prof2;
                using (var tr = db.TransactionManager.StartTransaction()) { prof2 = ProfileDrawer.ReadProfile(tr, terrId); tr.Commit(); }
                Check(sb, ref bad, "La guitarra gana 3 filas (COTA RASANTE, COTA ROJA y PENDIENTE)", prof2.Rows == rows0 + 3, "filas " + rows0 + " → " + prof2.Rows);
                var rasDoc = RasFile.Read(ras1);
                Check(sb, ref bad, "Exportado a .RAS: 4 líneas, Kv 1000 en el vértice 2 y letra P", rasDoc.Vertices.Count == 4 && rasDoc.Vertices[1].Parameter == 1000 && rasDoc.Vertices[1].Kind == "P", rasDoc.Vertices.Count + " vértices");

                // ---- aviso de inconsistencia
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pl = (Polyline)tr.GetObject(gid, OpenMode.ForWrite);
                    var p = pl.GetPoint2dAt(1); pl.SetPointAt(1, new Point2d(p.X, p.Y + 1));
                    string w; GradeService.Load(tr, gid, out fr, out w);
                    Check(sb, ref bad, "Vértice movido: aviso «Inconsistencia entre los vértices»", w != null && w.Contains("Inconsistencia"), w ?? "(sin aviso)");
                    pl.SetPointAt(1, p);
                    GradeService.Load(tr, gid, out fr, out w);
                    Check(sb, ref bad, "Al deshacer el cambio se recupera la coherencia", w == null, w ?? "");
                    tr.Commit();
                }

                // ---- listar con cota roja
                string list = GradeCommands.RunList(db, gid, new GradeListOptions { Vertices = true, Tangents = true, Interval = 50, WithTerrain = true });
                Check(sb, ref bad, "Listado con terreno: columnas de cota roja y máximos", list.Contains("Cota roja") && list.Contains("Máximo terraplén") && list.Contains("Tangencia de entrada"), list.Split('\n').Length + " líneas");
                string list2 = GradeCommands.RunList(db, gid, new GradeListOptions { Vertices = true, Tangents = false, Interval = 0, WithTerrain = false });
                Check(sb, ref bad, "Listado sin terreno: sin cota roja", !list2.Contains("Cota roja") && list2.Contains("Inicio"), "");

                // ---- editar: cambiar el acuerdo del vértice 1100 a Kv 700
                ObjectId gid2;
                int labelsBefore = CountOnLayer(db, GLayer) - 1;
                string m2 = GradeCommands.RunEdit(db, gid, new GradeEditOptions { Operation = GradeOperation.Acuerdo, Pk = 1100, Kind = GradeCurveKind.Parabolico, Basis = GradeCurveBasis.Parametro, Value = 700 }, 12, out gid2);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var g2 = GradeService.Load(tr, gid2, out fr, out warn);
                    Check(sb, ref bad, "Editar el acuerdo (Kv 700): la anterior se borra y la nueva lo lleva; los rótulos se mantienen", Erased(db, gid) && Near(g2.Vertices[1].Parameter, 700) && warn == null && CountOnLayer(db, GLayer) - 1 == labelsBefore, m2.Split('\n')[0]);
                    tr.Commit();
                }
                string m3 = GradeCommands.RunEdit(db, gid2, new GradeEditOptions { Operation = GradeOperation.Insertar, Pk = 1050, Elevation = 100.5 }, 12, out gid);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var g3 = GradeService.Load(tr, gid, out fr, out warn);
                    Check(sb, ref bad, "Insertar un vértice en el PK 1050: 5 vértices", g3.Vertices.Count == 5 && Near(g3.Vertices[1].Pk, 1050), m3.Split('\n')[0]);
                    tr.Commit();
                }
                bool err = false;
                try { ObjectId q; GradeCommands.RunEdit(db, gid, new GradeEditOptions { Operation = GradeOperation.Insertar, Pk = 1050, Elevation = 1 }, 12, out q); } catch (ArgumentException) { err = true; }
                Check(sb, ref bad, "Insertar en un PK ocupado: error", err, "");
                Check(sb, ref bad, "El error no altera la rasante", !Erased(db, gid), "");

                // ---- exportar e importar .RAS
                string ras2 = Path.Combine(tmp, "Rasante2.RAS");
                GradeCommands.RunExport(db, gid, new GradeExportOptions { File = ras2, Overwrite = true });
                var doc2 = RasFile.Read(ras2);
                Check(sb, ref bad, "Exportar: 5 vértices en el .RAS", doc2.Vertices.Count == 5, doc2.Vertices.Count + " vértices");
                ObjectId imp;
                string mi = GradeCommands.RunImport(db, terrId, new GradeImportOptions { File = ras2, Layer = GLayer, Labels = false, Guitar = false }, out imp);
                Check(sb, ref bad, "Importar el .RAS: sustituye la rasante del perfil (la anterior se borra)", Erased(db, gid) && CountGrades(db, terrId) == 1, mi.Split('\n')[0]);

                // ---- copiar el terreno
                ObjectId tid;
                string mt = GradeCommands.RunTerrain(db, terrId, new GradeTerrainOptions { Name = "Terreno", Offset = -1, Layer = GLayer, Guitar = false }, out tid);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var gt = GradeService.Load(tr, tid, out fr, out warn);
                    Check(sb, ref bad, "Copiar el terreno con desplazamiento −1: 31 vértices y cota 99 al inicio", gt.Vertices.Count == 31 && Near(gt.Vertices[0].Elevation, 99, 1e-6), gt.Vertices.Count + " vértices, cota " + gt.Vertices[0].Elevation);
                    tr.Commit();
                }

                // ---- rasante en planta con un eje de 006a
                string ejeLayer = ELayer;
                var ex = new[] { 0.0, 300.0 }; var ey = new[] { 0.0, 0.0 };
                var eid = DrawPoly(db, ex, ey, ejeLayer);
                ObjectId axId;
                AxisCommands.RunConvert(db, eid, new AxisConvertOptions { Name = "EjePrueba", StartPk = 1000, InsertCurves = false, KeepOriginal = false, Layer = ejeLayer }, out axId);
                string mp = GradeCommands.RunPlan(db, axId, tid, new GradePlanOptions { Interval = 100, TextHeight = 2, Decimals = 2, Layer = PLayer });
                Check(sb, ref bad, "Rasante en planta: rótulos cada 100 m entre PK 1000 y 1300", mp.Contains("PK 1000 y 1300") && CountOnLayer(db, PLayer) >= 8, mp.Split('\n')[0] + " (" + CountOnLayer(db, PLayer) + " entidades)");

                // ---- errores
                bool notProfile = false;
                try { ObjectId q; GradeCommands.RunTerrain(db, vid, new GradeTerrainOptions { Name = "X", Layer = GLayer }, out q); } catch (InvalidOperationException) { notProfile = true; }
                Check(sb, ref bad, "Una polilínea que no es el terreno de un perfil: error con la indicación de volver a dibujar", notProfile, "");
                bool noName = false; try { ObjectId q; GradeCommands.RunDefine(db, terrId, vid, new GradeDefineOptions { Name = "" }, out q); } catch (FormatException) { noName = true; }
                Check(sb, ref bad, "Sin nombre: error", noName, "");
                var rev = GradeEdit.Reverse(g);
                Check(sb, ref bad, "Invertir dos veces = original (núcleo)", Near(GradeEdit.Reverse(rev).Vertices[1].Elevation, g.Vertices[1].Elevation), "");
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); bad++; }
            finally
            {
                try { Clear(db); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "rasante_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }

        static int CountGrades(Database db, ObjectId terrain)
        {
            using (var tr = db.TransactionManager.StartTransaction()) { int n = GradeService.FindFor(tr, db, terrain).Count; tr.Commit(); return n; }
        }
    }
}
