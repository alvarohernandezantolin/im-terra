using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.JunctionProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para las intersecciones de la spec 032d1 (<c>ITPRUEBAENLACE</c>): con dos viales rectos de prueba (segmentos <c>.ITSEG</c> con eje y rasante) crea el enlace con las
    /// mismas rutinas que <c>ITENLACECREAR</c> (recta–curva–recta, clotoide–curva–clotoide y designado), comprueba el segmento y sus datos, crea la rasante (<c>ITENLACERASANTE</c>), dibuja la
    /// alineación, comprueba la referencia de Ejemplo14 si está y dibuja los cuadros y las vistas previas a PNG. El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>enlace_probe.txt</c>).
    /// </summary>
    public class JunctionProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        /// <summary>Escribe un vial de prueba (eje recto, rasante lineal) como segmento .ITSEG y devuelve su ruta.</summary>
        static string WriteRoad(string dir, string name, double x0, double y0, double x1, double y1, double z0, double z1)
        {
            Directory.CreateDirectory(dir);
            var axis = AxisBuilder.FromVertices(new[] { x0, x1 }, new[] { y0, y1 }, null, 0, false);
            axis.Name = name;
            string eje = Path.Combine(dir, name + ".EJE"), ras = Path.Combine(dir, name + ".RAS");
            AxisEje.Write(axis, eje, true);
            var g = new GradeLine { Name = name };
            g.Vertices.Add(new GradeVertex(0, z0)); g.Vertices.Add(new GradeVertex(axis.EndPk, z1));
            RasFile.Write(GradeRas.ToDocument(g), ras, true);
            var files = new Dictionary<SegmentComponentKind, string> { { SegmentComponentKind.Eje, eje }, { SegmentComponentKind.Rasante, ras } };
            string itseg = Path.Combine(dir, name + ".ITSEG");
            SegmentText.Write(itseg, SegmentFiles.FromFiles(name, dir, files));
            return itseg;
        }

        [CommandMethod("ITCP", "ITPRUEBAENLACE", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_enl_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            var inv = CultureInfo.InvariantCulture;
            try
            {
                Directory.CreateDirectory(tmp);
                string mainSeg = WriteRoad(Path.Combine(tmp, "viales"), "Eje1", 0, 0, 0, 1000, 100, 110);
                string secSeg = WriteRoad(Path.Combine(tmp, "viales"), "Eje2", 400, 300, 0, 300, 105, 105);
                var o = new JunctionCreateOptions { MainSegment = mainSeg, SecondarySegment = secSeg, MainPk = 250, MainOffset = -5, SecondaryPk = 100, SecondaryOffset = -5, Side = LadoEnlace.Izquierda, Type = TipoEnlace.RectaCurvaRecta, Radius = 20, OutputFolder = Path.Combine(tmp, "bocinas") };
                JunctionGeometry geo; string seg;
                string m1 = JunctionCommands.RunCreate(o, out geo, out seg);
                Check(sb, ref bad, "ITENLACECREAR (recta–curva–recta): segmento Eje1-Eje2-Final-Izquierda en su subcarpeta con eje, .ITSEG y .ITENL", Path.GetFileName(seg) == "Eje1-Eje2-Final-Izquierda.ITSEG" && File.Exists(seg) && File.Exists(Path.ChangeExtension(seg, ".EJE")) && File.Exists(JunctionFile.Path(seg)), m1.Split('\n')[0]);
                double expected = geo.T1 + geo.T2 - 2 * geo.Tangent + 20 * Math.Abs(AxisMath.GonToRad(geo.DeltaGon));
                Check(sb, ref bad, "Eje: tres elementos, longitud analítica y giro de 100 gon a derechas", geo.Axis.Elements.Count == 3 && Math.Abs(geo.Axis.Length - expected) < 1e-6 && Math.Abs(geo.DeltaGon - 100) < 1e-9, geo.Axis.Length.ToString("0.###", inv));
                var segData = SegmentFiles.Load(SegmentText.Read(seg), Path.GetDirectoryName(seg));
                Check(sb, ref bad, "El eje del segmento se vuelve a leer con el mismo largo", segData.Axis != null && Math.Abs(segData.Axis.Length - geo.Axis.Length) < 1e-3, "");
                var jf = JunctionFile.Read(seg);
                Check(sb, ref bad, "Datos de la intersección (.ITENL): vial principal y secundario con rutas relativas, tangencias y lado", jf.LeftSide && jf.MainPk == 250 && jf.MainOffset == -5 && jf.SecondaryPk == 100 && !Path.IsPathRooted(jf.MainSegment), jf.MainSegment);
                bool exists = false;
                try { JunctionCommands.RunCreate(o, out geo, out seg); } catch (IOException) { exists = true; }
                Check(sb, ref bad, "Un segmento existente no se sobrescribe sin pedirlo", exists, "");

                // Rasante del enlace
                GradeLine g;
                string m2 = JunctionCommands.RunGrade(new JunctionGradeOptions { SegmentFile = seg }, out g);
                Check(sb, ref bad, "ITENLACERASANTE: extremos a la cota de cada vial (102,5 y 105), vértice en el cruce con el principal y .RAS incorporado al segmento", Math.Abs(g.Vertices[0].Elevation - 102.5) < 1e-9 && Math.Abs(g.Vertices[g.Vertices.Count - 1].Elevation - 105) < 1e-9 && g.Vertices.Count >= 3 && SegmentText.Read(seg).Find(SegmentComponentKind.Rasante) != null, m2.Split('\n')[0]);
                var back = GradeRas.FromDocument(RasFile.Read(Path.ChangeExtension(seg, ".RAS")));
                Check(sb, ref bad, "El .RAS de la bocina se vuelve a leer igual", back.Vertices.Count == g.Vertices.Count, "");
                bool noJf = false;
                try { JunctionCommands.RunGrade(new JunctionGradeOptions { SegmentFile = mainSeg }, out g); } catch (FileNotFoundException) { noJf = true; }
                Check(sb, ref bad, "Sin datos de intersección el mensaje remite a ITENLACECREAR", noJf, "");

                // Clotoides y designado
                var oc = new JunctionCreateOptions { MainSegment = mainSeg, SecondarySegment = secSeg, MainPk = 250, MainOffset = 5, SecondaryPk = 100, SecondaryOffset = 5, Side = LadoEnlace.Derecha, Type = TipoEnlace.ClotoideCurvaClotoide, Radius = 20, A1 = 10, A2 = 10, OutputFolder = Path.Combine(tmp, "bocinas") };
                JunctionGeometry gc; string segC;
                JunctionCommands.RunCreate(oc, out gc, out segC);
                Check(sb, ref bad, "ITENLACECREAR (clotoide–curva–clotoide): dos clotoides de parámetro 10 y una circular de radio 20", gc.Axis.Elements.Count(e => e.Kind == AxisKind.Clothoid) == 2 && gc.Axis.Elements.Any(e => e.Kind == AxisKind.Arc && Math.Abs(Math.Abs(e.Radius) - 20) < 1e-9) && Path.GetFileName(segC) == "Eje1-Eje2-Final-Derecha.ITSEG", "");
                var od = new JunctionCreateOptions { MainSegment = mainSeg, SecondarySegment = secSeg, MainPk = 250, MainOffset = 5, SecondaryPk = 100, SecondaryOffset = 5, Side = LadoEnlace.Izquierda, Type = TipoEnlace.Designar, DesignatedAxis = Path.ChangeExtension(segC, ".EJE"), OutputFolder = Path.Combine(tmp, "otras"), Overwrite = true };
                JunctionGeometry gd; string segD;
                JunctionCommands.RunCreate(od, out gd, out segD);
                Check(sb, ref bad, "ITENLACECREAR (designar): un eje tangente se acepta y un eje no tangente da el error", Math.Abs(gd.Axis.Length - gc.Axis.Length) < 1e-3, "");
                bool bad1 = false;
                try { od.MainOffset = -5; JunctionCommands.RunCreate(od, out gd, out segD); } catch (ArgumentException) { bad1 = true; }
                Check(sb, ref bad, "Designar con un enganche que no corresponde: error de tangencia", bad1, "");
                bool far = false;
                try { oc.MainPk = 5000; JunctionCommands.RunCreate(oc, out gc, out segC); } catch (ArgumentException ex) { far = ex.Message.Contains("no proyecta"); }
                Check(sb, ref bad, "Tangencia fuera del eje: «El punto de tangencia no proyecta en el eje principal»", far, "");

                // Dibujo de la alineación
                int before = 0;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead)) before++; tr.Commit(); }
                var verts = new List<double[]>();
                for (double s = geo.Axis.StartPk; s < geo.Axis.EndPk + 1e-9; s += 1.0) { var p = AxisQuery.PointAt(geo.Axis, Math.Min(s, geo.Axis.EndPk)); verts.Add(new[] { p.X, p.Y, 0.0 }); }
                var id3 = SegmentCommands.DrawPolyline(db, verts, "ITENLACE-EJE");
                bool drawn;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { drawn = tr.GetObject(id3, OpenMode.ForRead) is Polyline3d; tr.Commit(); }
                Check(sb, ref bad, "Dibujar la alineación: polilínea 3D en la capa ITENLACE-EJE", drawn, "");
                using (CadUtil.Doc.LockDocument()) using (var tr = db.TransactionManager.StartTransaction()) { var e = tr.GetObject(id3, OpenMode.ForWrite) as Entity; if (e != null) e.Erase(); tr.Commit(); }

                // Referencia de Ejemplo14
                string ej = Environment.GetEnvironmentVariable("ITCP_EJEMPLOS");
                ej = Path.Combine(string.IsNullOrWhiteSpace(ej) ? @"C:\REF25_Ejemplos" : ej, "Ejemplo14", "resultado", "Eje1-Eje2-Final-Derecha", "Eje1-Eje2-Final-Derecha.EJE");
                if (File.Exists(ej))
                {
                    var ax = AxisEje.Read(ej);
                    Check(sb, ref bad, "Referencia de Ejemplo14: la bocina derecha es recta–curva–recta de radio 10 y 24,000 m", ax.Elements.Count == 3 && Math.Abs(ax.Elements[1].Radius - 10) < 1e-6 && Math.Abs(ax.EndPk - 24.0) < 1e-3, ax.EndPk.ToString("0.###", inv));
                }
                else sb.AppendLine("OMITIDO Referencia de Ejemplo14: no está C:\\REF25_Ejemplos\\Ejemplo14");

                // Ajustes y vistas previas
                var st = AppSettings.Current.Enlaces;
                var copy = AppSettings.Clone(st);
                Check(sb, ref bad, "Ajustes: la sección Enlaces se copia", st != null && st.Create != null && st.Grade != null && copy.Create.Radius == st.Create.Radius, "");
                foreach (var ty in new[] { typeof(JunctionCreateOptions), typeof(JunctionGradeOptions) })
                    foreach (var tipo in new[] { TipoEnlace.RectaCurvaRecta, TipoEnlace.ClotoideCurvaClotoide })
                    {
                        string png = Path.Combine(outDir, "enlace_preview_" + ty.Name + "_" + tipo + ".png");
                        bool okp = false;
                        try
                        {
                            var pv = Previews.For(ty);
                            object opt = Activator.CreateInstance(ty);
                            if (opt is JunctionCreateOptions) { ((JunctionCreateOptions)opt).Type = tipo; ((JunctionCreateOptions)opt).Radius = 12; }
                            using (var bmp = new System.Drawing.Bitmap(560, 420))
                            using (var gr = System.Drawing.Graphics.FromImage(bmp))
                            {
                                pv(gr, new System.Drawing.Rectangle(0, 0, 560, 420), opt);
                                bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                            }
                            okp = File.Exists(png);
                        }
                        catch (System.Exception ex) { sb.AppendLine("  " + ex.Message); }
                        Check(sb, ref bad, "Vista previa de " + ty.Name + " (" + tipo + ")", okp, png);
                    }
            }
            catch (System.Exception ex)
            {
                sb.AppendLine("FALLO excepción: " + ex);
                bad++;
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "enlace_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
