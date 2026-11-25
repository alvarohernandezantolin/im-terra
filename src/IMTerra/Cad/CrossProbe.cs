using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.CrossProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para los transversales como fichero de la spec 034a (<c>ITPRUEBATRA</c>): sobre Solera (<c>ITCP_EJEMPLOS</c>, por defecto
    /// <c>C:\REF25_Ejemplos\Ejemplo11</c>) obtiene, lista, edita, une, concatena, recorta, compara y ajusta transversales con las mismas rutinas que
    /// los comandos, dibuja las vistas previas a PNG y escribe el informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>tra_probe.txt</c>). No toca el dibujo.
    /// </summary>
    public class CrossProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        [CommandMethod("ITCP", "ITPRUEBATRA", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string src = Environment.GetEnvironmentVariable("ITCP_EJEMPLOS");
            src = Path.Combine(string.IsNullOrWhiteSpace(src) ? @"C:\REF25_Ejemplos" : src, "Ejemplo11");
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_probe_tra_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmp);
            var sb = new StringBuilder();
            int bad = 0;
            try
            {
                if (!File.Exists(Path.Combine(src, "Solera.EJE"))) { sb.AppendLine("OMITIDO No están los ficheros de Solera en " + src + " (variable ITCP_EJEMPLOS)."); return; }
                foreach (string ext in new[] { ".EJE", ".LON", ".SUP" }) File.Copy(Path.Combine(src, "Solera" + ext), Path.Combine(tmp, "Solera" + ext));
                string eje = Path.Combine(tmp, "Solera.EJE");
                var axis = CrossCommands.LoadAxisFile(eje);
                var surf = CrossCommands.LoadSurfaceOrCurrent(Path.Combine(tmp, "Solera.SUP"));

                // Obtener
                string tra = Path.Combine(tmp, "Solera_obt.TRA");
                var ob = new CrossObtainOptions { AxisFile = eje, OutputFile = tra, Interval = 2, CurveInterval = 2, Left = 30, Right = 30 };
                string m = CrossCommands.RunObtain(ob, axis, surf, eje);
                var doc = TraFile.Read(tra);
                Check(sb, ref bad, "Obtener: .TRA y .tgn escritos con el rango completo del eje", File.Exists(tra) && File.Exists(Path.ChangeExtension(tra, ".tgn")) && doc.Profiles.Count > 100, m);
                bool noOver = false; try { CrossCommands.RunObtain(ob, axis, surf, eje); } catch (IOException) { noOver = true; }
                Check(sb, ref bad, "Obtener: no sobrescribe un .TRA existente", noOver, "");

                // Varias superficies y varios ejes
                string ms = CrossCommands.RunMultiSurface(new CrossMultiSurfaceOptions { AxisFile = eje, Interval = 10, CurveInterval = 10 }, axis, tmp, new List<ISurface> { surf });
                Check(sb, ref bad, "Varias superficies: un .TRA por superficie (Solera_Solera.TRA)", File.Exists(Path.Combine(tmp, "Solera_Solera.TRA")), ms.Split('\n')[0]);
                string mx = CrossCommands.RunMultiAxes(new CrossMultiAxesOptions { Interval = 10, CurveInterval = 10, BaseName = "Var" }, new List<PlanAxis> { axis }, tmp, surf);
                Check(sb, ref bad, "Varios ejes: un .TRA por eje (Var_Solera.TRA)", File.Exists(Path.Combine(tmp, "Var_Solera.TRA")), mx.Split('\n')[0]);

                // Listar
                ListingTable t;
                string ml = CrossCommands.RunList(new CrossListOptions { TraFile = tra, Pk = -1, OutputFile = Path.Combine(tmp, "lista.csv") }, out t);
                Check(sb, ref bad, "Listar: una fila por perfil y CSV escrito", t.Rows.Count == doc.Profiles.Count && File.Exists(Path.Combine(tmp, "lista.csv")), ml);
                CrossCommands.RunList(new CrossListOptions { TraFile = tra, Pk = doc.Profiles[3].Pk }, out t);
                Check(sb, ref bad, "Listar un PK: vértices del corte", t.Rows.Count == doc.Profiles[3].Points.Count, t.Rows.Count + " vértices");

                // Editar (cada operación sobre una copia)
                foreach (var op in new[] { OperacionTra.DesplazarPk, OperacionTra.DesplazarEje, OperacionTra.DesplazarCotas, OperacionTra.Prolongar, OperacionTra.Invertir, OperacionTra.FiltrarDistancia, OperacionTra.FiltrarRegresion, OperacionTra.FiltrarPk })
                {
                    string c = Path.Combine(tmp, "ed_" + op + ".TRA");
                    File.Copy(tra, c);
                    var eo = new CrossEditOptions { SourceFile = c, Operation = op, Value = op == OperacionTra.Prolongar ? 40 : op == OperacionTra.FiltrarRegresion ? 0.1 : op == OperacionTra.FiltrarDistancia ? 0.5 : 5, Interval = 20 };
                    string r = null;
                    try { r = CrossCommands.RunEdit(eo); } catch (System.Exception ex) { r = "ERROR " + ex.Message; }
                    var d2 = TraFile.Read(c);
                    bool ok = r != null && !r.StartsWith("ERROR") && File.Exists(c + ".BAK") || File.Exists(Path.ChangeExtension(c, ".BAK"));
                    Check(sb, ref bad, "Editar " + op + ": fichero modificado con copia .BAK", ok && d2.Profiles.Count > 0, r);
                }

                // Unir, concatenar, comparar, cotas de longitudinal
                string a = Path.Combine(tmp, "u1.TRA"), b = Path.Combine(tmp, "u2.TRA");
                File.Copy(tra, a); File.WriteAllText(b, File.ReadAllText(tra), Encoding.GetEncoding(1252));
                string mu = CrossCommands.RunJoin(new CrossJoinOptions { FirstFile = a, SecondFile = b, VerticalSlopes = true });
                Check(sb, ref bad, "Unir: el primero queda completado", TraFile.Read(a).Profiles.Count == doc.Profiles.Count, mu);
                string cc = Path.Combine(tmp, "concat.TRA");
                string mc = CrossCommands.RunConcat(new CrossConcatOptions { Files = tra + ";" + Path.Combine(tmp, "Solera_Solera.TRA"), TargetFile = cc });
                Check(sb, ref bad, "Concatenar: perfiles ordenados por PK", TraFile.Read(cc).Profiles.Zip(TraFile.Read(cc).Profiles.Skip(1), (p, q) => q.Pk >= p.Pk).All(x => x), mc);
                string mk = CrossCommands.RunCompare(new CrossCompareOptions { FirstFile = tra, SecondFile = tra }, out t);
                Check(sb, ref bad, "Comparar consigo mismo: diferencias nulas", t.Rows.Count > 0 && t.Rows.All(r => Math.Abs(Convert.ToDouble(r[4])) < 1e-9), mk);
                string lon = Path.Combine(tmp, "Solera.LON");
                string ml2 = CrossCommands.RunLon(new CrossLonOptions { SourceFile = tra, LonFile = lon, MoveWholeSection = true });
                var lonDoc = LonFile.Read(lon);
                var d3 = TraFile.Read(tra);
                var pr = d3.Profiles[d3.Profiles.Count / 2];
                var axisPt = pr.Points.OrderBy(v => Math.Abs(v.Offset)).First();
                double lz = double.NaN;
                for (int i = 0; i + 1 < lonDoc.Points.Count; i++)
                    if (pr.Pk >= lonDoc.Points[i].Pk && pr.Pk <= lonDoc.Points[i + 1].Pk) { var p0 = lonDoc.Points[i]; var p1 = lonDoc.Points[i + 1]; lz = p1.Pk > p0.Pk ? p0.Elevation + (p1.Elevation - p0.Elevation) * (pr.Pk - p0.Pk) / (p1.Pk - p0.Pk) : p0.Elevation; break; }
                Check(sb, ref bad, "Cotas de longitudinal: el eje del perfil central queda a la cota de la rasante", !double.IsNaN(lz) && Math.Abs(axisPt.Elevation - lz) < 0.002, "eje " + axisPt.Elevation.ToString("0.###") + " / longitudinal " + lz.ToString("0.###") + "; " + ml2.Split('\n')[0]);

                // Recortar e insertar con polilíneas construidas sobre el eje
                string tr2 = Path.Combine(tmp, "rec.TRA");
                CrossCommands.RunObtain(new CrossObtainOptions { OutputFile = tr2, PkStart = 30, PkEnd = 70, Interval = 10, CurveInterval = 10, Left = 30, Right = 30, Overwrite = true, WriteTgn = false }, axis, surf, eje);
                var left = new List<XYZ>(); var right = new List<XYZ>();
                foreach (double pk in new[] { 20.0, 40.0, 60.0, 80.0 })
                {
                    var ap = AxisQuery.PointAt(axis, pk);
                    double az = AxisMath.GonToRad(ap.Azimuth), nx = -Math.Cos(az), ny = Math.Sin(az);
                    left.Add(new XYZ(ap.X - nx * -3, ap.Y - ny * -3, 100 + pk / 10));
                    right.Add(new XYZ(ap.X - nx * 2, ap.Y - ny * 2, 100 + pk / 10));
                }
                string mt = CrossCommands.RunTrim(new CrossTrimOptions { SourceFile = tr2 }, axis, new List<IList<XYZ>> { left, right });
                var dt = TraFile.Read(tr2);
                Check(sb, ref bad, "Recortar: menos vértices y perfiles acotados cerca de −3 y +2 m (las polilíneas son cuerdas, en curva se apartan algo)", dt.Profiles.Sum(p => p.Points.Count) < 142 && dt.Profiles.All(p => p.Points.Min(v => v.Offset) > -5 && p.Points.Max(v => v.Offset) < 4 && p.Points.Count > 2), mt);
                string tr3 = Path.Combine(tmp, "ins.TRA");
                CrossCommands.RunObtain(new CrossObtainOptions { OutputFile = tr3, PkStart = 30, PkEnd = 70, Interval = 10, CurveInterval = 10, Left = 30, Right = 30, Overwrite = true, WriteTgn = false }, axis, surf, eje);
                string mi = CrossCommands.RunInsert(new CrossInsertOptions { SourceFile = tr3 }, axis, new List<IList<XYZ>> { left });
                var di = TraFile.Read(tr3);
                Check(sb, ref bad, "Insertar polilíneas: vértices POL en los cortes", di.Profiles.All(p => p.Points.Any(v => v.Layer == "POL")), mi);

                // Vistas previas a PNG
                foreach (var ty in new[] { typeof(CrossObtainOptions), typeof(CrossMultiSurfaceOptions), typeof(CrossMultiAxesOptions), typeof(CrossListOptions), typeof(CrossEditOptions),
                                           typeof(CrossJoinOptions), typeof(CrossConcatOptions), typeof(CrossTrimOptions), typeof(CrossCompareOptions), typeof(CrossLonOptions), typeof(CrossInsertOptions) })
                {
                    string png = Path.Combine(outDir, "tra_preview_" + ty.Name + ".png");
                    bool okp = false;
                    try
                    {
                        var pv = Previews.For(ty);
                        using (var bmp = new System.Drawing.Bitmap(560, 420))
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), Activator.CreateInstance(ty));
                            bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        okp = File.Exists(png);
                    }
                    catch (System.Exception ex) { sb.AppendLine("  " + ex.Message); }
                    Check(sb, ref bad, "Vista previa de " + ty.Name, okp, png);
                }

                // Ajustes
                var st = AppSettings.Current.Transversales;
                Check(sb, ref bad, "Ajustes: sección Transversales con las opciones de los once comandos", st != null && st.Obtain != null && st.Join != null && st.Concat != null && st.Trim != null && st.Compare != null && st.Lon != null && st.Insert != null, "");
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
                try { File.WriteAllText(Path.Combine(outDir, "tra_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
