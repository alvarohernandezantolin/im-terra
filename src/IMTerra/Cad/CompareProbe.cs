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

[assembly: CommandClass(typeof(IMTerra.Cad.CompareProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la comparación de superficies de la spec 042 (<c>ITPRUEBACOMPARAR</c>): con el eje y los dos terrenos de Ejemplo03 (<c>ITCP_PRUEBAS25\comparar_042</c>)
    /// ejerce las rutinas de <c>ITSUPCONJUNTO</c> e <c>ITCOMPARAR</c>: conjunto guardado en el dibujo y releído, transversales con dos y tres superficies (capas, colores, rellenos,
    /// ficheros .TRA, tabla y CSV), longitudinal con sus .LON, perfil rápido de dos puntos, errores y vista previa (PNG). El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>compare_probe.txt</c>).
    /// </summary>
    public class CompareProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Cuenta por capa las polilíneas, los textos y los rellenos del espacio modelo.</summary>
        static Dictionary<string, int> Count(out int hatches)
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int h = 0;
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                foreach (ObjectId id in ms)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null) continue;
                    if (e is Hatch) h++;
                    int n; d.TryGetValue(e.Layer, out n); d[e.Layer] = n + 1;
                }
                tr.Commit();
            }
            hatches = h;
            return d;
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

        static CompareCadOptions Opts(string tmp, QueComparar draw)
        {
            return new CompareCadOptions { Draw = draw, Interval = 20, CurveInterval = 20, WriteFiles = true, OutputFolder = tmp, CsvFile = Path.Combine(tmp, "areas.csv") };
        }

        [CommandMethod("ITCP", "ITPRUEBACOMPARAR", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "comparar_042");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_cmp_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            int bad = 0;
            try
            {
                string[] need = { "Eje1.EJE", "topograficoInicial.SUP", "topograficoFinal.SUP" };
                if (src == null || need.Any(f => !File.Exists(Path.Combine(src, f)))) { sb.AppendLine("OMITIDO No están los ficheros de Ejemplo03 en ITCP_PRUEBAS25\\comparar_042."); return; }
                Directory.CreateDirectory(tmp);
                foreach (string f in need) File.Copy(Path.Combine(src, f), Path.Combine(tmp, f));
                string eje = Path.Combine(tmp, "Eje1.EJE"), ini = Path.Combine(tmp, "topograficoInicial.SUP"), fin = Path.Combine(tmp, "topograficoFinal.SUP");
                var axis = AxisEje.Read(eje); axis.Name = "Eje1";
                EraseAll();

                // 1. Conjunto: guardar en el dibujo y releer
                var set = new SurfaceSet();
                set.Add(new WorkSurface { Name = "Inicial", Path = ini, Function = SurfaceFunction.Original, Color = 3 });
                set.Add(new WorkSurface { Name = "Final", Path = fin, Function = SurfaceFunction.Current, Color = 13 });
                CompareCommands.SaveSet(set);
                var back = CompareCommands.LoadSet();
                Check(sb, ref bad, "El conjunto se guarda en el dibujo y se lee igual", back.Items.Count == 2 && back.Items[0].Name == "Inicial" && back.Items[1].Color == 13 && back.Items[1].Function == SurfaceFunction.Current && back.Items[0].Path == ini, back.Items.Count + " superficies");

                // 2. Transversales con dos superficies
                ListingTable table;
                string msg = CompareCommands.Run(Opts(tmp, QueComparar.Transversales), axis, eje, new XYZ(0, 0, 0), out table);
                int hatch; var cnt = Count(out hatch);
                Check(sb, ref bad, "Dos superficies: perfiles dibujados", msg.Contains("perfiles") && msg.Contains("matriz"), msg.Replace("\n", " | "));
                Check(sb, ref bad, "Una capa por superficie con sus polilíneas", cnt.ContainsKey("Inicial") && cnt.ContainsKey("Final") && cnt["Inicial"] > 10 && cnt["Final"] > 10, string.Join(", ", cnt.Select(k => k.Key + "=" + k.Value).Take(8)));
                Check(sb, ref bad, "Rellenos sólidos de desmonte y terraplén", hatch > 10, hatch + " rellenos");
                Check(sb, ref bad, "Dos ficheros .TRA con el nombre del fichero de cada superficie", File.Exists(Path.Combine(tmp, "topograficoInicial_Eje1.TRA")) && File.Exists(Path.Combine(tmp, "topograficoFinal_Eje1.TRA")), string.Join(", ", Directory.GetFiles(tmp, "*.TRA").Select(Path.GetFileName)));
                Check(sb, ref bad, "Tabla de áreas y volúmenes con filas", table != null && table.Rows.Count > 10, table == null ? "sin tabla" : table.Rows.Count + " filas");
                Check(sb, ref bad, "CSV de áreas y volúmenes escrito", File.Exists(Path.Combine(tmp, "areas.csv")) && new FileInfo(Path.Combine(tmp, "areas.csv")).Length > 200, "");
                int lcol;
                using (var tr = CadUtil.Doc.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(CadUtil.Doc.Database.LayerTableId, OpenMode.ForRead);
                    lcol = lt.Has("Final") ? ((LayerTableRecord)tr.GetObject(lt["Final"], OpenMode.ForRead)).Color.ColorIndex : -1;
                    tr.Commit();
                }
                Check(sb, ref bad, "La capa de cada superficie lleva su color", lcol == 13, lcol.ToString(Inv));
                bool refErr = false, emptyErr = false;
                var bo = Opts(tmp, QueComparar.Transversales); bo.Reference = "NoExiste";
                try { CompareCommands.Run(bo, axis, eje, new XYZ(0, 0, 0), out table); } catch (InvalidOperationException ex) { refErr = ex.Message.Contains("referencia"); }
                var emptySet = new SurfaceSet(); CompareCommands.SaveSet(emptySet);
                try { CompareCommands.Run(Opts(tmp, QueComparar.Transversales), axis, eje, new XYZ(0, 0, 0), out table); } catch (InvalidOperationException ex) { emptyErr = ex.Message.Contains("ITSUPCONJUNTO"); }
                Check(sb, ref bad, "Errores: referencia desconocida y conjunto vacío", refErr && emptyErr, "");
                EraseAll();
                foreach (string f in Directory.GetFiles(tmp, "*.TRA")) File.Delete(f);

                // 3. Tres superficies
                set.Add(new WorkSurface { Name = "Proyecto", Path = ini, Function = SurfaceFunction.Project, Color = 5 });
                CompareCommands.SaveSet(set);
                msg = CompareCommands.Run(Opts(tmp, QueComparar.Transversales), axis, eje, new XYZ(0, 0, 0), out table);
                cnt = Count(out hatch);
                Check(sb, ref bad, "Tres superficies: tres capas, tres .TRA y la tabla con dos comparaciones", cnt.ContainsKey("Proyecto") && Directory.GetFiles(tmp, "*.TRA").Length == 3 && table != null && msg.Contains("«Proyecto» frente a «Inicial»") && msg.Contains("«Final» frente a «Inicial»"), msg.Replace("\n", " | "));
                EraseAll();

                // 4. Longitudinal
                var lo = Opts(tmp, QueComparar.Longitudinal);
                msg = CompareCommands.Run(lo, axis, eje, new XYZ(0, 0, 0), out table);
                cnt = Count(out hatch);
                int lons = Directory.GetFiles(tmp, "*.LON").Length;
                Check(sb, ref bad, "Longitudinal con tres superficies, rellenos y tres .LON", msg.Contains("Perfil longitudinal de 3 superficies") && hatch > 0 && lons == 3 && cnt.Keys.Any(k => k.StartsWith("COMPARAR-LONG", StringComparison.OrdinalIgnoreCase)), msg.Replace("\n", " | ") + " ; " + hatch + " rellenos, " + lons + " .LON");
                Check(sb, ref bad, "El longitudinal usa las capas de las superficies", cnt.ContainsKey("Inicial") && cnt["Inicial"] >= 1 && cnt["Final"] >= 1, "");
                EraseAll();

                // 5. Perfil rápido de dos puntos, transversales y longitudinal juntos
                var a = AxisQuery.PointAt(axis, axis.StartPk + 20); var b = AxisQuery.PointAt(axis, axis.StartPk + 120);
                var line = CompareLine.FromPoints(a.X, a.Y, b.X, b.Y);
                var qo = Opts(tmp, QueComparar.Ambos); qo.Line = LineaCorte.DosPuntos; qo.CsvFile = "";
                msg = CompareCommands.Run(qo, line, "", new XYZ(0, 0, 0), out table);
                cnt = Count(out hatch);
                Check(sb, ref bad, "Perfil rápido de dos puntos: transversales y longitudinal", msg.Contains("matriz") && msg.Contains("Perfil longitudinal") && cnt["Inicial"] > 3, msg.Replace("\n", " | "));
                EraseAll();

                // 6. Vista previa y tabla de comandos
                bool okp = true;
                string png = Path.Combine(outDir, "compare_preview_CompareCadOptions.png");
                try
                {
                    var pv = Previews.For(typeof(CompareCadOptions));
                    if (pv == null) okp = false;
                    else using (var bmp = new System.Drawing.Bitmap(560, 420))
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), new CompareCadOptions());
                        bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    okp &= File.Exists(png);
                }
                catch (System.Exception ex) { okp = false; sb.AppendLine("  " + ex.Message); }
                Check(sb, ref bad, "Vista previa de las opciones de comparación", okp, png);
                var cmds = CommandTable.Panels.SelectMany(p => p.Buttons).Select(x => x.Cmd).ToList();
                Check(sb, ref bad, "Los dos comandos están en la tabla del menú", cmds.Contains("ITSUPCONJUNTO") && cmds.Contains("ITCOMPARAR"), "");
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
                try { File.WriteAllText(Path.Combine(outDir, "compare_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
