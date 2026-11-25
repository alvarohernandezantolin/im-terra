using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Serialization;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.ProfileEditorProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para el editor de transversales de la spec 037b (<c>ITPRUEBAREVISAR</c>): sobre <c>Solera.TRA</c> (<c>ITCP_EJEMPLOS</c>, por defecto
    /// <c>C:\REF25_Ejemplos\Ejemplo11</c>) comprueba sin abrir la ventana las operaciones del modelo, el guardado frente al editor de el programa de referencia, el dibujo del visor a
    /// una imagen (10 000 vértices en menos de 100 ms), la sección <c>RevisorPerfiles</c> de la configuración y las vistas previas, y escribe el informe en
    /// <c>ITCP_PRUEBA_SALIDA</c> (<c>revisar_probe.txt</c>). Con la variable <c>ITCP_REVISAR_VENTANA=1</c> abre al final la ventana del editor sobre una copia
    /// del fichero para el recorrido manual.
    /// </summary>
    public class ProfileEditorProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        [CommandMethod("ITCP", "ITPRUEBAREVISAR", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string src = Environment.GetEnvironmentVariable("ITCP_EJEMPLOS");
            src = Path.Combine(string.IsNullOrWhiteSpace(src) ? @"C:\REF25_Ejemplos" : src, "Ejemplo11");
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string oracleDir = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "transversales_037");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_rev_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            int bad = 0;
            string openWindow = null;
            try
            {
                string tra = Path.Combine(src, "Solera.TRA");
                if (!File.Exists(tra)) { sb.AppendLine("OMITIDO No está Solera.TRA en " + src + " (variable ITCP_EJEMPLOS)."); return; }
                Directory.CreateDirectory(tmp);
                string copy = Path.Combine(tmp, "Solera.TRA");
                File.Copy(tra, copy);
                var doc = TraFile.Read(copy);

                // Guardar sin editar deja el fichero idéntico
                var m = new ProfileEditModel(doc);
                m.Save(copy, true);
                Check(sb, ref bad, "Guardar sin editar: el fichero queda idéntico y con copia .BAK", File.ReadAllBytes(copy).SequenceEqual(File.ReadAllBytes(tra)) && File.Exists(Path.ChangeExtension(copy, ".BAK")), "");

                // Operaciones del modelo
                var first = doc.Profiles[0];
                Check(sb, ref bad, "Navegación: " + m.ProfileCount + " cortes, del PK " + m.Pks.First().ToString("0.###") + " al " + m.Pks.Last().ToString("0.###"), m.ProfileCount == doc.Profiles.Count && m.Last() && m.First(), "");
                Check(sb, ref bad, "Mover un vértice y deshacer lo devuelve", m.GoToPk(10) && m.MoveVertex(1, m.Current.Points[1].Offset, 1234.2).Ok && m.Undo().Ok && !m.Modified, "");
                m.GoToPk(10);
                Check(sb, ref bad, "Insertar, eliminar uno, un rango y una ventana", m.InsertVertex(0.5, 1234.0).Ok && m.DeleteVertex(0).Ok && m.DeleteRange(0, 2).Ok && m.DeleteInWindow(-10, 10, 1000, 1300).Ok, "");
                Check(sb, ref bad, "El vértice del eje se conserva", m.Current.Points.Any(p => Math.Abs(p.Offset) < 0.001), "");
                var pl = new List<TraPoint> { new TraPoint { Offset = -3, Elevation = 1234 }, new TraPoint { Offset = 3, Elevation = 1233 } };
                Check(sb, ref bad, "Dibujar un corte nuevo y fusionar puntos", m.ReplaceProfile(12.5, pl).Ok && m.Pk == 12.5 && m.Current.Points.Any(p => Math.Abs(p.Offset) < 0.001) && m.MergePoints(new List<TraPoint> { new TraPoint { Offset = 1, Elevation = 1233.2 } }, false).Ok, "el corte dibujado recibe un vértice de eje y la fusión añade el punto");
                Check(sb, ref bad, "Eliminar el corte y deshacerlo todo devuelve el original", m.DeleteProfile().Ok, "");
                while (m.CanUndo) m.Undo();
                string back = Path.Combine(tmp, "vuelta.TRA"); m.Save(back, false);
                Check(sb, ref bad, "Deshacer todo y guardar deja el fichero original", File.ReadAllBytes(back).SequenceEqual(File.ReadAllBytes(tra)), "");

                // Frente al editor de el programa de referencia
                string oa = oracleDir == null ? null : Path.Combine(oracleDir, "editor_a.TRA");
                if (oa != null && File.Exists(oa))
                {
                    var m2 = new ProfileEditModel(doc);
                    m2.GoToPk(10); m2.MoveVertex(1, -3.660, 1234.200);
                    string ed = Path.Combine(tmp, "editado.TRA"); m2.Save(ed, false);
                    var a = TraFile.Read(ed); var b = TraFile.Read(oa);
                    bool same = a.Profiles.Count == b.Profiles.Count;
                    for (int i = 0; same && i < a.Profiles.Count; i++)
                        for (int k = 0; same && k < a.Profiles[i].Points.Count; k++)
                            same = Math.Abs(a.Profiles[i].Points[k].Offset - b.Profiles[i].Points[k].Offset) < 6e-4 && Math.Abs(a.Profiles[i].Points[k].Elevation - b.Profiles[i].Points[k].Elevation) < 6e-4;
                    Check(sb, ref bad, "Una edición guardada coincide con el .TRA que guardó el editor de el programa de referencia", same, "");
                }
                else sb.AppendLine("OMITIDO Comparación con el editor de el programa de referencia: falta ITCP_PRUEBAS25\\transversales_037\\editor_a.TRA");

                // Dibujo del visor a una imagen: 10 000 vértices
                var big = new TraDocument(); var bp = new TraProfile { Pk = 0 };
                for (int i = 0; i < 10000; i++) bp.Points.Add(new TraPoint { Offset = -50 + i * 0.01, Elevation = 100 + Math.Sin(i * 0.05) * 2, Layer = "REF" });
                big.Profiles.Add(bp);
                var cv = new ProfileCanvas { Model = new ProfileEditModel(big), Title = "Grande" };
                cv.View.Resize(1000, 600);
                cv.ZoomExtents();
                using (var bmp = new System.Drawing.Bitmap(1000, 600))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    cv.Render(g); // calentamiento
                    var sw = Stopwatch.StartNew();
                    cv.Render(g);
                    sw.Stop();
                    Check(sb, ref bad, "Visor: un corte de 10 000 vértices se dibuja en ≤ 100 ms (RNF-2)", sw.ElapsedMilliseconds <= 100, sw.ElapsedMilliseconds + " ms");
                }

                // El visor con vecinos, a PNG
                var model = new ProfileEditModel(doc); model.GoToPk(60);
                var cv2 = new ProfileCanvas { Model = model, Title = "Solera", BackCuts = 3, NextCuts = 3, Settings = new ProfileEditorSettings() };
                cv2.View.Resize(900, 520); cv2.ZoomExtents();
                string png = Path.Combine(outDir, "revisar_visor.png"); bool anyCyan = false;
                using (var bmp = new System.Drawing.Bitmap(900, 520))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    cv2.Render(g);
                    for (int y = 0; y < 520 && !anyCyan; y += 3) for (int x = 0; x < 900 && !anyCyan; x += 3) { var c = bmp.GetPixel(x, y); if (c.R < 80 && c.G > 200 && c.B > 200) anyCyan = true; }
                    bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                }
                Check(sb, ref bad, "Visor: corte actual en cian con tres cortes a cada lado", anyCyan && File.Exists(png), png);

                // Configuración
                var settings = AppSettings.Current;
                var oldSection = settings.RevisorPerfiles;
                settings.RevisorPerfiles = new ProfileEditorSettings { AutoZoom = false, PreviousCuts = 2, NextCuts = 1, MarkScale = 1.5, CursorColor = "FF0000", SingleDrawing = true };
                var ser = new XmlSerializer(typeof(AppSettings));
                string xml;
                using (var sw = new StringWriter()) { ser.Serialize(sw, settings); xml = sw.ToString(); }
                AppSettings back2;
                using (var sr = new StringReader(xml)) back2 = (AppSettings)ser.Deserialize(sr);
                var rp = back2.RevisorPerfiles;
                Check(sb, ref bad, "Ajustes: la sección RevisorPerfiles se guarda y se lee", rp != null && !rp.AutoZoom && rp.PreviousCuts == 2 && rp.NextCuts == 1 && rp.MarkScale == 1.5 && rp.CursorColor == "FF0000" && rp.SingleDrawing, "");
                string old = System.Text.RegularExpressions.Regex.Replace(xml, "<RevisorPerfiles>.*?</RevisorPerfiles>", "", System.Text.RegularExpressions.RegexOptions.Singleline);
                AppSettings legacy;
                using (var sr = new StringReader(old)) legacy = (AppSettings)ser.Deserialize(sr);
                Check(sb, ref bad, "Ajustes: un config.xml sin la sección se lee con los valores por defecto", !old.Contains("RevisorPerfiles") && legacy.RevisorPerfiles != null && legacy.RevisorPerfiles.AutoZoom && legacy.RevisorPerfiles.PreviousCuts == 0, "");
                Check(sb, ref bad, "Ajustes: colores RRGGBB", ProfileEditorSettings.ToColor("FF8000", System.Drawing.Color.Black).ToArgb() == System.Drawing.Color.FromArgb(255, 128, 0).ToArgb()
                    && ProfileEditorSettings.ToColor("zz", System.Drawing.Color.Blue).ToArgb() == System.Drawing.Color.Blue.ToArgb() && ProfileEditorSettings.ToColor("#00FF00", System.Drawing.Color.Black).G == 255, "");
                settings.RevisorPerfiles = oldSection;

                // Vistas previas
                foreach (var ty in new[] { typeof(ProfileEditorSettings), typeof(CrossReviewOptions) })
                {
                    string p = Path.Combine(outDir, "revisar_preview_" + ty.Name + ".png"); bool okp = false;
                    try
                    {
                        var pv = Previews.For(ty);
                        object opt = Activator.CreateInstance(ty);
                        if (opt is ProfileEditorSettings) { ((ProfileEditorSettings)opt).PreviousCuts = 2; ((ProfileEditorSettings)opt).NextCuts = 2; }
                        using (var bmp = new System.Drawing.Bitmap(560, 420))
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), opt);
                            bmp.Save(p, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        okp = File.Exists(p);
                    }
                    catch (System.Exception ex) { sb.AppendLine("  " + ex.Message); }
                    Check(sb, ref bad, "Vista previa de " + ty.Name, okp, p);
                }
                Check(sb, ref bad, "Ajustes: la sección Transversales incluye ITTRAREVISAR", AppSettings.Current.Transversales != null && AppSettings.Current.Transversales.Review != null, "");

                if (Environment.GetEnvironmentVariable("ITCP_REVISAR_VENTANA") == "1")
                {
                    openWindow = Path.Combine(tmp, "Manual.TRA");
                    File.Copy(tra, openWindow);
                    sb.AppendLine("INFO   Se abre la ventana del editor sobre " + openWindow + " para el recorrido manual.");
                }
            }
            catch (System.Exception ex)
            {
                sb.AppendLine("FALLO excepción: " + ex);
                bad++;
            }
            finally
            {
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "revisar_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                IMTerra.Cad.CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
            if (openWindow != null)
            {
                try { ProfileEditorForm.Run(openWindow); }
                catch (System.Exception ex) { IMTerra.Cad.CadUtil.Msg("** " + ex.Message); }
            }
            try { Directory.Delete(tmp, true); } catch { }
        }
    }
}
