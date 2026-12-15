using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de alturas y rugosidad (spec 023, RF-3 y RF-7).</summary>
    static partial class Program
    {
        static GridDem MakeGrid(int cols, int rows, float[] z, double dx = 1)
        {
            return new GridDem(cols, rows, 0, rows * dx, dx, dx, z);
        }

        /// <summary>Colores de la paleta SPECTRE de el programa de referencia (paletas.dat, orden B,G,R).</summary>
        static List<int> SpectreColors()
        {
            string conf = Path.GetFullPath(Path.Combine(Pruebas25Dir, "..", "_fuentes_locales", "instalacion_es", "Config", "es", "mapas", "paletas.dat"));
            return PaletteIO.ParsePaletteLibrary(File.ReadAllText(conf))["SPECTRE"];
        }

        /// <summary>T2.1 (RF-7): rugosidad = máx − mín de la ventana 3×3, sin dato si falta alguna cota.</summary>
        static void TestRoughness()
        {
            // 4×4 con una cota de más en el centro
            var z = new float[16];
            for (int i = 0; i < 16; i++) z[i] = 10;
            z[1 * 4 + 1] = 13; z[2 * 4 + 2] = 9;
            var g = MakeGrid(4, 4, z);
            var r = Roughness.Compute(g);
            Check(r[1 * 4 + 1] == 4 && r[2 * 4 + 2] == 4 && r[1 * 4 + 2] == 4 && r[2 * 4 + 1] == 4, "las cuatro ventanas interiores ven 13 y 9: rugosidad 4");
            Check(r[0] != r[0] && r[3] != r[3] && r[12] != r[12] && r[15] != r[15] && r[1] != r[1], "el borde queda sin dato");
            // un hueco anula las nueve ventanas que lo contienen
            var h = new float[25];
            for (int i = 0; i < 25; i++) h[i] = i;
            h[2 * 5 + 2] = float.NaN;
            var rh = Roughness.Compute(MakeGrid(5, 5, h));
            Check(rh.Count(v => !float.IsNaN(v)) == 0, "con un hueco en el centro de 5×5 ninguna ventana interior es completa");
            var h6 = new float[36];
            for (int i = 0; i < 36; i++) h6[i] = i;
            h6[1 * 6 + 1] = float.NaN;
            var r6 = Roughness.Compute(MakeGrid(6, 6, h6));
            Check(float.IsNaN(r6[1 * 6 + 1]) && float.IsNaN(r6[2 * 6 + 2]) && !float.IsNaN(r6[3 * 6 + 3]) && !float.IsNaN(r6[4 * 6 + 4] ), "el hueco anula su ventana y las vecinas, no las lejanas");
            Check(r6[3 * 6 + 3] == 14, "plano inclinado: 14 = 8 + 6");
            Check(Roughness.ToGrid(g).Cols == 4, "malla de rugosidad con las mismas dimensiones");

            RunRoadPruebas(() =>
            {
                string e4 = Ex25("Ejemplo04");
                if (!Directory.Exists(e4)) return;
                var g4 = GridDem.ReadMde(Path.Combine(e4, "1066_LID_X8.MDE"));
                var rg = GridDem.ReadMde(Path.Combine(e4, "Resultados", "1066_LID_X8_roughness.MDE"));
                var mine = Roughness.Compute(g4);
                Check(mine.Length == rg.Data.Length && g4.Cols == 758 && g4.Rows == 480, "misma rejilla de 758 × 480");
                // El .MDE de el programa de referencia guarda 0 (no «sin dato») en 550 nodos del borde y de la columna añadida; el resto coincide.
                double maxDiff = 0; int nanDiff = 0, valid = 0, zeroInRef = 0;
                for (int i = 0; i < mine.Length; i++)
                {
                    bool a = float.IsNaN(mine[i]), b = float.IsNaN(rg.Data[i]);
                    if (a && !b && rg.Data[i] == 0) { zeroInRef++; continue; }
                    if (a != b) { nanDiff++; continue; }
                    if (!a) { valid++; maxDiff = Math.Max(maxDiff, Math.Abs(mine[i] - rg.Data[i])); }
                }
                Console.WriteLine("       rugosidad de Ejemplo04: {0} celdas, dif. máx {1:E2}, {2} nodos con 0 en el .MDE de el programa de referencia", valid, maxDiff, zeroInRef);
                // 71 nodos de rugosidad alta (108-164) salen sin dato en el .MDE de el programa de referencia aunque su .tif sí los trae: el .tif es la referencia
                Check(nanDiff <= 100 && zeroInRef <= 600, "mismo patrón de sin dato que el .MDE de el programa de referencia salvo los nodos a 0 (" + nanDiff + " distintos, " + zeroInRef + " a 0)");
                Check(maxDiff <= 1e-5, "rugosidad igual a la de el programa de referencia (dif. máx " + maxDiff + ")");
                // y frente al .tif de float32 (una fila menos: el .tif empieza en la segunda fila de nodos)
                var tif = GeoTiff.ReadDem(Path.Combine(e4, "Resultados", "1066_LID_X8_roughness.tif"));
                int bad = 0, cmp = 0;
                for (int r = 0; r < tif.Rows; r++)
                    for (int c = 0; c < tif.Cols; c++)
                    {
                        float t = tif.Data[r * tif.Cols + c], m = mine[(r + 1) * g4.Cols + c];
                        if (float.IsNaN(t) && float.IsNaN(m)) continue;
                        cmp++;
                        if (float.IsNaN(t) != float.IsNaN(m) || Math.Abs(t - m) > 1e-5) bad++;
                    }
                Check(bad == 0, "frente al .tif de el programa de referencia: " + bad + " de " + cmp + " distintas");
            });
        }

        /// <summary>T2.2 (RF-3): alturas por celda de cuatro nodos con la cota máxima.</summary>
        static void TestHeightMap()
        {
            var pal = new Palette();
            pal.Add(0, 10, 1); pal.Add(10, 20, 2); pal.Add(20, 30, 3);
            // 3×3 nodos → 2×2 celdas
            var z = new float[] { 1, 2, 9, 3, 25, 4, 5, float.NaN, 6 };
            var res = HeightMap.Compute(MakeGrid(3, 3, z), pal);
            Check(res.Cols == 2 && res.Rows == 2, "2 × 2 celdas");
            Check(res.Class[0] == 2 && res.MaxZ[0] == 25, "celda (0,0): máx 25 → intervalo 2");
            Check(res.Class[1] == 2, "celda (1,0): máx 25");
            Check(res.Class[2] == -2 && float.IsNaN(res.MaxZ[2]) && res.Class[3] == -2, "celdas con el nodo sin dato: no se dibujan");
            Check(res.Incomplete == 2 && res.Drawn == 2 && res.Uncolored == 0, "contadores");
            var low = HeightMap.Compute(MakeGrid(2, 2, new float[] { 5, 8, 9.5f, 40 }), pal);
            Check(low.Class[0] == -1 && low.Uncolored == 1 && low.MaxZ[0] == 40, "cota 40 fuera de la paleta: sin color");
            Check(HeightMap.Compute(MakeGrid(1, 1, new float[] { 1 }), pal).Class.Length == 0, "una malla de un solo nodo no tiene celdas");

            RunRoadPruebas(() =>
            {
                string e4 = Ex25("Ejemplo04");
                if (!Directory.Exists(e4)) return;
                var g4 = GridDem.ReadMde(Path.Combine(e4, "1066_LID_X8.MDE"));
                var plm = PaletteIO.ReadPlm(Path.Combine(e4, "alturas.plm"));
                var hc = HeightMap.Compute(g4, plm);
                using (var bmp = new Bitmap(Path.Combine(e4, "Resultados", "Mapas_elevation.tif")))
                {
                    int cmp = 0, bad = 0;
                    for (int r = 0; r < hc.Rows; r++)
                        for (int c = 0; c < hc.Cols; c++)
                        {
                            int k = hc.Class[r * hc.Cols + c];
                            if (k == -2) continue;
                            var px = bmp.GetPixel(c + 1, r + 3);
                            int expect = k >= 0 ? plm.Intervals[k].Color : 0;
                            int got = px.R | (px.G << 8) | (px.B << 16);
                            cmp++;
                            if (got != expect) bad++;
                        }
                    Console.WriteLine("       alturas de Ejemplo04: {0} celdas, {1} distintas ({2:P4})", cmp, bad, (double)bad / cmp);
                    Check(cmp > 350000 && bad <= cmp * 0.0001, "celdas de Ejemplo04 con el color de el programa de referencia: " + bad + " de " + cmp + " distintas");
                }

                // prueba_puntos.MDE (5 m) frente a las caras 3D que dibuja el programa de referencia con la paleta automática de 10 intervalos
                var gp = GridDem.ReadMde(M023("prueba_puntos_5m.MDE"));
                var auto = HeightMap.AutoPalette(gp, 10, SpectreColors(), false);
                var hp = HeightMap.Compute(gp, auto);
                var faces = ReadFaceDump(M023("alt_caras.txt")).Where(f => f.V.Length == 4 && Math.Abs(f.V[1][0] - f.V[0][0] - 5) < 1e-3 && Math.Abs(f.V[2][1] - f.V[1][1] - 5) < 1e-3).ToList();
                Check(faces.Count == 182 && hp.Drawn == 182, "182 celdas completas (" + faces.Count + " caras, " + hp.Drawn + " mías; malla " + gp.Cols + "x" + gp.Rows + " nodos válidos " + gp.ValidCount + ")");
                int missing = 0, wrongColor = 0, wrongZ = 0;
                foreach (var f in faces)
                {
                    // el primer vértice de la cara es la esquina inferior izquierda (x, y de la celda)
                    int c = (int)Math.Round((f.V[0][0] - gp.CellX(0)) / gp.Dx);
                    int r = (int)Math.Round((gp.CellY(0) - f.V[3][1]) / gp.Dy);   // vértice 3 = noroeste
                    if (c < 0 || r < 0 || c >= hp.Cols || r >= hp.Rows) { missing++; continue; }
                    int k = hp.Class[r * hp.Cols + c];
                    if (k < 0) { missing++; continue; }
                    if (auto.Intervals[k].Color != f.Color) wrongColor++;
                    if (Math.Abs(hp.MaxZ[r * hp.Cols + c] - f.V.Max(v => v[2])) > 1e-3) wrongZ++;
                }
                Check(missing == 0 && wrongColor == 0 && wrongZ == 0, "caras de prueba_puntos: sin celda " + missing + ", color distinto " + wrongColor + ", cota distinta " + wrongZ);
            });
        }

        /// <summary>T2.3 (RF-7): el .MDE de rugosidad se escribe con el formato de el programa de referencia y se lee de vuelta.</summary>
        static void TestMdeWriter()
        {
            var z = new float[] { 1, 2, float.NaN, 4, 5, 6 };
            var g = new GridDem(3, 2, 100, 200, 2, 2, z);
            string f = Path.Combine(_out, "rug_prueba.MDE");
            MdeWriter.Write(f, g);
            var back = GridDem.ReadMde(f);
            Check(back.Cols == 3 && back.Rows == 2 && back.X0 == 100 && back.Y0 == 200 && back.Dx == 2 && back.Dy == 2, "georreferencia de ida y vuelta");
            Check(back.Data[0] == 1 && back.Data[1] == 2 && float.IsNaN(back.Data[2]) && back.Data[5] == 6, "datos de ida y vuelta");
            Check(new FileInfo(f).Length == 48 + 6 * 4, "tamaño 48 + celdas × 4");
            Check(!File.Exists(f + ".tmp"), "sin ficheros temporales");
            RunRoadPruebas(() =>
            {
                string e4 = Ex25("Ejemplo04");
                if (!Directory.Exists(e4)) return;
                string src = Path.Combine(e4, "1066_LID_X8.MDE");
                var g4 = GridDem.ReadMde(src);
                byte[] mine = MdeWriter.ToBytes(g4), orig = File.ReadAllBytes(src);
                Check(mine.Length == orig.Length && mine.SequenceEqual(orig), "reescribir 1066_LID_X8.MDE da los mismos bytes que el programa de referencia");
                var rough = Roughness.ToGrid(g4);
                string rf = Path.Combine(_out, "1066_LID_X8_roughness.MDE");
                MdeWriter.Write(rf, rough);
                var rr = GridDem.ReadMde(rf);
                Check(rr.Cols == g4.Cols && rr.Rows == g4.Rows && rr.ValidCount == rough.ValidCount, "la rugosidad escrita se lee de vuelta");
            });
        }

        /// <summary>T5.1 (RF-10): sombreado de Horn con azimut y altitud.</summary>
        static void TestHillshade()
        {
            // plano horizontal: cos del ángulo = sen(altitud); con 45° → 1 + 254·0,7071 = 180
            var flat = new GridDem(5, 5, 0, 5, 1, 1, new float[25]);
            var hs = Hillshade.Compute(flat, 315, 45);
            Check(hs[2 * 5 + 2] == 180 && hs[0] == 0 && hs[4 * 5 + 4] == 0 && hs[1 * 5 + 1] == 180, "plano horizontal con altitud 45° = 180; el borde, 0 (sin dato)");
            // pendiente que sube al sur (luz del norte): más oscura que la que sube al norte
            var z = new float[25];
            for (int r = 0; r < 5; r++) for (int c = 0; c < 5; c++) z[r * 5 + c] = -r * 0.5f;   // sube hacia el norte (filas bajas)
            var up = new GridDem(5, 5, 0, 5, 1, 1, z);
            byte a = Hillshade.Compute(up, 180, 45)[2 * 5 + 2], b = Hillshade.Compute(up, 0, 45)[2 * 5 + 2];
            Check(a > b, "ladera que mira al sur: más clara con el sol del sur (" + a + ") que con el del norte (" + b + ")");
            Check(Hillshade.Compute(up, 0, 5)[2 * 5 + 2] >= 1, "nunca por debajo de 1 salvo sin dato");
            // un hueco anula las nueve ventanas que lo contienen
            var hz = new float[25]; hz[2 * 5 + 2] = float.NaN;
            var hh = Hillshade.Compute(new GridDem(5, 5, 0, 5, 1, 1, hz), 315, 45);
            Check(hh[1 * 5 + 1] == 0 && hh[2 * 5 + 2] == 0 && hh.Count(v => v != 0) == 0, "con el hueco en el centro de 5×5 no queda ninguna ventana completa");
            bool bad = false; try { Hillshade.Compute(flat, 0, 120); } catch (ArgumentOutOfRangeException) { bad = true; }
            Check(bad, "altitud fuera de 0-90°");

            RunRoadPruebas(() =>
            {
                string e4 = Ex25("Ejemplo04");
                if (!Directory.Exists(e4)) return;
                var dem = GeoTiff.ReadDem(Path.Combine(e4, "Resultados", "1066_LID_X8.tif"));
                // frente a gdaldem hillshade (GDAL 3.10, azimut 177,8 y altitud 43,3): misma fórmula salvo el redondeo (±1)
                string gd = M023("hs_gdal_177.8_43.3.tif");
                if (File.Exists(gd))
                {
                    var g = GeoTiff.ReadDem(gd);
                    var mine = Hillshade.Compute(dem, 177.8, 43.3);
                    int diff = 0, n = 0, zero = 0;
                    for (int i = 0; i < mine.Length; i++)
                    {
                        float gv = g.Data[i]; if (float.IsNaN(gv)) gv = 0;
                        if ((gv == 0) != (mine[i] == 0)) zero++;
                        if (gv != 0 && mine[i] != 0) { n++; if (Math.Abs(gv - mine[i]) > 1) diff++; }
                    }
                    Check(zero == 0 && diff == 0 && n > 350000, "frente a gdaldem: sin dato distinto " + zero + ", diferencias de más de 1 nivel " + diff + " de " + n);
                }
                // frente al mapa de sombras de el programa de referencia: mismo patrón de sin dato y correlación ≥ 0,999
                var refData = new System.Drawing.Bitmap(Path.Combine(e4, "Resultados", "1066_LID_X8_2024_12_2-9_45.tif"));
                var m2 = Hillshade.Compute(dem, 2.2, 43.3);
                double sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0; int cnt = 0, zdiff = 0;
                for (int r = 0; r < dem.Rows; r++)
                    for (int c = 0; c < dem.Cols; c++)
                    {
                        int tv = refData.GetPixel(c, r).R, mv = m2[r * dem.Cols + c];
                        if ((tv == 0) != (mv == 0)) zdiff++;
                        if (tv == 0 || mv == 0) continue;
                        cnt++; sx += tv; sy += mv; sxx += (double)tv * tv; syy += (double)mv * mv; sxy += (double)tv * mv;
                    }
                refData.Dispose();
                double cor = (cnt * sxy - sx * sy) / Math.Sqrt((cnt * sxx - sx * sx) * (cnt * syy - sy * sy));
                Console.WriteLine("       sombras de Ejemplo04: {0} píxeles, correlación {1:F5} con el programa de referencia, sin dato distinto en {2}", cnt, cor, zdiff);
                Check(zdiff == 0 && cor >= 0.999, "sombras: correlación " + cor.ToString("F5") + " (mínimo 0,999), sin dato distinto " + zdiff);
            });
        }

        /// <summary>T6.1 (RF-11): TIFF RGB y de 8 bits con su fichero de mundo.</summary>
        static void TestMapImage()
        {
            string rgbPath = Path.Combine(_out, "mapa_prueba.tif");
            int[] colors = { Palette.Rgb(201, 119, 217), Palette.Rgb(255, 0, 0), -1, Palette.Rgb(0, 255, 0), Palette.Rgb(0, 0, 255), -2 };   // 3 × 2
            var g = new GridDem(4, 3, 1000, 2000, 10, 10, new float[12]);
            var wf = MapImage.CellWorldFile(g);
            Check(Math.Abs(wf.A - 10) < 1e-9 && Math.Abs(wf.E + 10) < 1e-9 && Math.Abs(wf.C - 1010) < 1e-9 && Math.Abs(wf.F - 1990) < 1e-9, "el primer píxel de celda está entre los cuatro primeros nodos (centro 1010; 1990)");
            var nw = MapImage.NodeWorldFile(g);
            Check(Math.Abs(nw.C - 1005) < 1e-9 && Math.Abs(nw.F - 1995) < 1e-9, "el primer píxel de nodo está centrado en el nodo (1005; 1995)");
            MapImage.WriteRgb(rgbPath, 3, 2, MapImage.RgbFromColors(colors), wf);
            using (var bmp = new Bitmap(rgbPath))
            {
                Check(bmp.Width == 3 && bmp.Height == 2, "tamaño 3 × 2");
                var p0 = bmp.GetPixel(0, 0); var p2 = bmp.GetPixel(2, 0); var p5 = bmp.GetPixel(2, 1); var p4 = bmp.GetPixel(1, 1);
                Check(p0.R == 201 && p0.G == 119 && p0.B == 217, "color RGB del primer píxel");
                Check(p2.R == 0 && p2.G == 0 && p2.B == 0 && p5.R == 0 && p5.B == 0, "sin color / sin dato: negro");
                Check(p4.R == 0 && p4.G == 0 && p4.B == 255, "azul");
            }
            var back = WorldFile.Read(Path.ChangeExtension(rgbPath, ".tfw"));
            Check(Math.Abs(back.A - 10) < 1e-9 && Math.Abs(back.C - 1010) < 1e-9 && Math.Abs(back.F - 1990) < 1e-9, "fichero de mundo escrito y leído");
            Check(!File.Exists(rgbPath + ".tmp"), "sin ficheros temporales");
            // 8 bits
            string grayPath = Path.Combine(_out, "mapa_gris.tif");
            MapImage.WriteGray(grayPath, 4, 2, new byte[] { 0, 1, 2, 255, 10, 20, 30, 40 }, null);
            using (var bmp = new Bitmap(grayPath))
            {
                Check(bmp.Width == 4 && bmp.Height == 2 && bmp.GetPixel(3, 0).R == 255 && bmp.GetPixel(0, 1).R == 10 && bmp.GetPixel(0, 0).R == 0, "TIFF de 8 bits");
            }
            bool bad = false; try { MapImage.WriteRgb(rgbPath, 3, 2, new byte[5], null); } catch (ArgumentException) { bad = true; }
            Check(bad, "tamaño de datos incorrecto");
            // un mapa real: las alturas de una malla sintética se leen de vuelta con el color de su paleta
            var pal = new Palette(); pal.Add(0, 10, Palette.Rgb(10, 20, 30)); pal.Add(10, 20, Palette.Rgb(40, 50, 60));
            var gg = MakeGrid(4, 3, new float[] { 1, 2, 11, 12, 3, 4, 13, 14, 5, 6, 15, 16 });
            var hc = HeightMap.Compute(gg, pal);
            var cols = new int[hc.Cols * hc.Rows];
            for (int i = 0; i < cols.Length; i++) cols[i] = hc.Class[i] >= 0 ? pal.Intervals[hc.Class[i]].Color : -1;
            string hp = Path.Combine(_out, "alturas_prueba.tif");
            MapImage.WriteRgb(hp, hc.Cols, hc.Rows, MapImage.RgbFromColors(cols), MapImage.CellWorldFile(gg));
            using (var bmp = new Bitmap(hp))
            {
                Check(bmp.Width == 3 && bmp.Height == 2 && bmp.GetPixel(0, 0).R == 10 && bmp.GetPixel(2, 0).R == 40, "alturas de una malla sintética en imagen");
            }
            // rendimiento: 757 × 479 píxeles (Ejemplo04)
            var big = new byte[757 * 479 * 3];
            var sw = System.Diagnostics.Stopwatch.StartNew();
            MapImage.WriteRgb(Path.Combine(_out, "mapa_grande.tif"), 757, 479, big, null);
            Check(sw.ElapsedMilliseconds <= 2000, "363 503 píxeles en ≤ 2 s (" + sw.ElapsedMilliseconds + " ms)");
        }

        /// <summary>T7.1 (RF-1, RF-2, RF-11): paletas por defecto propias y la imagen de un mapa por triángulos.</summary>
        static void TestDefaultPalettes()
        {
            foreach (string n in DefaultPalettes.Names)
            {
                var b = DefaultPalettes.Base(n);
                Check(b.Count == 20 && b.Distinct().Count() >= 2, "paleta base " + n + ": 20 colores");
            }
            Check(DefaultPalettes.Base("no existe").Count == 20, "un nombre desconocido da Espectro");
            var sp = DefaultPalettes.Slope(false);
            Check(sp.Count == 5 && sp.Classify(1.99) == 0 && sp.Classify(99.9) == 4 && sp.Classify(100) == -1, "pendientes positivas 0-100");
            var sn = DefaultPalettes.Slope(true);
            Check(sn.Count == 5 && sn.Classify(-0.5) == 4 && sn.Classify(-20000) == -1 && sn.Classify(-9999) == 0, "pendientes negativas −10000-0");
            var asp = DefaultPalettes.Aspect();
            Check(asp.Count == 9 && asp.Classify(0) == 0 && asp.Classify(399.9) == 8 && asp.Classify(25) == 1, "ocho sectores (N dos veces)");
            // imagen de triángulos: dos triángulos de un cuadrado de 4 × 4 con colores distintos
            var t = new TerrainTriangles(new double[] { 0, 4, 4, 0, 4, 0 }, new double[] { 0, 0, 4, 0, 4, 4 }, new double[6]);
            var img = TriangleRaster.Render(t, new[] { 7, 9 }, 1, 1000, out int cols, out int rows, out var wf, out double used);
            Check(cols == 4 && rows == 4 && used == 1 && img.Length == 16, "4 × 4 píxeles");
            Check(Math.Abs(wf.C - 0.5) < 1e-9 && Math.Abs(wf.F - 3.5) < 1e-9 && wf.A == 1 && wf.E == -1, "fichero de mundo en el centro del primer píxel");
            Check(img[3 * 4 + 3] == 7 || img[3 * 4 + 3] == 9, "la esquina inferior derecha tiene color");
            Check(img.Count(c => c == 7) + img.Count(c => c == 9) == 16 && img.Count(c => c == 9) == 6, "los dos triángulos cubren el cuadrado (los píxeles de la diagonal son del primero)");
            Check(TriangleRaster.Render(t, new[] { -1, 9 }, 1, 1000, out _, out _, out _, out _).Count(c => c == 9) > 0, "sin color: negro");
            bool bad = false; try { TriangleRaster.Render(t, new[] { 1 }, 1, 100, out _, out _, out _, out _); } catch (ArgumentException) { bad = true; }
            Check(bad, "faltan los colores de un triángulo");
        }
    }
}
