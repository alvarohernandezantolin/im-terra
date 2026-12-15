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

[assembly: CommandClass(typeof(IMTerra.Cad.GuitarProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Prueba sin diálogos de las guitarras definibles (spec 035): dibuja un perfil longitudinal con la guitarra de siempre y con la plantilla de solo terreno, define una
    /// rasante con esa guitarra, dibuja una matriz de transversales con una guitarra elegida y resuelve un <c>.GTR</c> de referencia; borra lo creado y escribe el informe
    /// en <c>ITCP_PRUEBA_SALIDA</c> (<c>guitarra_probe.txt</c>).
    /// </summary>
    public class GuitarProbe
    {
        static readonly string[] Prefixes = { "PRB-GA", "PRB-GB", "PRB-GC", "PRB-GD" };
        const string GLayer = "PRB-GRASANTE", VLayer = "PRB-GRAS-V";

        static void Clear(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null || e.IsErased) continue;
                    if (Prefixes.Any(p => e.Layer.StartsWith(p, StringComparison.OrdinalIgnoreCase)) || e.Layer == GLayer || e.Layer == VLayer || e.Layer == "PERTRAN-GUITARRA" || e.Layer == "PERTRAN-TEXTO" || e.Layer == "PERTRAN-TERRENO" || e.Layer == "PERTRAN-EJE" || e.Layer == "PERTRAN-GUITARRA_N")
                    { e.UpgradeOpen(); e.Erase(); }
                }
                tr.Commit();
            }
        }

        static List<string> Texts(Database db, Func<string, bool> layer)
        {
            var r = new List<string>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var t = tr.GetObject(id, OpenMode.ForRead) as DBText;
                    if (t != null && !t.IsErased && layer(t.Layer)) r.Add(t.TextString);
                }
                tr.Commit();
            }
            return r;
        }

        static int Count(Database db, Func<string, bool> layer)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && !e.IsErased && layer(e.Layer)) n++;
                }
                tr.Commit();
            }
            return n;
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

        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static void DrawProfile(Database db, string prefix, string spec, double y0, out ProfileDrawer.ProfileData prof, out ObjectId terrId)
        {
            var o = new LongProfileOptions { StartPk = 1000, Exaggeration = 10, LayerPrefix = prefix, GuitarSpec = spec };
            var terr = new List<ProfilePoint>();
            for (double d = 0; d <= 300 + 1e-9; d += 10) terr.Add(new ProfilePoint { Dist = d, Z = 100 + 3 * Math.Sin(d / 40.0) });
            var al = new Alignment(new List<XYZ> { new XYZ(0, 0, 0), new XYZ(300, 0, 0) });
            var profs = new List<List<ProfilePoint>> { terr };
            var lay = ProfileDrawer.ComputeLayout(profs, o);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ProfileDrawer.DrawLongitudinal(tr, db, "Prueba", al, new List<string> { "Terreno" }, profs, o, new Point3d(5000, y0, 0), lay);
                tr.Commit();
            }
            terrId = FirstPolyOnLayer(db, prefix + "-TERRENO");
            using (var tr = db.TransactionManager.StartTransaction()) { prof = ProfileDrawer.ReadProfile(tr, terrId); tr.Commit(); }
        }

        [CommandMethod("ITCP", "ITPRUEBAGUIT", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                Clear(db);

                // ---- 1. la guitarra de siempre (sin guitarra definida)
                ProfileDrawer.ProfileData p1; ObjectId t1;
                DrawProfile(db, "PRB-GA", "", 5000, out p1, out t1);
                var tx1 = Texts(db, l => l.StartsWith("PRB-GA"));
                Check(sb, ref bad, "Guitarra de siempre: título «DISTANCIA AL ORIGEN», 2 filas y sin capas de la guitarra definida", p1 != null && p1.Rows == 2 && tx1.Contains("DISTANCIA AL ORIGEN") && Count(db, l => l.StartsWith("PRB-GA-GUIT-LINEA")) == 0,
                    p1 == null ? "sin datos" : "filas " + p1.Rows + ", textos " + tx1.Count);
                Check(sb, ref bad, "Las guitarras propias (IMTerra-longitudinal) dan el dibujo de siempre", GuitarFile.Resolve("IMTerra-longitudinal") == null && GuitarFile.Resolve("") == null, "");

                // ---- 2. plantilla de terreno: solo los elementos de terreno en el perfil
                ProfileDrawer.ProfileData p2; ObjectId t2;
                DrawProfile(db, "PRB-GB", RefProgram.CodeLower, 4000, out p2, out t2);
                var tx2 = Texts(db, l => l.StartsWith("PRB-GB"));
                Check(sb, ref bad, "Guitarra de terreno: filas de terreno (cotas, distancias a origen y parciales) con los títulos de referencia", tx2.Contains("Cotas de Terreno") && tx2.Contains("Distancias a Origen") && tx2.Contains("Distancias Parciales"), "textos " + tx2.Count);
                Check(sb, ref bad, "Guitarra de terreno: las filas de rasante (pendientes, rojas) no se dibujan con el perfil", !tx2.Contains("Pendientes") && !tx2.Contains("Cotas de Rasante"), "");
                Check(sb, ref bad, "Guitarra de terreno: capas PRB-GB-GUIT-LINEA y -LINEASEP con rayas y marcas", Count(db, l => l == "PRB-GB-GUIT-LINEA") == 3 && Count(db, l => l == "PRB-GB-GUIT-LINEASEP") > 40,
                    "rayas " + Count(db, l => l == "PRB-GB-GUIT-LINEA") + ", en LINEASEP " + Count(db, l => l == "PRB-GB-GUIT-LINEASEP"));
                Check(sb, ref bad, "Guitarra de terreno: el terreno lleva datos PERFIL con las filas necesarias (3 filas de 7 unidades × alto)", p2 != null && p2.Rows >= 3, p2 == null ? "sin datos" : "filas " + p2.Rows);
                if (p2 == null) throw new InvalidOperationException("sin datos de perfil");

                // ---- 3. rasante con la guitarra de terreno: añade pendientes, rojas y rasante
                var vpk = new[] { 1000.0, 1100, 1200, 1300 }; var vz = new[] { 100.0, 102, 99, 101 };
                var vx = new double[4]; var vy = new double[4];
                for (int i = 0; i < 4; i++) p2.Frame.ToDrawing(vpk[i], vz[i], out vx[i], out vy[i]);
                var vid = DrawPoly(db, vx, vy, VLayer);
                ObjectId gid;
                string m = GradeCommands.RunDefine(db, t2, vid, new GradeDefineOptions { Name = "RasanteG", WithCurves = true, Kind = GradeCurveKind.Parabolico, Parameter = 1000, MaxSlope = 12, Layer = GLayer, Labels = false, Guitar = true, GuitarSpec = RefProgram.CodeLower }, out gid);
                var tx3 = Texts(db, l => l.StartsWith("PRB-GB"));
                Check(sb, ref bad, "Rasante con guitarra de terreno: filas Pendientes, Cotas de Rasante y Cotas Rojas bajo las del perfil", tx3.Contains("Pendientes") && tx3.Contains("Cotas de Rasante") && (tx3.Contains("Cotas Rojas Desmonte") || tx3.Contains("Cotas Rojas Terraplen")), m.Split('\n')[0]);
                Check(sb, ref bad, "Rasante con guitarra de terreno: texto de pendiente con el formato «i = …%  d = …»", tx3.Any(t => t.StartsWith("i = ") && t.Contains("%  d = ")), string.Join(" | ", tx3.Where(t => t.StartsWith("i = ")).Take(3)));
                Check(sb, ref bad, "Rasante con guitarra de terreno: no salen las filas de siempre (COTA RASANTE, COTA ROJA, PENDIENTE)", !tx3.Contains("COTA RASANTE") && !tx3.Contains("PENDIENTE"), "");

                // ---- 4. rasante con la guitarra de siempre en otro perfil
                ProfileDrawer.ProfileData p4; ObjectId t4;
                DrawProfile(db, "PRB-GC", "", 3000, out p4, out t4);
                for (int i = 0; i < 4; i++) p4.Frame.ToDrawing(vpk[i], vz[i], out vx[i], out vy[i]);
                var vid4 = DrawPoly(db, vx, vy, VLayer);
                ObjectId gid4;
                GradeCommands.RunDefine(db, t4, vid4, new GradeDefineOptions { Name = "RasanteS", WithCurves = true, Kind = GradeCurveKind.Parabolico, Parameter = 1000, MaxSlope = 12, Layer = GLayer, Labels = false, Guitar = true, GuitarSpec = "" }, out gid4);
                var tx4 = Texts(db, l => l.StartsWith("PRB-GC"));
                Check(sb, ref bad, "Rasante de siempre: COTA RASANTE y PENDIENTE", tx4.Contains("COTA RASANTE") && tx4.Contains("PENDIENTE"), "");

                // ---- 5. transversales con una guitarra elegida
                var doc = new TraDocument();
                var a = new TraProfile { Pk = 0 };
                a.Points.Add(new TraPoint { Offset = -6, Elevation = 10.5, Layer = "TN" }); a.Points.Add(new TraPoint { Offset = 0, Elevation = 10, Layer = "Eje" }); a.Points.Add(new TraPoint { Offset = 4, Elevation = 10.8, Layer = "TN" });
                doc.Profiles.Add(a);
                var plan = CrossDrawer.Build(doc, new CrossDrawOptions { GuitarDef = GuitarFile.Resolve("simple") }, new XYZ(9000, 9000, 0), "Prueba guitarra");
                List<string> warn;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    CrossDrawService.Write(tr, db, plan, "Prueba guitarra", new Dictionary<int, double> { { 1, 0 } }, out warn);
                    tr.Commit();
                }
                var tx5 = Texts(db, l => l == "PERTRAN-GUITARRA");
                Check(sb, ref bad, "ITTRADIBUJAR con la guitarra simple: filas «Cotas de Terreno» y «Distancias a Origen»; sin las parciales", tx5.Contains("Cotas de Terreno") && tx5.Contains("Distancias a Origen") && !tx5.Contains("Distancias Parciales"), string.Join(", ", tx5.Where(t => t.Length > 6 && !char.IsDigit(t[0])).Distinct()));

                // ---- 6. resolver un .GTR de referencia
                string gtr = RefProgram.InstallX86 + @"\Config\es\guitarras\" + RefProgram.CodeLower + ".GTR";
                if (File.Exists(gtr))
                {
                    var g = GuitarFile.Resolve(gtr);
                    Check(sb, ref bad, "Resolver el .GTR de referencia: 7 elementos con las filas de rasante y de terreno", g != null && g.Elements.Count == 7 && g.Elements[0].Type == GuitarElementType.Slopes && g.Elements[0].RowHeight == 6, g == null ? "nulo" : g.Elements.Count + " elementos");
                }
                else sb.AppendLine("OMITIDA  Resolver un .GTR: no hay guitarras de referencia en este equipo");
                bool badSpec = false; try { GuitarFile.Resolve(@"C:\no\existe.ITGTR"); } catch (ArgumentException) { badSpec = true; }
                Check(sb, ref bad, "Una guitarra que no existe: error con mensaje", badSpec, "");
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); bad++; }
            finally
            {
                try { Clear(db); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "guitarra_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
