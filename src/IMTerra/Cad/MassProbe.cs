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

[assembly: CommandClass(typeof(IMTerra.Cad.MassProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para el diagrama de masas de la spec 044 (<c>ITPRUEBAMASAS</c>): con los <c>.TRA</c> de Ejemplo03 y el <c>.DMS</c> de el programa de referencia
    /// (<c>ITCP_PRUEBAS25\masas_044</c>) ejerce las rutinas de <c>ITMASAS</c> sin pedir clics: cálculo y <c>.DMS</c>, dibujo lineal y acumulado (capas y colores
    /// de el programa de referencia, entidades por capa), vínculo de cada bloque con su nombre (datos extendidos), movimiento D1 → V1, «Aplicar», «Localizar», borrado, lectura del
    /// <c>.DMS</c> de el programa de referencia sin sobrescribirlo, vistas previas (PNG) y el cuadro de movimientos construido. El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>masas_probe.txt</c>).
    /// </summary>
    public class MassProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static void EraseAll()
        {
            var db = CadUtil.Doc.Database;
            using (CadUtil.Doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                foreach (ObjectId id in ms) { var e = tr.GetObject(id, OpenMode.ForWrite) as Entity; if (e != null && !e.IsErased) e.Erase(); }
                tr.Commit();
            }
        }

        /// <summary>Entidades del espacio modelo por capa.</summary>
        static Dictionary<string, int> Count()
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null) continue;
                    int n; d.TryGetValue(e.Layer, out n); d[e.Layer] = n + 1;
                }
                tr.Commit();
            }
            return d;
        }

        static int N(Dictionary<string, int> d, string layer) { int n; return d.TryGetValue(layer, out n) ? n : 0; }

        /// <summary>Nombres de los bloques (datos extendidos MASAS) de las polilíneas del dibujo.</summary>
        static List<string> BlockNames()
        {
            var res = new List<string>();
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Polyline)) continue;
                    string n = MassService.BlockName(tr, id);
                    if (n != null) res.Add(n);
                }
                tr.Commit();
            }
            return res;
        }

        static short LayerColor(string name)
        {
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                short c = lt.Has(name) ? ((LayerTableRecord)tr.GetObject(lt[name], OpenMode.ForRead)).Color.ColorIndex : (short)-1;
                tr.Commit();
                return c;
            }
        }

        [CommandMethod("ITCP", "ITPRUEBAMASAS", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "masas_044");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_mas_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            int bad = 0;
            try
            {
                string[] need = { "topograficoInicial.TRA", "topograficoFinal.TRA", "Ejemplo03.DMS" };
                if (src == null || need.Any(f => !File.Exists(Path.Combine(src, f)))) { sb.AppendLine("OMITIDO No están los ficheros de Ejemplo03 en ITCP_PRUEBAS25\\masas_044."); return; }
                Directory.CreateDirectory(tmp);
                foreach (string f in need) File.Copy(Path.Combine(src, f), Path.Combine(tmp, f));
                EraseAll();
                string dms = Path.Combine(tmp, "Masas.DMS");

                // 1. Cálculo con los factores de el programa de referencia y .DMS
                var o = new MassCadOptions { FirstFile = Path.Combine(tmp, "topograficoInicial.TRA"), SecondFile = Path.Combine(tmp, "topograficoFinal.TRA"), CutFactor = 1.1, FillFactor = 0.9, DmsFile = dms };
                string title;
                var p = MassService.Compute(o, out title);
                var b = p.Model.Blocks;
                Check(sb, ref bad, "Cálculo con los factores de el programa de referencia: bloques T1, D1 y T2", b.Count == 3 && b[0].Name == "T1" && b[1].Name == "D1" && b[2].Name == "T2" && Math.Abs(b[1].Volume - 1174.7) < 0.1 && Math.Abs(b[2].Volume - 11640.5) < 0.1,
                    string.Join(" / ", b.Select(x => x.Name + " " + x.Volume.ToString("0.0", Inv))));
                Check(sb, ref bad, "Se escribe el .DMS de texto", File.Exists(dms) && File.ReadAllText(dms).StartsWith("IMTERRA-DMS 1"), dms);
                sb.AppendLine(MassService.Summary(p));

                // 2. Dibujo lineal en el origen (0, 0): capas, colores y entidades
                sb.AppendLine(MassCommands.DrawAndSave(p, o, 0, 0));
                var c1 = Count();
                Check(sb, ref bad, "Lineal: dos polilíneas (desmonte y terraplén), tres líneas de ejes de volumen", N(c1, "DMASAS_DES") == 1 && N(c1, "DMASAS_TER") == 1 && N(c1, "VOLUMEN-DMASAS") == 3,
                    "DES " + N(c1, "DMASAS_DES") + ", TER " + N(c1, "DMASAS_TER") + ", VOLUMEN " + N(c1, "VOLUMEN-DMASAS"));
                // 21 marcas de P.K. (línea y número) + 3 niveles con línea y marca + 3 rótulos de nivel + 2 rótulos de ejes (sin los duplicados de el programa de referencia)
                Check(sb, ref bad, "Lineal: marcas de P.K. y de volumen en TDMASAS (53 entidades)", N(c1, "TDMASAS") == 21 * 2 + 3 * 2 + 3 + 2, "TDMASAS " + N(c1, "TDMASAS"));
                Check(sb, ref bad, "Capas de el programa de referencia con sus colores (rojo, azul, verde y blanco)", LayerColor("DMASAS_DES") == 1 && LayerColor("DMASAS_TER") == 5 && LayerColor("VOLUMEN-DMASAS") == 3 && LayerColor("TDMASAS") == 7,
                    LayerColor("DMASAS_DES") + "," + LayerColor("DMASAS_TER") + "," + LayerColor("VOLUMEN-DMASAS") + "," + LayerColor("TDMASAS"));
                double ox, oy;
                Check(sb, ref bad, "El vínculo del diagrama recuerda el origen", MassService.LastOrigin(out ox, out oy) && Math.Abs(ox) < 1e-9 && Math.Abs(oy) < 1e-9, "");

                // 3. Acumulado: sustituye al lineal y cada bloque lleva su nombre
                o.Diagram = MasasTipo.Acumulado;
                sb.AppendLine(MassCommands.DrawAndSave(p, o, 0, 0));
                var c2 = Count();
                var names = BlockNames();
                Check(sb, ref bad, "Acumulado: sustituye al lineal (no quedan curvas) y dibuja T1, D1 y T2", N(c2, "DMASAS_DES") == 2 && N(c2, "DMASAS_TER") == 4 && names.OrderBy(x => x).SequenceEqual(new[] { "D1", "T1", "T2" }),
                    "DES " + N(c2, "DMASAS_DES") + ", TER " + N(c2, "DMASAS_TER") + ", polilíneas con nombre: " + string.Join(",", names));

                // 4. Movimiento D1 → V1 (V1 en el P.K. 100, 30 m al lado, 5 000 m³) y «Aplicar»
                p.Model.AddSite(true, "V1", 100, 30, 5000);
                var mv = p.Apply("vertedero", "D1", "V1");
                Check(sb, ref bad, "D1 → V1: 1 174,656 m³, 182,5 m y 154,35 €", Math.Abs(mv.Volume - 1174.656) < 0.01 && Math.Abs(mv.Distance - 182.5) < 1e-9 && Math.Abs(mv.Cost - 154.35) < 0.01, mv.Summary.Replace("\n", " "));
                sb.AppendLine(MassCommands.Apply(p, o, 0, 0));
                var after = BlockNames();
                Check(sb, ref bad, "«Aplicar» redibuja solo los bloques con material (T1 y T2)", after.OrderBy(x => x).SequenceEqual(new[] { "T1", "T2" }), string.Join(",", after));
                Check(sb, ref bad, "«Localizar» encuadra un bloque dibujado y avisa si no lo está", MassService.Locate("T1") && !MassService.Locate("D1"), "");
                MassService.Save(p, o);
                var back = DmsFile.Read(dms);
                Check(sb, ref bad, "El .DMS guardado conserva el vertedero y el movimiento", back.Model.Dumps.Count == 1 && back.Model.Moves.Count == 1 && Math.Abs(back.Model.Moves[0].Cost - 154.35) < 0.01 && Math.Abs(back.Model.Dumps[0].Available - 3825.344) < 0.01, "");

                // 5. Borrar todo y redibujar: vuelve D1
                p.Clear();
                MassCommands.Apply(p, o, 0, 0);
                Check(sb, ref bad, "Tras «Borrar todo» y «Aplicar» vuelven los tres bloques", BlockNames().Count == 3, "");

                // 6. Un .DMS de el programa de referencia se lee y no se sobrescribe
                string refData = Path.Combine(tmp, "Ejemplo03.DMS");
                long before = new FileInfo(refData).Length;
                var o2 = new MassCadOptions { OpenExisting = true, DmsFile = refData, CutFactor = 1.1, FillFactor = 0.9 };
                var pt = MassService.Compute(o2, out title);
                string saved = MassService.Save(pt, o2);
                Check(sb, ref bad, "Del .DMS de el programa de referencia se leen los bloques y los vertederos V1 y V2", pt.FromRefFile && pt.Model.Blocks.Count == 3 && pt.Model.Dumps.Count == 2, pt.Model.Blocks.Count + " bloques, " + pt.Model.Dumps.Count + " vertederos");
                Check(sb, ref bad, "Se escribe al lado con «_IMTerra» y el de el programa de referencia queda intacto", saved != null && saved.EndsWith("Ejemplo03_IMTerra.DMS") && File.Exists(saved) && new FileInfo(refData).Length == before, saved ?? "");
                var mt = pt.Apply("vertedero", "D1", "V1");
                Check(sb, ref bad, "Con lo leído de el programa de referencia, D1 → V1 da 182,5 m y 154,35 €", Math.Abs(mt.Distance - 182.5) < 1e-9 && Math.Abs(mt.Cost - 154.35) < 0.01, "");

                // 7. Borrar el diagrama
                int erased = MassService.EraseLast();
                var c3 = Count();
                Check(sb, ref bad, "Borrar el diagrama quita todo lo dibujado", erased > 0 && N(c3, "DMASAS_DES") + N(c3, "DMASAS_TER") + N(c3, "TDMASAS") + N(c3, "VOLUMEN-DMASAS") == 0, erased + " entidades");

                // 8. Error claro sin ficheros
                string err = null;
                try { MassService.Compute(new MassCadOptions(), out title); } catch (System.Exception ex) { err = ex.Message; }
                Check(sb, ref bad, "Sin ficheros: error claro", err != null && err.Contains("Indique"), err ?? "");

                // 9. Vista previa de los dos tipos y el cuadro de movimientos construido
                bool okp = true;
                foreach (var tipo in new[] { MasasTipo.Lineal, MasasTipo.Acumulado })
                {
                    try
                    {
                        var pv = Previews.For(typeof(MassCadOptions));
                        string png = Path.Combine(outDir, "masas_vista_" + tipo + ".png");
                        using (var bmp = new System.Drawing.Bitmap(560, 420))
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), new MassCadOptions { Diagram = tipo, DmsFile = dms });
                            bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        okp &= File.Exists(png);
                    }
                    catch (System.Exception ex) { okp = false; sb.AppendLine("  " + ex.Message); }
                }
                Check(sb, ref bad, "Vistas previas de los dos tipos de diagrama", okp, outDir);
                bool okf = true;
                try { using (var f = new MassForm(MassProject.Create(p.Stretches, p.Options, p.PkMin, p.PkMax), new MassFormState(), false, "prueba")) okf = f.Controls.Count > 0; }
                catch (System.Exception ex) { okf = false; sb.AppendLine("  " + ex.Message); }
                Check(sb, ref bad, "El cuadro de movimientos se construye con el diagrama", okf, "");
                Check(sb, ref bad, "ITMASAS está en la tabla del menú", CommandTable.Panels.SelectMany(x => x.Buttons).Any(x => x.Cmd == "ITMASAS"), "");
            }
            catch (System.Exception ex)
            {
                sb.AppendLine("FALLO excepción: " + ex);
                bad++;
            }
            finally
            {
                try { EraseAll(); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "masas_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
                if (Environment.GetEnvironmentVariable("ITCP_MASAS_FORM") == "1") ShowForm();
            }
        }

        /// <summary>Abre el cuadro de movimientos con el diagrama de Ejemplo03 (solo para verlo; no forma parte del informe).</summary>
        static void ShowForm()
        {
            try
            {
                string src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "masas_044");
                var o = new MassCadOptions { FirstFile = Path.Combine(src, "topograficoInicial.TRA"), SecondFile = Path.Combine(src, "topograficoFinal.TRA"), CutFactor = 1.1, FillFactor = 0.9 };
                string title;
                var p = MassService.Compute(o, out title);
                p.Model.AddSite(true, "V1", 100, 30, 5000); p.Model.AddSite(true, "V2", 420, 1000, 5000); p.Model.AddSite(false, "A1", 380, 10, 2000);
                p.Apply("vertedero", "D1", "V1");
                MassForm.Show(p, new MassFormState { From = "D1", To = "V2" }, false, title);
            }
            catch (System.Exception ex) { CadUtil.Msg("** " + ex.Message); }
        }
    }
}
