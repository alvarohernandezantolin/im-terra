using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 062d (Ejes ▸ Listado de Visibilidad) con los listados de el programa de referencia (§80.1 y §81 de Funciones_probadas.md):
        // ITCP_PRUEBAS25\ejes_062c\ (v01…v06: Solera y Ejemplo14) e ITCP_PRUEBAS25\visib_062d\ (viales de prueba V1-V3 y listados w01…w06).

        static readonly CultureInfo Inv062d = CultureInfo.InvariantCulture;
        static string Pr062d(string folder, string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, folder, name); }
        static bool Have062d(string folder, params string[] names) { return Pruebas25Dir != null && names.All(n => File.Exists(Pr062d(folder, n))); }

        /// <summary>Filas de un listado volcado del visor de el programa de referencia («== título», «# cabeceras», filas «a ; b ; …», «(n filas)»).</summary>
        static List<string[]> Listing062d(string path)
        {
            var res = new List<string[]>();
            foreach (var l in File.ReadAllLines(path))
            {
                if (l.StartsWith("==") || l.StartsWith("#") || l.StartsWith("(") || l.Trim().Length == 0) continue;
                res.Add(l.Split(new[] { " ; " }, StringSplitOptions.None).Select(s => s.Trim()).ToArray());
            }
            return res;
        }

        static double Num062d(string s) { return s.Length == 0 ? double.NaN : double.Parse(s, Inv062d); }

        /// <summary>Compara la tabla de parada con un listado D.Parada de el programa de referencia (PK, Radio, Inclinación %, Kv, Fl, Velocidad, Dist.Parada).</summary>
        static void CompareStop062d(string what, List<StopRow> got, string oracle)
        {
            var o = Listing062d(oracle);
            Check(got.Count == o.Count, what + ": " + got.Count + " filas en lugar de " + o.Count);
            for (int i = 0; i < o.Count; i++)
            {
                var g = got[i]; var r = o[i]; string at = what + ", PK " + r[0] + ": ";
                Check(Math.Abs(g.Pk - Num062d(r[0])) < 1e-6, at + "PK " + g.Pk);
                Check(Math.Abs(g.Radius - Num062d(r[1])) < 0.0006, at + "radio " + g.Radius + " en lugar de " + r[1]);
                // el programa de referencia lee la rasante de su .SEG, con la tangente del acuerdo a veces más precisa que la del .RAS (3 decimales): hasta 1e-4 %
                Check(Math.Abs(g.SlopePercent - Num062d(r[2])) < 1e-4, at + "inclinación " + g.SlopePercent.ToString("R", Inv062d) + " en lugar de " + r[2]);
                Check(Math.Abs(g.Kv - Num062d(r[3])) < 0.0006, at + "Kv " + g.Kv + " en lugar de " + r[3]);
                Check(Math.Abs(g.Fl - Num062d(r[4])) < 0.0006, at + "fl " + g.Fl);
                Check(Math.Abs(g.Speed - Num062d(r[5])) < 1e-9, at + "velocidad " + g.Speed);
                Check(Math.Abs(g.Distance - Num062d(r[6])) < 0.0006, at + "distancia " + g.Distance.ToString("R", Inv062d) + " en lugar de " + r[6]);
            }
        }

        static void TestStoppingDistance062d()
        {
            // la tabla de la instalación de el programa de referencia (3.1-IC, 3.2.1): se lee si está y no se copia
            string dat = @"C:\Program Files (x86)\el editor del programa de referencia\REF25\Config\es\visibilidad\ES-Visibilidad.dat";
            if (File.Exists(dat))
            {
                int n = 0;
                foreach (var l in File.ReadAllLines(dat))
                {
                    if (l.Length == 0 || l[0] == '#' || l[0] == '*') continue;
                    var t = l.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    double v = double.Parse(t[0], Inv062d), i = double.Parse(t[1], Inv062d) / 100, d = double.Parse(t[2], Inv062d);
                    double got = StoppingDistance.Distance(v, StoppingDistance.Fl(v), i);
                    Check(Math.Abs(got - d) < 0.0006, "ES-Visibilidad.dat, " + v + " km/h y " + t[1] + " %: " + got.ToString("R", Inv062d) + " en lugar de " + d);
                    n++;
                }
                Check(n == 204, "204 filas en ES-Visibilidad.dat (" + n + ")");
            }
            else Console.WriteLine("       (ES-Visibilidad.dat no está instalado: solo los valores de la tabla interna)");
            Check(Math.Abs(StoppingDistance.Fl(80) - 0.348) < 1e-12 && Math.Abs(StoppingDistance.Fl(40) - 0.432) < 1e-12 && Math.Abs(StoppingDistance.Fl(150) - 0.263) < 1e-12, "fl de la tabla");
            Check(Math.Abs(StoppingDistance.Fl(85) - (0.348 + 0.334) / 2) < 1e-12, "fl interpolado a 85 km/h");
            bool outOfRange; StoppingDistance.Fl(30, out outOfRange);
            Check(outOfRange && Math.Abs(StoppingDistance.Fl(30) - 0.432) < 1e-12 && Math.Abs(StoppingDistance.Fl(200) - 0.263) < 1e-12, "fl fuera de tabla: el del extremo, con aviso");
            Check(double.IsNaN(StoppingDistance.Distance(80, 0.348, -0.4)), "fl + i ≤ 0: sin distancia");
            // velocidad equivalente de Solera (v01): la V con Dp(V) = D.Disponible, con el fl de la velocidad de proyecto
            if (Have062d("ejes_062c", "v01_visib.txt", "v01_dparada.txt"))
            {
                var vis = Listing062d(Pr062d("ejes_062c", "v01_visib.txt"));
                var par = Listing062d(Pr062d("ejes_062c", "v01_dparada.txt"));
                int k = 0;
                for (int r = 0; r < vis.Count; r++)
                {
                    double d = Num062d(vis[r][1]), nec = Num062d(vis[r][2]), v = Num062d(vis[r][5]);
                    if (double.IsNaN(d) || d <= 0 || d >= nec) continue;
                    double i = Num062d(par[r][2]) / 100;
                    double got = StoppingDistance.SpeedFor(d, 0.348, i);
                    Check(Math.Abs(got - v) < 0.0006, "velocidad equivalente en el PK " + vis[r][0] + ": " + got.ToString("R", Inv062d) + " en lugar de " + v);
                    k++;
                }
                Check(k > 40, "filas con velocidad equivalente en v01: " + k);
            }
        }

        static void TestStopTable062d()
        {
            if (!Have062d("ejes_062c", "v01_dparada.txt", "v03_inv_dparada.txt", "v06_ej14_dparada.txt", @"ej11\Solera.EJE", @"ej11\Solera.RAS", @"ej14\Eje1\Eje1.EJE", @"ej14\Eje1\Eje1.RAS"))
            { Console.WriteLine("       (omitida: faltan los listados de ITCP_PRUEBAS25\\ejes_062c)"); return; }
            var solAxis = AxisEje.Read(Pr062d("ejes_062c", @"ej11\Solera.EJE"));
            var solGrade = GradeRas.FromDocument(RasFile.Read(Pr062d("ejes_062c", @"ej11\Solera.RAS")));
            CompareStop062d("Solera directo (v01)", VisibilityStudy.StopRows(solAxis, solGrade, new VisibilityRequest()), Pr062d("ejes_062c", "v01_dparada.txt"));
            CompareStop062d("Solera inverso (v03)", VisibilityStudy.StopRows(solAxis, solGrade, new VisibilityRequest { Reverse = true }), Pr062d("ejes_062c", "v03_inv_dparada.txt"));
            var e14Axis = AxisEje.Read(Pr062d("ejes_062c", @"ej14\Eje1\Eje1.EJE"));
            var e14Grade = GradeRas.FromDocument(RasFile.Read(Pr062d("ejes_062c", @"ej14\Eje1\Eje1.RAS")));
            CompareStop062d("Ejemplo14 (v06)", VisibilityStudy.StopRows(e14Axis, e14Grade, new VisibilityRequest()), Pr062d("ejes_062c", "v06_ej14_dparada.txt"));
            if (Have062d("visib_062d", "w01_v1_dparada.txt", "V1.EJE", "V1.RAS"))
            {
                var v1Axis = AxisEje.Read(Pr062d("visib_062d", "V1.EJE"));
                var v1Grade = GradeRas.FromDocument(RasFile.Read(Pr062d("visib_062d", "V1.RAS")));
                CompareStop062d("V1 (w01)", VisibilityStudy.StopRows(v1Axis, v1Grade, new VisibilityRequest()), Pr062d("visib_062d", "w01_v1_dparada.txt"));
            }
        }

        // ------------------------------------------------------------------ T2: distancia disponible frente a los viales de prueba (§81)

        /// <summary>La sección de los viales de prueba de el programa de referencia («Sec-interseccion»): calzada de 3,5 m y arcén de 2,5 m por lado, bombeo −2 %.</summary>
        static TypicalSection refSection062d()
        {
            var s = new TypicalSection();
            foreach (var side in new[] { s.Left, s.Right })
            {
                side.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 3.5, SlopePercent = -2, Superelevated = true });
                side.Add(new PlatformVector { Kind = PlatformKind.Shoulder, Dx = 2.5, SlopePercent = -2, Superelevated = true });
            }
            return s;
        }

        static VisibilityModel Vial062d(string name)
        {
            var d = new SegmentData
            {
                Axis = AxisEje.Read(Pr062d("visib_062d", name + ".EJE")),
                Grade = GradeRas.FromDocument(RasFile.Read(Pr062d("visib_062d", name + ".RAS"))),
                Tra = TraFile.Read(Pr062d("visib_062d", name + ".TRA")),
                Section = refSection062d()
            };
            return VisibilityModel.FromSegment(d);
        }

        /// <summary>Compara la pestaña Visibilidad con un listado de el programa de referencia; devuelve los PK cuya distancia disponible difiere.</summary>
        static List<double> CompareVisibility062d(string what, VisibilityReport rep, string oracle, double clearance)
        {
            var o = Listing062d(oracle);
            Check(rep.Visibility.Count == o.Count, what + ": " + rep.Visibility.Count + " filas en lugar de " + o.Count);
            var diff = new List<double>();
            for (int i = 0; i < o.Count; i++)
            {
                var g = rep.Visibility[i]; var r = o[i]; string at = what + ", PK " + r[0] + ": ";
                Check(Math.Abs(g.Pk - Num062d(r[0])) < 1e-6, at + "PK");
                Check(Math.Abs(g.Required - Num062d(r[2])) < 0.0006, at + "D.Necesaria " + g.Required);
                double d = Num062d(r[1]);
                bool same = double.IsNaN(d) ? double.IsNaN(g.Available) : !double.IsNaN(g.Available) && Math.Abs(g.Available - d) < 0.0006;
                if (!same) { diff.Add(g.Pk); continue; }
                bool refObstacle = r[3].Length > 0;
                Check(refObstacle == (g.Obstacle != null), at + "obstáculo «" + g.Obstacle + "» frente a «" + r[3] + "»");
                if (refObstacle)
                {
                    Check(g.Obstacle == "Terreno" || g.Obstacle == "Calzada", at + "texto del obstáculo (D-6)");
                    if (!double.IsNaN(clearance)) Check(Math.Abs(g.Clearance - Num062d(r[4])) < 0.0006, at + "despeje " + g.Clearance + " en lugar de " + r[4]);
                }
                Check(Math.Abs(g.Speed - Num062d(r[5])) < 0.0006, at + "velocidad " + g.Speed.ToString("R", Inv062d) + " en lugar de " + r[5]);
            }
            return diff;
        }

        static void TestVisibility062d()
        {
            if (!Have062d("visib_062d", "V1.EJE", "V2.EJE", "V3.EJE", "w01_v1_visib.txt", "w02_v2_visib.txt", "w03_v2_inv_visib.txt", "w04_v2_desp0_visib.txt", "w05_v2_desp1_visib.txt", "w06_v3_visib.txt"))
            { Console.WriteLine("       (omitida: faltan los viales de ITCP_PRUEBAS25\\visib_062d)"); return; }
            var v1 = Vial062d("V1"); var v2 = Vial062d("V2"); var v3 = Vial062d("V3");
            // fila a fila
            var d1 = CompareVisibility062d("V1 (w01)", VisibilityStudy.Run(v1, new VisibilityRequest()), Pr062d("visib_062d", "w01_v1_visib.txt"), double.NaN); Check(d1.Count == 0, "V1: todas las filas (distintas: " + string.Join(", ", d1) + ")");
            Check(CompareVisibility062d("V3 (w06)", VisibilityStudy.Run(v3, new VisibilityRequest()), Pr062d("visib_062d", "w06_v3_visib.txt"), double.NaN).Count == 0, "V3: todas las filas");
            var d4 = CompareVisibility062d("V2 desplazamiento 0 (w04)", VisibilityStudy.Run(v2, new VisibilityRequest { Offset = 0 }), Pr062d("visib_062d", "w04_v2_desp0_visib.txt"), -8);
            Check(d4.Count == 0, "V2 con desplazamiento 0: todas las filas (distintas: " + string.Join(", ", d4) + ")");
            // P-1: como mucho las filas rasantes conocidas
            var known = new Dictionary<string, double[]> { { "w02", new[] { 105.0, 110, 115 } }, { "w03", new[] { 585.0, 590, 595 } }, { "w05", new[] { 195.0, 445 } } };
            var d2 = CompareVisibility062d("V2 directo (w02)", VisibilityStudy.Run(v2, new VisibilityRequest()), Pr062d("visib_062d", "w02_v2_visib.txt"), -8);
            var d3 = CompareVisibility062d("V2 inverso (w03)", VisibilityStudy.Run(v2, new VisibilityRequest { Reverse = true }), Pr062d("visib_062d", "w03_v2_inv_visib.txt"), -8);
            var d5 = CompareVisibility062d("V2 desplazamiento 1 (w05)", VisibilityStudy.Run(v2, new VisibilityRequest { Offset = 1 }), Pr062d("visib_062d", "w05_v2_desp1_visib.txt"), -8);
            foreach (var x in new[] { Tuple.Create("w02", d2), Tuple.Create("w03", d3), Tuple.Create("w05", d5) })
            {
                Console.WriteLine("       " + x.Item1 + ": filas distintas de el programa de referencia (visuales rasantes, P-1): " + (x.Item2.Count == 0 ? "ninguna" : string.Join(", ", x.Item2)));
                Check(x.Item2.All(p => known[x.Item1].Contains(p)), x.Item1 + ": filas distintas que no son las conocidas: " + string.Join(", ", x.Item2));
            }
        }

        // ------------------------------------------------------------------ T3: tablas de resultado y casos límite

        /// <summary>Las celdas de una tabla formateada frente a las de un listado de el programa de referencia (texto igual; las columnas de texto indicadas se saltan).</summary>
        static void CompareTableText062d(string what, ListingTable t, string oracle, params int[] skipColumns)
        {
            var cells = t.Format(false);
            var o = Listing062d(oracle);
            Check(cells.Length == o.Count, what + ": " + cells.Length + " filas en lugar de " + o.Count);
            for (int i = 0; i < o.Count; i++)
                for (int c = 0; c < t.Columns.Count; c++)
                {
                    if (skipColumns.Contains(c)) continue;
                    string exp = c < o[i].Length ? o[i][c] : "";
                    Check(cells[i][c] == exp, what + ", fila " + (i + 1) + ", columna «" + t.Columns[c].Header + "»: «" + cells[i][c] + "» en lugar de «" + exp + "»");
                }
        }

        static void TestVisibilityTables062d()
        {
            if (!Have062d("visib_062d", "V1.EJE", "w01_v1_visib.txt", "w01_v1_dparada.txt", "w01_v1_sinsecc.txt")) { Console.WriteLine("       (omitida: faltan los viales de ITCP_PRUEBAS25\\visib_062d)"); return; }
            var rep = VisibilityStudy.Run(Vial062d("V1"), new VisibilityRequest());
            var tables = VisibilityStudy.ToTables(rep);
            Check(tables.Count == 3 && tables[0].Title == "General" && tables[1].Title == "D.Parada" && tables[2].Title == "Visibilidad", "tres tablas con los nombres de las pestañas");
            Check(string.Join("|", tables[1].Columns.Select(c => c.Header)) == "PK|Radio|Inclinación(%)|Kv|Fl|Velocidad|Dist.Parada", "columnas de D.Parada");
            Check(string.Join("|", tables[2].Columns.Select(c => c.Header)) == "PK|D.Disponible|D.Necesaria|Obstáculo|Despeje|Velocidad", "columnas de Visibilidad");
            // el texto de las celdas, igual que el visor de el programa de referencia (V1 no tiene obstáculos)
            CompareTableText062d("General de V1", tables[0], Pr062d("visib_062d", "w01_v1_sinsecc.txt"));
            CompareTableText062d("D.Parada de V1", tables[1], Pr062d("visib_062d", "w01_v1_dparada.txt"));
            CompareTableText062d("Visibilidad de V1", tables[2], Pr062d("visib_062d", "w01_v1_visib.txt"));
            // V2 con desplazamiento 0: igual salvo el texto del obstáculo (D-6) y el desplazamiento de la cabecera
            var rep2 = VisibilityStudy.Run(Vial062d("V2"), new VisibilityRequest { Offset = 0 });
            CompareTableText062d("Visibilidad de V2 (w04)", VisibilityStudy.ToTables(rep2)[2], Pr062d("visib_062d", "w04_v2_desp0_visib.txt"), 3);
            Check(rep2.Visibility.Any(v => v.Obstacle == "Terreno") && rep2.Visibility.All(v => v.Obstacle == null || v.Obstacle == "Terreno"), "en V2 tapa el terreno");
        }

        static void TestVisibilityEdge062d()
        {
            if (!Have062d("visib_062d", "V2.EJE", "V2.RAS", "V2.TRA")) { Console.WriteLine("       (omitida: faltan los viales de ITCP_PRUEBAS25\\visib_062d)"); return; }
            Func<SegmentData> seg = () => new SegmentData
            {
                Axis = AxisEje.Read(Pr062d("visib_062d", "V2.EJE")), Grade = GradeRas.FromDocument(RasFile.Read(Pr062d("visib_062d", "V2.RAS"))),
                Tra = TraFile.Read(Pr062d("visib_062d", "V2.TRA")), Section = refSection062d()
            };
            // faltan componentes
            var a = seg(); a.Grade = null; ExpectThrows062c(() => VisibilityModel.FromSegment(a), "rasante", "sin rasante");
            var b = seg(); b.Tra = null; ExpectThrows062c(() => VisibilityModel.FromSegment(b), "transversales", "sin transversales");
            var c = seg(); c.Section = null; ExpectThrows062c(() => VisibilityModel.FromSegment(c), "sección tipo", "sin sección tipo");
            var m = VisibilityModel.FromSegment(seg());
            Check(m.Sections.Count == 71, "V2: 71 secciones (de 0 a 700 cada 10 m): " + m.Sections.Count);
            // tramo
            ExpectThrows062c(() => VisibilityStudy.Run(m, new VisibilityRequest { PkStart = 300, PkEnd = 100 }), "mayor que el final", "PK inicial > final");
            ExpectThrows062c(() => VisibilityStudy.Run(m, new VisibilityRequest { Interval = 0 }), "intervalo", "intervalo 0");
            var clip = VisibilityStudy.Run(m, new VisibilityRequest { PkStart = -50, PkEnd = 2000, Interval = 100 });
            Check(clip.PkStart == 0 && clip.PkEnd == 700 && clip.Stop.Count == 8, "tramo recortado al eje: " + clip.PkStart + " a " + clip.PkEnd + ", " + clip.Stop.Count + " filas");
            ExpectThrows062c(() => VisibilityStudy.Run(m, new VisibilityRequest { PkStart = 800, PkEnd = 900 }), "fuera del eje", "tramo fuera del eje");
            // velocidad fuera de la tabla: aviso y fl del extremo
            var slow = VisibilityStudy.Run(m, new VisibilityRequest { Speed = 30, PkStart = 0, PkEnd = 10 });
            Check(slow.Warnings.Any(w => w.Contains("fuera de la tabla")) && Math.Abs(slow.Stop[0].Fl - 0.432) < 1e-12, "30 km/h: aviso y fl 0,432");
            // pendiente que anula el rozamiento: sin distancia, con aviso
            var steep = new GradeLine();
            steep.Vertices.Add(new GradeVertex { Pk = 0, Elevation = 500 }); steep.Vertices.Add(new GradeVertex { Pk = 700, Elevation = 100 });
            var d = seg(); d.Grade = steep;
            var rs = VisibilityStudy.Run(VisibilityModel.FromSegment(d), new VisibilityRequest { PkStart = 0, PkEnd = 20 });
            Check(rs.Stop.All(s => double.IsNaN(s.Distance)) && rs.Warnings.Any(w => w.Contains("rozamiento")), "pendiente del −57 %: sin distancia de parada y con aviso");
            // un muro de terreno en la sección 300: desde el 255 se ven los objetivos hasta el 300 y se tapa el 310
            var e = seg();
            foreach (var p in e.Tra.Profiles.Where(p => Math.Abs(p.Pk - 300) < 1e-6)) foreach (var t in p.Points) t.Elevation = 120;
            var wall = VisibilityStudy.Run(VisibilityModel.FromSegment(e), new VisibilityRequest { PkStart = 255, PkEnd = 255 });
            Check(Math.Abs(wall.Visibility[0].Available - 45) < 1e-9 && wall.Visibility[0].Obstacle == "Terreno", "muro en el 300: D.Disponible 45 desde el 255 (" + wall.Visibility[0].Available + ")");
            // sin obstáculos (la recta inicial sin paredes): la fila sale vacía si se ve hasta el final
            var f = seg();
            foreach (var p in f.Tra.Profiles) foreach (var t in p.Points) t.Elevation = 90;
            var open = VisibilityStudy.Run(VisibilityModel.FromSegment(f), new VisibilityRequest { PkStart = 450, PkEnd = 450 });
            Check(double.IsNaN(open.Visibility[0].Available) && open.Visibility[0].Obstacle == null && open.Visibility[0].Speed == 80, "sin obstáculos: fila vacía y velocidad de proyecto");
        }
    }
}
