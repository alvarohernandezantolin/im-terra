using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.EarthworksProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para los movimientos de tierras de la spec 043 (<c>ITPRUEBATIERRAS</c>): con <c>Terreno.SUP</c> y los ficheros generados por el programa de referencia de Ejemplo12
    /// (<c>ITCP_PRUEBAS25\movtierras_043</c>) ejerce las rutinas de <c>ITMOVTIERRAS</c> (por cota de explanada y por cota de terreno, volumen objetivo), <c>ITSUPVACIAR</c>
    /// e <c>ITSUPFUSIONAR</c>: ficheros .SUP escritos, conjunto de superficies, capas del dibujo, cotas frente a <c>Terreno2.SUP</c> y <c>Terreno3.SUP</c> de el programa de referencia, errores
    /// y vista previa (PNG). El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>tierras_probe.txt</c>).
    /// </summary>
    public class EarthworksProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static List<XYZ> Poly(params double[] xy)
        {
            var l = new List<XYZ>();
            for (int i = 0; i < xy.Length; i += 2) l.Add(new XYZ(xy[i], xy[i + 1], 0));
            return l;
        }

        static void EraseAll()
        {
            var db = CadUtil.Doc.Database;
            using (CadUtil.Doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                foreach (ObjectId id in ms) { var e = tr.GetObject(id, OpenMode.ForWrite) as Entity; if (e != null) e.Erase(); }
                tr.Commit();
            }
        }

        /// <summary>Entidades del espacio modelo por capa y tipo.</summary>
        static Dictionary<string, int> Count(string kind)
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null) continue;
                    if (kind == "poly3d" && !(e is Polyline3d)) continue;
                    if (kind == "point" && !(e is DBPoint)) continue;
                    int n; d.TryGetValue(e.Layer, out n); d[e.Layer] = n + 1;
                }
                tr.Commit();
            }
            return d;
        }

        /// <summary>Diferencia máxima de cota entre dos superficies en puntos al azar de una caja.</summary>
        static double MaxDiff(ISurface a, ISurface b, Bounds2 box, out int n)
        {
            var rnd = new Random(43);
            double worst = 0; n = 0;
            for (int k = 0; k < 6000; k++)
            {
                double x = box.MinX + rnd.NextDouble() * box.Width, y = box.MinY + rnd.NextDouble() * box.Height, za, zb;
                if (!a.TryGetZ(x, y, out za) || !b.TryGetZ(x, y, out zb)) continue;
                worst = Math.Max(worst, Math.Abs(za - zb)); n++;
            }
            return worst;
        }

        static double PrismVolume(TriMesh m)
        {
            double v = 0;
            for (int t = 0; t < m.TriangleCount; t++)
            {
                int a = m.V[3 * t], b = m.V[3 * t + 1], c = m.V[3 * t + 2];
                double area = Math.Abs((m.X[b] - m.X[a]) * (m.Y[c] - m.Y[a]) - (m.X[c] - m.X[a]) * (m.Y[b] - m.Y[a])) / 2;
                v += area * (m.Z[a] + m.Z[b] + m.Z[c]) / 3;
            }
            return v;
        }

        [CommandMethod("ITCP", "ITPRUEBATIERRAS", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "movtierras_043");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_tie_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            int bad = 0;
            var db = CadUtil.Doc.Database;
            try
            {
                string[] need = { "Terreno.SUP", "Terreno2.SUP", "Terreno3.SUP" };
                if (src == null || need.Any(f => !File.Exists(Path.Combine(src, f)))) { sb.AppendLine("OMITIDO No están los ficheros de Ejemplo12 en ITCP_PRUEBAS25\\movtierras_043."); return; }
                Directory.CreateDirectory(tmp);
                foreach (string f in need) File.Copy(Path.Combine(src, f), Path.Combine(tmp, f));
                string terr = Path.Combine(tmp, "Terreno.SUP"), t2f = Path.Combine(tmp, "Terreno2.SUP"), t3f = Path.Combine(tmp, "Terreno3.SUP");
                EraseAll();
                CompareCommands.SaveSet(new SurfaceSet());
                var tin = (Tin)SurfaceIO.Load(terr);
                using (CadUtil.Doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction()) { SurfaceManager.Set(tr, db, tin); tr.Commit(); }
                var t2 = (Tin)SurfaceIO.Load(t2f); var t3 = (Tin)SurfaceIO.Load(t3f);
                var box1 = new Bounds2 { MinX = 376100, MinY = 4085450, MaxX = 376450, MaxY = 4085720 };
                var box2 = new Bounds2 { MinX = 376180, MinY = 4085500, MaxX = 376390, MaxY = 4085660 };
                var ex1 = Poly(376182.886901923, 4085647.550867, 376193.286260402, 4085511.75062504, 376370.075343356, 4085520.06492584, 376365.222306914, 4085653.0937342);
                var ex2 = Poly(376214.834698907, 4085627.50622097, 376216.016287606, 4085542.48490007, 376347.566433142, 4085546.02745494, 376342.84008178, 4085632.62324398);

                // 1. Por cota de explanada: Terreno.SUP + Explanada1 a 579,428 frente a Terreno2.SUP de el programa de referencia
                EarthSurfaceResult r1; string f1;
                var o1 = new EarthworksOptions { Mode = TierrasModo.PorCotaDeExplanada, Cota = 579.428, Draw = true };
                string msg1 = EarthworksCommands.Run(o1, ex1, out r1, out f1);
                sb.AppendLine(msg1);
                var new1 = (Tin)SurfaceIO.Load(f1);
                int n1; double d1 = MaxDiff(new1, t2, box1, out n1);
                Check(sb, ref bad, "ITMOVTIERRAS por cota de explanada escribe el .SUP y se relee", File.Exists(f1) && Path.GetFileName(f1) == "Terreno_MT.SUP" && new1.TriangleCount == r1.Mesh.TriangleCount, f1);
                Check(sb, ref bad, "La superficie nueva coincide con Terreno2.SUP de el programa de referencia (≤ 0,05 m)", n1 > 3000 && d1 <= 0.05, n1 + " puntos, diferencia máxima " + d1.ToString("0.0000", Inv) + " m");
                var set = CompareCommands.LoadSet();
                var ws = set.Find("Terreno_MT");
                Check(sb, ref bad, "La superficie nueva se suma al conjunto como «Proyecto»", ws != null && ws.Function == SurfaceFunction.Project && string.Equals(ws.Path, f1, StringComparison.OrdinalIgnoreCase), ws == null ? "no está" : ws.Function.ToString());
                var p3 = Count("poly3d"); var pts = Count("point");
                int e1; p3.TryGetValue("SUP-EXPLANADA", out e1); int c1; p3.TryGetValue("SUP-CONTACTOS", out c1); int i1; pts.TryGetValue("SUP-INFLEXION", out i1);
                Check(sb, ref bad, "Se dibujan la explanada, el contacto y los puntos de inflexión en sus capas", e1 >= 1 && c1 >= 1 && i1 >= 4, "SUP-EXPLANADA " + e1 + ", SUP-CONTACTOS " + c1 + ", SUP-INFLEXION " + i1);
                Check(sb, ref bad, "El resumen da los volúmenes", msg1.Contains("Desmonte") && msg1.Contains("terraplén"), "");

                // 2. Volumen objetivo: 580 → 575 → 579,43 con la tolerancia de el programa de referencia
                EarthSurfaceResult r2; string f2;
                var o2 = new EarthworksOptions { Mode = TierrasModo.PorCotaDeExplanada, Cota = 580, Target = true, SecondCota = 575, Draw = false, AddToSet = false };
                string msg2 = EarthworksCommands.Run(o2, ex1, out r2, out f2);
                var new2 = (Tin)SurfaceIO.Load(f2);
                int n2; double d2 = MaxDiff(new2, t2, box1, out n2);
                Check(sb, ref bad, "El volumen objetivo converge a la cota de el programa de referencia (579,428) y la superficie se parece a Terreno2.SUP", msg2.Contains("Volumen objetivo: cota 579") && d2 <= 0.1, "diferencia máxima " + d2.ToString("0.0000", Inv) + " m; " + msg2.Split('\n')[0]);

                // 2b. Variante «Pie de Desmonte» (solo desmonte) con una explanada que corta el terreno: solo se mueve el desmonte
                EarthSurfaceResult rv; string fv;
                EarthworksCommands.Run(new EarthworksOptions { Mode = TierrasModo.PieDeDesmonte, Cota = 579.428, Draw = false, AddToSet = false }, ex1, out rv, out fv);
                var volv = EarthVolume.Summary(tin, rv.Mesh.ToTin(), rv.Contact, new EarthVolumeOptions());
                EarthSurfaceResult rf2; string ff2;
                EarthworksCommands.Run(new EarthworksOptions { Mode = TierrasModo.CabezaDeTerraplen, Cota = 579.428, Draw = false, AddToSet = false }, ex1, out rf2, out ff2);
                var volf = EarthVolume.Summary(tin, rf2.Mesh.ToTin(), rf2.Contact, new EarthVolumeOptions());
                Check(sb, ref bad, "Pie de Desmonte y Cabeza de Terraplén mueven solo el desmonte o solo el terraplén (volúmenes de el programa de referencia de cada tipo)", Math.Abs(volv.Cut - 88947.6) < 0.005 * 88947.6 && volv.Fill < 1 && Math.Abs(volf.Fill - 88453.7) < 0.005 * 88453.7 && volf.Cut < 1,
                    "solo desmonte " + volv.Cut.ToString("0.0", Inv) + " / " + volv.Fill.ToString("0.0", Inv) + "; solo terraplén " + volf.Cut.ToString("0.0", Inv) + " / " + volf.Fill.ToString("0.0", Inv));

                // 3. Por cota de terreno sobre Terreno2.SUP (superficie del conjunto) con Explanada2 a 575 frente a Terreno3.SUP de el programa de referencia
                var set3 = CompareCommands.LoadSet();
                set3.AddFile(t2f);
                CompareCommands.SaveSet(set3);
                EarthSurfaceResult r3; string f3;
                var o3 = new EarthworksOptions { Mode = TierrasModo.PorCotaDeTerreno, Cota = 575, Source = "Terreno2", Draw = false };
                string msg3 = EarthworksCommands.Run(o3, ex2, out r3, out f3);
                var new3 = (Tin)SurfaceIO.Load(f3);
                int n3; double d3 = MaxDiff(new3, t3, box2, out n3);
                Check(sb, ref bad, "ITMOVTIERRAS por cota de terreno frente a Terreno3.SUP de el programa de referencia (≤ 0,05 m)", n3 > 3000 && d3 <= 0.05 && Path.GetFileName(f3) == "Terreno2_MT.SUP", n3 + " puntos, diferencia máxima " + d3.ToString("0.0000", Inv) + " m");

                // 4. Variante solo terraplén con un terreno que no es todo desmonte: error claro; polilínea no cerrada: error
                string e4 = null;
                try { EarthSurfaceResult rr; string ff; EarthworksCommands.Run(new EarthworksOptions { Mode = TierrasModo.PorCotaDeTerreno, Cota = 560, Source = "Terreno2", Draw = false, AddToSet = false, Method = MetodoCubicacion.Mallas }, Poly(376100, 4085300, 376300, 4085300, 376300, 4085500), out rr, out ff); }
                catch (System.Exception ex) { e4 = ex.Message; }
                Check(sb, ref bad, "Un contacto fuera de la superficie o sin movimiento da un error claro", e4 != null && (e4.Contains("fuera de la superficie") || e4.Contains("Explanada errónea") || e4.Contains("intersectar")), e4);
                string e5 = null;
                using (CadUtil.Doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = CadUtil.ModelSpace(tr, db);
                    var open = CadUtil.AddPolyline(tr, ms, "0", new List<Point2d> { new Point2d(0, 0), new Point2d(10, 0), new Point2d(10, 10) }, false);
                    tr.Commit();
                    using (var tr2 = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        try { EarthworksService.ClosedVertices(tr2, open.ObjectId); } catch (System.Exception ex) { e5 = ex.Message; }
                        tr2.Commit();
                    }
                }
                Check(sb, ref bad, "Una polilínea no cerrada da «La polilínea no es cerrada»", e5 != null && e5.Contains("no es cerrada"), e5);
                string e6 = null;
                try { EarthworksService.ParsePerSide("9=1/1", 4); } catch (System.Exception ex) { e6 = ex.Message; }
                var ps = EarthworksService.ParsePerSide("2=1.5/1;4=0,5/1", 4);
                Check(sb, ref bad, "Los taludes por lado se leen y se comprueba el número de lado", e6 != null && e6.Contains("no existe") && ps[1].Cut == 1.5 && ps[3].Cut == 0.5 && ps[0] == null, e6);

                // 5. Vaciado del interior de Explanada1 en Terreno.SUP y fusión de lo vaciado: devuelve el terreno
                SurfaceEditResult rc; string fc;
                string msgc = EarthworksCommands.RunClip(new SurfaceClipOptions { Zone = VaciarZona.Interior }, ex1, out rc, out fc);
                var holeTin = (Tin)SurfaceIO.Load(fc);
                double zin;
                // un punto de fuera: el primer vértice del terreno a más de 40 m de la polilínea (su cota no cambia)
                int outV = -1;
                for (int v = 0; v < tin.VertexCount && outV < 0; v++)
                {
                    bool far = true;
                    for (int q = 0; q < ex1.Count && far; q++)
                    {
                        var a = ex1[q]; var b = ex1[(q + 1) % ex1.Count];
                        double dx = b.X - a.X, dy = b.Y - a.Y, t = Math.Max(0, Math.Min(1, ((tin.X[v] - a.X) * dx + (tin.Y[v] - a.Y) * dy) / (dx * dx + dy * dy)));
                        if (Math.Sqrt(Math.Pow(tin.X[v] - a.X - t * dx, 2) + Math.Pow(tin.Y[v] - a.Y - t * dy, 2)) < 40) far = false;
                    }
                    if (far) outV = v;
                }
                double zout = 0, zorig = outV >= 0 ? tin.Z[outV] : 0;
                bool hasOut = outV >= 0 && holeTin.TryGetZ(tin.X[outV], tin.Y[outV], out zout);
                Check(sb, ref bad, "ITSUPVACIAR escribe un .SUP sin lo de dentro y sin cambiar lo de fuera", Path.GetFileName(fc) == "Terreno_VAC.SUP" && !holeTin.TryGetZ(376280, 4085580, out zin) && hasOut && Math.Abs(zout - zorig) < 1e-9 && rc.RemovedTriangles > 0, msgc.Split((char)10)[0]);
                SurfaceEditResult rk; string fk;
                string pieceFile = Path.Combine(tmp, "Pieza.SUP");
                var piece = SurfaceClip.Clip(SurfaceMeshCache.Get(tin), ex1, false, null);
                SupWriter.Write(pieceFile, piece.Mesh, new SupWriteOptions { Name = "Pieza", Overwrite = true });
                var set5 = CompareCommands.LoadSet();
                set5.AddFile(pieceFile);
                CompareCommands.SaveSet(set5);
                string msgm = EarthworksCommands.RunMerge(new SurfaceMergeOptions { Base = "Terreno_VAC", Include = "Pieza" }, out rk, out fk);
                var merged = SupFile.ReadMesh(fk).Mesh;
                double v0 = PrismVolume(SurfaceMeshCache.Get(tin)), v1 = PrismVolume(merged);
                Check(sb, ref bad, "ITSUPFUSIONAR con lo vaciado devuelve el volumen del terreno original", Path.GetFileName(fk) == "Terreno_VAC_FUS.SUP" && Math.Abs(v1 - v0) < 1e-6 * v0, "volumen " + v1.ToString("0.0", Inv) + " frente a " + v0.ToString("0.0", Inv));
                string e7 = null;
                try { SurfaceEditResult rq; string fq; EarthworksCommands.RunMerge(new SurfaceMergeOptions { Base = "Terreno_VAC", Include = "" }, out rq, out fq); } catch (System.Exception ex) { e7 = ex.Message; }
                Check(sb, ref bad, "Fusionar sin indicar superficies da un error claro", e7 != null && e7.Contains("Indique las superficies"), e7);

                // 6. Vistas previas y tabla de comandos
                bool okp = true;
                foreach (var t in new[] { typeof(EarthworksOptions), typeof(SurfaceClipOptions), typeof(SurfaceMergeOptions) })
                {
                    string png = Path.Combine(outDir, "tierras_preview_" + t.Name + ".png");
                    try
                    {
                        var pv = Previews.For(t);
                        if (pv == null) { okp = false; continue; }
                        using (var bmp = new System.Drawing.Bitmap(560, 420))
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            object opt = t == typeof(EarthworksOptions) ? (object)new EarthworksOptions { PerSide = "2=1.5/1" } : Activator.CreateInstance(t);
                            pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), opt);
                            bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        okp &= File.Exists(png);
                    }
                    catch (System.Exception ex) { okp = false; sb.AppendLine("  " + ex.Message); }
                }
                Check(sb, ref bad, "Vistas previas de los tres cuadros", okp, outDir);
                var cmds = CommandTable.Panels.SelectMany(p => p.Buttons).Select(x => x.Cmd).ToList();
                Check(sb, ref bad, "Los tres comandos están en la tabla del menú", cmds.Contains("ITMOVTIERRAS") && cmds.Contains("ITSUPVACIAR") && cmds.Contains("ITSUPFUSIONAR"), "");
            }
            catch (System.Exception ex)
            {
                sb.AppendLine("FALLO excepción: " + ex);
                bad++;
            }
            finally
            {
                try { CompareCommands.SaveSet(new SurfaceSet()); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "tierras_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
