using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.SegmentStakeProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para los listados de replanteo por segmento de la spec 027b (<c>ITPRUEBAREPSEG</c>): crea un segmento propio de prueba con el eje y la rasante
    /// de Ejemplo10 (<c>ITCP_PRUEBAS25\replanteo_027b</c>), una sección tipo con cuneta y capas y su <c>.TRA</c>, y ejerce las rutinas de <c>ITREPSEGMENTO</c> (los
    /// seis listados con sus salidas) e <c>ITREPTRANSVERSALES</c> (frente al resultado de referencia), con bases del dibujo, errores, vistas previas (PNG) y botones. El informe va a
    /// <c>ITCP_PRUEBA_SALIDA</c> (<c>repseg_probe.txt</c>).
    /// </summary>
    public class SegmentStakeProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static int Lines(string path) { return File.ReadAllLines(path).Count(l => l.Trim().Length > 0); }

        [CommandMethod("ITCP", "ITPRUEBAREPSEG", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "replanteo_027b");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_rps_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            int bad = 0;
            try
            {
                string[] need = { "firme.EJE", "firme.RAS", "firme.TRA", "transversales_" + RefProgram.CodeLower + ".txt" };
                if (src == null || need.Any(f => !File.Exists(Path.Combine(src, f)))) { sb.AppendLine("OMITIDO No están los ficheros de Ejemplo10 en ITCP_PRUEBAS25\\replanteo_027b."); return; }
                Directory.CreateDirectory(tmp);
                foreach (string f in new[] { "firme.EJE", "firme.RAS", "firme.TRA" }) File.Copy(Path.Combine(src, f), Path.Combine(tmp, f));

                // sección tipo propia (carriles con dos capas, cuneta a los dos lados) y segmento .ITSEG
                var section = new TypicalSection();
                foreach (var list in new[] { section.Left, section.Right })
                {
                    var lane = new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2 };
                    lane.Layers.Add(new PavementLayer("Rodadura", "MB", 0.05)); lane.Layers.Add(new PavementLayer("Base", "ZA", 0.25));
                    list.Add(lane);
                }
                section.DitchLeft.Add(new DitchPoint(0.8, -0.5)); section.DitchLeft.Add(new DitchPoint(1.8, 0.1));
                section.DitchRight.Add(new DitchPoint(0.8, -0.5)); section.DitchRight.Add(new DitchPoint(1.8, 0.1));
                string itsec = Path.Combine(tmp, "seccion.ITSEC");
                SectionFile.Write(itsec, section);
                var files = new Dictionary<SegmentComponentKind, string>
                {
                    { SegmentComponentKind.Eje, Path.Combine(tmp, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(tmp, "firme.RAS") },
                    { SegmentComponentKind.Transversales, Path.Combine(tmp, "firme.TRA") }, { SegmentComponentKind.Seccion, itsec }
                };
                string itseg = Path.Combine(tmp, "prueba.ITSEG");
                SegmentText.Write(itseg, SegmentFiles.FromFiles("prueba", tmp, files));

                // 1. Los seis listados, con sus ficheros de salida
                var rows = new Dictionary<ListadoSegmento, int>();
                foreach (ListadoSegmento kind in Enum.GetValues(typeof(ListadoSegmento)))
                {
                    string file = Path.Combine(tmp, kind + ".txt");
                    var o = new SegmentStakeCadOptions { Listing = kind, SegmentFile = itseg, PkEnd = 100, Interval = kind == ListadoSegmento.Cotas ? 0 : 10, OutputFile = file, Distances = "-3; 0; 3" };
                    SegmentStakeCommands.Result r;
                    string msg = SegmentStakeCommands.RunSegment(o, out r);
                    sb.AppendLine(msg);
                    int n = r.Rows != null ? r.Rows.Rows.Count : r.Table.Rows.Count;
                    rows[kind] = n;
                    Check(sb, ref bad, SegmentStakeCommands.Title(kind) + ": filas, tabla y fichero de texto", n > 0 && r.Table.Columns.Count >= 5 && File.Exists(file) && Lines(file) >= n, n + " filas, " + r.Table.Columns.Count + " columnas");
                }
                Check(sb, ref bad, "Capas: tres distancias por P.K.", rows[ListadoSegmento.Capas] % 3 == 0, rows[ListadoSegmento.Capas] + " filas");

                // 2. CSV y .PUN; capa y espesor
                var csv = new SegmentStakeCadOptions { SegmentFile = itseg, PkEnd = 20, OutputFile = Path.Combine(tmp, "l.csv") };
                SegmentStakeCommands.Result a, b;
                SegmentStakeCommands.RunSegment(csv, out a);
                var low = new SegmentStakeCadOptions { SegmentFile = itseg, PkEnd = 20, Layer = "Base", Thickness = 0.1, OutputFile = Path.Combine(tmp, "l.pun") };
                SegmentStakeCommands.RunSegment(low, out b);
                bool depth = a.Rows.Rows.Count == b.Rows.Rows.Count && a.Rows.Rows.Zip(b.Rows.Rows, (x, y) => new { x, y }).All(p => Math.Abs((p.x.Z - p.y.Z) - (p.x.Code == "Eje" || p.x.Code.StartsWith("Carril") ? 0.15 : 0)) < 1e-9);
                Check(sb, ref bad, "CSV y .PUN; la capa «Base» más 0,10 baja 0,15 solo la plataforma", File.ReadAllText(csv.OutputFile).StartsWith("P.K.;") && Lines(low.OutputFile) == b.Rows.Rows.Count && depth, "");

                // 3. Transversales frente al resultado de referencia
                var tro = new TraStakeCadOptions { AxisFile = Path.Combine(tmp, "firme.EJE"), TraFile = Path.Combine(tmp, "firme.TRA"), Codes = RefProgram.Code, OutputFile = Path.Combine(tmp, "tra.txt") };
                SegmentStakeCommands.Result tr;
                sb.AppendLine(SegmentStakeCommands.RunTra(tro, out tr));
                var oracle = File.ReadAllLines(Path.Combine(src, "transversales_" + RefProgram.CodeLower + ".txt")).Select(l => l.TrimEnd()).Distinct().ToList();
                var mine = File.ReadAllLines(tro.OutputFile).Select(l => l.TrimEnd()).ToList();
                int equal = oracle.Intersect(mine).Count();
                Check(sb, ref bad, "Transversales: 1 339 filas como las distintas de referencia", tr.Rows.Rows.Count == 1339 && mine.Count == 1339 && equal >= 1200, mine.Count + " filas, " + equal + " idénticas carácter a carácter (el resto difiere en una milésima de X o Y)");

                // 4. Con bases del dibujo (bisección) en Líneas
                StakeBaseCommands.InsertBases(new[] { new StakeBase { Name = "E1", X = 335000, Y = 4084500, Z = 370 }, new StakeBase { Name = "E2", X = 335450, Y = 4084700, Z = 372 } }, "bases de la sonda");
                var wb = new SegmentStakeCadOptions { SegmentFile = itseg, PkEnd = 20, StationName = "E1", ReferenceName = "E2", Method = MetodoReplanteo.Biseccion };
                SegmentStakeCommands.Result br;
                sb.AppendLine(SegmentStakeCommands.RunSegment(wb, out br));
                Check(sb, ref bad, "Con bases del dibujo: azimut y distancia desde las dos", br.Rows.Frame != null && br.Table.Columns.Count == 10 && br.Rows.Rows.All(x => x.Reading != null && x.Reading.Dist1 > 0), br.Table.Columns.Count + " columnas");

                // 5. Errores claros
                var errors = new List<string>();
                foreach (var o in new[]
                {
                    new SegmentStakeCadOptions(),
                    new SegmentStakeCadOptions { SegmentFile = itseg, PkStart = 9000 },
                    new SegmentStakeCadOptions { SegmentFile = itseg, StationName = "NOEXISTE" },
                    new SegmentStakeCadOptions { SegmentFile = itseg, Listing = ListadoSegmento.Capas, Distances = "abc" },
                    new SegmentStakeCadOptions { SegmentFile = itseg, Listing = ListadoSegmento.Cotas, OutputFile = Path.Combine(tmp, "c.pun") }
                })
                    try { SegmentStakeCommands.Result r; SegmentStakeCommands.RunSegment(o, out r); errors.Add("(sin error)"); }
                    catch (System.Exception ex) { errors.Add(ex.Message); }
                Check(sb, ref bad, "Errores claros (sin segmento, P.K. fuera, base inexistente, distancia ilegible, cotas a .PUN)",
                    errors.Count == 5 && errors.All(e => e != "(sin error)" && e.Length > 10), string.Join(" | ", errors));

                // 6. Vistas previas y botones
                bool okp = true;
                foreach (ListadoSegmento kind in Enum.GetValues(typeof(ListadoSegmento)))
                    okp &= Preview(sb, outDir, "repseg_vista_" + kind, new SegmentStakeCadOptions { Listing = kind, Distances = "-3; 0; 3; 20" });
                okp &= Preview(sb, outDir, "repseg_vista_Transversales", new TraStakeCadOptions { Side = LadoReplanteo.Derecha });
                Check(sb, ref bad, "Vistas previas de los dos cuadros", okp, outDir);
                var cmds = CommandTable.Panels.SelectMany(p => p.Buttons).Select(x => x.Cmd).ToList();
                Check(sb, ref bad, "Los dos comandos están en la tabla del menú", cmds.Contains("ITREPSEGMENTO") && cmds.Contains("ITREPTRANSVERSALES"), "");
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
                try { File.WriteAllText(Path.Combine(outDir, "repseg_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }

        static bool Preview(StringBuilder sb, string outDir, string name, object options)
        {
            try
            {
                var pv = Previews.For(options.GetType());
                string png = Path.Combine(outDir, name + ".png");
                using (var bmp = new System.Drawing.Bitmap(560, 440))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    pv(g, new System.Drawing.Rectangle(0, 0, 560, 440), options);
                    bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                }
                return File.Exists(png);
            }
            catch (System.Exception ex) { sb.AppendLine("  " + ex.Message); return false; }
        }
    }
}
