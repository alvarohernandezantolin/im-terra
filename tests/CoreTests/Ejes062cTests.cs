using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using IMTerra.Core;

namespace CoreTests
{
    partial class Program
    {
        // Pruebas de la spec 062c (Ejes ▸ Convertir Ejes y Revisar Eje) con los ficheros de el programa de referencia (§80 de Funciones_probadas.md):
        // ITCP_PRUEBAS25\ejes_062c\ (Eje1.EJE; c01…c06 = Eje1 en los seis formatos; r01…r05 = vuelta a .EJE; e02 = LandXML del editor de ejes).

        static string Pr062c(string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "ejes_062c", name); }
        static bool Have062c(params string[] names) { return Pruebas25Dir != null && names.All(n => File.Exists(Pr062c(n))); }
        static readonly CultureInfo Inv062c = CultureInfo.InvariantCulture;
        static readonly Regex Num062c = new Regex(@"-?\d+(\.\d+)?");

        /// <summary>Partes de una línea: números y el texto entre ellos.</summary>
        static List<string> Tokens062c(string line)
        {
            var res = new List<string>(); int pos = 0;
            foreach (Match m in Num062c.Matches(line))
            {
                if (m.Index > pos) res.Add(line.Substring(pos, m.Index - pos));
                res.Add(m.Value); pos = m.Index + m.Length;
            }
            if (pos < line.Length) res.Add(line.Substring(pos));
            return res;
        }

        /// <summary>Grados de un ángulo empaquetado D.MMSSs (Tritón).</summary>
        static double Unpack062c(double v)
        {
            double a = Math.Abs(v), d = Math.Floor(a), m = Math.Floor((a - d) * 100 + 1e-9), sec = ((a - d) * 100 - m) * 100;
            return Math.Sign(v) * (d + m / 60 + sec / 3600);
        }

        static int Decimals062c(string n) { int d = n.IndexOf('.'); return d < 0 ? 0 : n.Length - d - 1; }

        /// <summary>
        /// Compara dos textos línea a línea y parte a parte: el texto entre los números, idéntico; cada número, a ±<paramref name="units"/> en el último
        /// decimal que escribe el oráculo. <paramref name="skip"/> dice qué líneas (base 0 del oráculo) no se comparan.
        /// </summary>
        static void CompareText062c(string what, string got, string oracle, double units = 1, Func<int, bool> skip = null, Func<int, int, double> tolOverride = null)
        {
            var g = RoadText.SplitLines(got); var o = RoadText.SplitLines(oracle);
            while (g.Count > 0 && g[g.Count - 1].Length == 0) g.RemoveAt(g.Count - 1);
            while (o.Count > 0 && o[o.Count - 1].Length == 0) o.RemoveAt(o.Count - 1);
            Check(g.Count == o.Count, what + ": " + g.Count + " líneas en lugar de " + o.Count);
            for (int i = 0; i < o.Count; i++)
            {
                if (skip != null && skip(i)) continue;
                var tg = Tokens062c(g[i]); var to = Tokens062c(o[i]);
                Check(tg.Count == to.Count, what + ", línea " + (i + 1) + ":\n  «" + g[i] + "»\n  «" + o[i] + "»");
                for (int k = 0; k < to.Count; k++)
                {
                    bool num = Num062c.IsMatch(to[k]) && Num062c.Match(to[k]).Length == to[k].Length;
                    if (!num) { Check(tg[k] == to[k], what + ", línea " + (i + 1) + ": «" + tg[k] + "» en lugar de «" + to[k] + "»\n  «" + g[i] + "»\n  «" + o[i] + "»"); continue; }
                    double a = double.Parse(tg[k], Inv062c), b = double.Parse(to[k], Inv062c);
                    if (b == 0) Check(tg[k].StartsWith("-") == to[k].StartsWith("-"), what + ", línea " + (i + 1) + ": signo del cero «" + tg[k] + "» frente a «" + to[k] + "»\n  «" + g[i] + "»\n  «" + o[i] + "»");
                    if (tolOverride != null && tolOverride(i, k) == -2) { a = Unpack062c(a); b = Unpack062c(b); } // ángulo D.MMSS: se compara en grados
                    double tol = (tolOverride != null ? tolOverride(i, k) : -1);
                    if (tol == -2) tol = 1e-8;
                    if (tol < 0) tol = units * Math.Pow(10, -Decimals062c(to[k])) * 1.01; // 1 % de holgura por el redondeo binario de las coordenadas grandes
                    Check(Decimals062c(tg[k]) == Decimals062c(to[k]) || tolOverride != null, what + ", línea " + (i + 1) + ": decimales de «" + tg[k] + "» frente a «" + to[k] + "»");
                    Check(Math.Abs(a - b) <= tol, what + ", línea " + (i + 1) + ": " + tg[k] + " en lugar de " + to[k] + "\n  «" + g[i] + "»\n  «" + o[i] + "»");
                }
            }
        }

        /// <summary>Los nodos leídos coinciden con los del .EJE dentro de las tolerancias del formato.</summary>
        static void CompareNodes062c(string what, IList<EjeElement> got, IList<EjeElement> exp, double tolXY, double tolAz, double tolA, double tolR, Func<int, double> azExtra = null)
        {
            Check(got.Count == exp.Count, what + ": " + got.Count + " nodos en lugar de " + exp.Count);
            for (int i = 0; i < exp.Count; i++)
            {
                var a = got[i]; var b = exp[i]; string at = what + ", nodo " + (i + 1) + " (PK " + b.Pk.ToString("0.###", Inv062c) + "): ";
                Check(Math.Abs(a.Pk - b.Pk) <= tolXY, at + "PK " + a.Pk.ToString("R", Inv062c));
                Check(Math.Abs(a.X - b.X) <= tolXY && Math.Abs(a.Y - b.Y) <= tolXY, at + "X,Y " + a.X.ToString("R", Inv062c) + "," + a.Y.ToString("R", Inv062c));
                Check(Math.Abs(AxisMath.DiffGon(a.Azimuth, b.Azimuth)) <= tolAz + (azExtra == null ? 0 : azExtra(i)), at + "azimut " + a.Azimuth.ToString("R", Inv062c) + " frente a " + b.Azimuth.ToString("R", Inv062c));
                Check(Math.Abs(Math.Abs(a.ClothoidParameter) - Math.Abs(b.ClothoidParameter)) <= tolA, at + "A " + a.ClothoidParameter.ToString("R", Inv062c) + " frente a " + b.ClothoidParameter.ToString("R", Inv062c));
                Check(Math.Abs(a.Radius - b.Radius) <= tolR, at + "R " + a.Radius.ToString("R", Inv062c) + " frente a " + b.Radius.ToString("R", Inv062c));
            }
        }

        static string Out062c(string name) { string d = Path.Combine(_out, "ejes_062c"); Directory.CreateDirectory(d); return Path.Combine(d, name); }

        /// <summary>Escribe el .EJE en el formato con el nombre de fichero del oráculo y devuelve el texto escrito.</summary>
        static string WriteAs062c(EjeDocument doc, AxisFormat f, string oracleName)
        {
            string path = Out062c(oracleName);
            AxisConverter.Write(doc, f, path, true);
            return File.ReadAllText(path, f == AxisFormat.Inroads ? RoadText.Latin1 : new System.Text.UTF8Encoding(false));
        }

        // ------------------------------------------------------------------ LandXML

        static void TestLandXmlWrite062c()
        {
            if (!Have062c("Eje1.EJE", "c01_Eje1_landxml.xml")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\ejes_062c)"); return; }
            var doc = EjeFile.Read(Pr062c("Eje1.EJE"));
            string got = WriteAs062c(doc, AxisFormat.LandXml, "c01_Eje1_landxml.xml");
            // el programa de referencia acaba casi todas las líneas con CR CR LF (escribe CRLF en modo texto); nosotros, con CRLF (diferencia declarada)
            string oracle = File.ReadAllText(Pr062c("c01_Eje1_landxml.xml")).Replace("\r\r\n", "\r\n");
            var gl = RoadText.SplitLines(got); var ol = RoadText.SplitLines(oracle);
            // línea 2: fecha y hora; línea 7: Application (P-4 del plan: IM-Terra y no REF/el editor del programa de referencia)
            Check(gl[1].StartsWith("<LandXML xmlns=\"http://www.landxml.org/schema/LandXML-1.0\"") && gl[1].Contains("version=\"1.0\" date=\"" + DateTime.Now.ToString("yyyy-MM-dd", Inv062c) + "\""), "cabecera LandXML: " + gl[1]);
            Check(gl[6].StartsWith("\t<Application name=\"IM-Terra\""), "Application: " + gl[6]);
            // tanLong y tanShort: el programa de referencia las calcula con una serie de la clotoide algo más corta (difieren hasta 3e-8 de la exacta)
            CompareText062c("LandXML de Eje1 frente a c01", got, oracle, 1, i => i == 1 || i == 6, (i, k) => ol[i].Contains("tanLong") && Decimals062c(Tokens062c(ol[i])[k]) == 8 ? 1e-7 : -1);
            Check(got.EndsWith("</LandXML>\r\n"), "final de línea CRLF");
        }

        static void TestLandXmlRead062c()
        {
            if (!Have062c("Eje1.EJE", "c01_Eje1_landxml.xml", "e02_editor_landxml.xml")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\ejes_062c)"); return; }
            var eje = EjeFile.Read(Pr062c("Eje1.EJE"));
            Check(AxisConverter.AlignmentNames(Pr062c("c01_Eje1_landxml.xml")).SequenceEqual(new[] { "c01_Eje1_landxml" }), "nombre de la alineación de c01");
            var r = AxisConverter.Read(Pr062c("c01_Eje1_landxml.xml"), AxisFormat.LandXml, 0);
            CompareNodes062c("c01 leído", r.Elements, eje.Elements, 1.5e-6, 2e-5, 2e-5, 2e-6);
            Check(!r.HasHeader && r.Alignments.Count == 0, "sin cabecera ni alineaciones");
            // el del editor de ejes de el programa de referencia: sin <Alignments>, otra referencia de direcciones y otro centro en 1e-6
            var e = AxisConverter.Read(Pr062c("e02_editor_landxml.xml"), AxisFormat.LandXml, 0);
            CompareNodes062c("e02 leído", e.Elements, eje.Elements, 1.5e-6, 2e-5, 2e-5, 2e-6);
        }

        static void TestLandXmlCases062c()
        {
            // dos alineaciones, staStart 100, Spiral cubic, pies
            string head = "<?xml version=\"1.0\"?>\r\n<LandXML xmlns=\"http://www.landxml.org/schema/LandXML-1.2\" version=\"1.2\">\r\n<Units><Metric linearUnit=\"meter\" angularUnit=\"decimal degrees\" directionUnit=\"decimal degrees\"/></Units>\r\n<Alignments>\r\n";
            string a1 = "<Alignment name=\"Recta\" staStart=\"100\" length=\"50\"><CoordGeom><Line staStart=\"100\" length=\"50\"><Start>1000 2000</Start><End>1050 2000</End></Line></CoordGeom></Alignment>\r\n";
            string a2 = "<Alignment name=\"Curva\" staStart=\"0\" length=\"31.415927\"><CoordGeom><Curve rot=\"cw\" radius=\"20\" length=\"31.4159265\"><Start>0 0</Start><Center>0 20</Center><End>20 20</End></Curve></CoordGeom></Alignment>\r\n";
            string path = Out062c("dos.xml");
            File.WriteAllText(path, head + a1 + a2 + "</Alignments>\r\n</LandXML>\r\n");
            Check(AxisConverter.AlignmentNames(path).SequenceEqual(new[] { "Recta", "Curva" }), "dos alineaciones");
            var r = AxisConverter.Read(path, AxisFormat.LandXml, 0);
            Check(r.Elements.Count == 2 && Math.Abs(r.Elements[0].Pk - 100) < 1e-9 && Math.Abs(r.Elements[1].Pk - 150) < 1e-9, "staStart 100");
            Check(Math.Abs(r.Elements[0].X - 2000) < 1e-9 && Math.Abs(r.Elements[0].Y - 1000) < 1e-9, "Y antes que X");
            Check(Math.Abs(r.Elements[0].Azimuth - 0) < 1e-9 || Math.Abs(r.Elements[0].Azimuth - 400) < 1e-9, "azimut al Norte (Y crece)");
            var c = AxisConverter.Read(path, AxisFormat.LandXml, 1);
            // cuarto de vuelta a derechas de radio 20 desde (0,0) hacia el Norte: centro al Este (20,0), fin (20,20)
            Check(c.Elements.Count == 2 && Math.Abs(c.Elements[0].Radius - 20) < 1e-9 && Math.Abs(AxisMath.DiffGon(c.Elements[0].Azimuth, 0)) < 1e-6 && Math.Abs(c.Elements[1].Azimuth - 100) < 1e-6, "curva a derechas: R " + c.Elements[0].Radius + ", az " + c.Elements[0].Azimuth + " → " + c.Elements[1].Azimuth);
            Check(Math.Abs(c.Elements[1].Pk - 31.4159265) < 1e-6, "PK final de la curva");

            string cubic = head + "<Alignment name=\"S\"><CoordGeom><Spiral length=\"10\" radiusStart=\"INF\" radiusEnd=\"50\" rot=\"cw\" spiType=\"cubic\"><Start>0 0</Start><PI>5 0</PI><End>10 0.3</End></Spiral></CoordGeom></Alignment></Alignments></LandXML>";
            File.WriteAllText(path, cubic);
            ExpectThrows062c(() => AxisConverter.Read(path, AxisFormat.LandXml, 0), "cubic", "Spiral cubic");
            string feet = head.Replace("<Metric linearUnit=\"meter\"", "<Imperial linearUnit=\"USSurveyFoot\"") + a1 + "</Alignments></LandXML>";
            File.WriteAllText(path, feet);
            ExpectThrows062c(() => AxisConverter.Read(path, AxisFormat.LandXml, 0), "metros", "unidades en pies");
            File.WriteAllText(path, "<LandXML/>");
            ExpectThrows062c(() => AxisConverter.Read(path, AxisFormat.LandXml, 0), "alineaci", "sin alineaciones");
        }

        static void ExpectThrows062c(Action a, string text, string what)
        {
            try { a(); }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                Check(e.Message.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0, what + ": mensaje «" + e.Message + "» sin «" + text + "»");
                return;
            }
            throw new Exception("Comprobación fallida: " + what + ": no lanza excepción");
        }

        // ------------------------------------------------------------------ Clip PLT, Ferrovial, Inroads, Topograph y Tritón

        /// <summary>Nodos de un .EJE de el programa de referencia.</summary>
        static List<EjeElement> Nodes062c(string name) { return EjeFile.Read(Pr062c(name)).Elements; }

        /// <summary>El .EJE que escribe la orden al convertir a REF: los nodos leídos con la cabecera «Generica 80» (D-6 con los valores por defecto).</summary>
        static EjeDocument AsEje062c(EjeDocument read)
        {
            read.HasHeader = true; read.Norm = AxisEje.DefaultCategory; read.Speed = 80; read.Extra = "0";
            return read;
        }

        static void TestClipFerrovial062c()
        {
            if (!Have062c("Eje1.EJE", "c02_Eje1_clipplt.asc", "c06_Eje1_ferrovial.ODB", "r02_desde_clipplt.EJE")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\ejes_062c)"); return; }
            var doc = EjeFile.Read(Pr062c("Eje1.EJE")); var eje = doc.Elements;
            CompareText062c("Clip PLT de Eje1 frente a c02", WriteAs062c(doc, AxisFormat.ClipPlt, "c02_Eje1_clipplt.asc"), File.ReadAllText(Pr062c("c02_Eje1_clipplt.asc")));
            CompareText062c("Ferrovial de Eje1 frente a c06", WriteAs062c(doc, AxisFormat.Ferrovial, "c06_Eje1_ferrovial.ODB"), File.ReadAllText(Pr062c("c06_Eje1_ferrovial.ODB")));
            var clip = AxisConverter.Read(Pr062c("c02_Eje1_clipplt.asc"), AxisFormat.ClipPlt, 0);
            CompareNodes062c("c02 leído", clip.Elements, eje, 1.5e-6, 1.5e-6, 1.5e-6, 1.5e-6);
            var fer = AxisConverter.Read(Pr062c("c06_Eje1_ferrovial.ODB"), AxisFormat.Ferrovial, 0);
            CompareNodes062c("c06 leído", fer.Elements, eje, 1.5e-4, 1.5e-5, 1.5e-4, 1.5e-4);
            // vuelta de Clip: la de el programa de referencia (r02) da los mismos nodos que la nuestra
            var ours = EjeFile.Parse(EjeFile.ToText(AsEje062c(clip)), "r02");
            Check(EjeFile.ToText(ours).StartsWith("* Generica   80.000 0\r\n\r\n"), "cabecera del .EJE convertido");
            CompareNodes062c("vuelta de Clip frente a r02", ours.Elements, Nodes062c("r02_desde_clipplt.EJE"), 1.5e-6, 2e-6, 1.5e-6, 1.5e-6);
        }

        static void TestInroadsTopographTriton062c()
        {
            if (!Have062c("Eje1.EJE", "c03_Eje1_inroads.asc", "c04_Eje1_topograph.TGH", "c05_Eje1_triton.CL")) { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\ejes_062c)"); return; }
            var doc = EjeFile.Read(Pr062c("Eje1.EJE"));
            // Inroads: D-4, la curva del PK 0 se escribe CIR (el programa de referencia la escribe LIN); la primera línea lleva la ruta del fichero
            string inr = WriteAs062c(doc, AxisFormat.Inroads, "c03_Eje1_inroads.asc");
            Check(inr.StartsWith("*Alineación:" + Out062c("c03_Eje1_inroads.asc") + "\r\n"), "cabecera de Inroads: " + inr.Substring(0, Math.Min(80, inr.Length)));
            string inrOracle = File.ReadAllText(Pr062c("c03_Eje1_inroads.asc"), RoadText.Latin1);
            Check(inrOracle.Contains("LIN       0+000.000           0.000     418405.3541"), "c03: el programa de referencia escribe LIN en la curva inicial");
            inrOracle = inrOracle.Replace("LIN       0+000.000           0.000     418405.3541", "CIR       0+000.000         -95.000     418405.3541");
            CompareText062c("Inroads de Eje1 frente a c03 (D-4)", inr, inrOracle, 1, i => i == 0);
            // Topograph: D-4, la curva del PK 0 es ARC y sigue su clotoide de salida (el programa de referencia escribe LIN y la omite)
            string top = WriteAs062c(doc, AxisFormat.Topograph, "c04_Eje1_topograph.TGH");
            var topOracle = File.ReadAllLines(Pr062c("c04_Eje1_topograph.TGH")).ToList();
            Check(topOracle[0].StartsWith("LIN  1           0.000") && topOracle[1].StartsWith("LIN  1          98.655"), "c04: el programa de referencia escribe LIN y omite la clotoide");
            topOracle[0] = "ARC  6           0.000      418405.354     4167131.367        100.9470          34.790         -95.000           0.000           0.000";
            topOracle.Insert(1, "ESP  7          34.790      418439.462     4167137.160         77.6334          63.865         -95.000           0.000          77.892");
            CompareText062c("Topograph de Eje1 frente a c04 (D-4)", top, string.Join("\r\n", topOracle) + "\r\n");
            // Tritón: el ángulo central de R (D.MMSS con 16 decimales) a 1e-6
            CompareText062c("Tritón de Eje1 frente a c05", WriteAs062c(doc, AxisFormat.Triton, "c05_Eje1_triton.CL"), File.ReadAllText(Pr062c("c05_Eje1_triton.CL")), 1, null,
                (i, k) => { var t = Tokens062c(File.ReadAllLines(Pr062c("c05_Eje1_triton.CL"))[i]); return Decimals062c(t[k]) == 16 ? -2 : -1; });
            Check(Math.Abs(TritonAxis.Dms(20.982278) - 20.58562) < 1e-5 && Math.Abs(TritonAxis.Dms(-17.01917) + 17.0109) < 1e-5, "Dms");
        }

        static void TestReadBack062c()
        {
            if (!Have062c("Eje1.EJE", "c01_Eje1_landxml.xml", "c03_Eje1_inroads.asc", "c04_Eje1_topograph.TGH", "c05_Eje1_triton.CL", "r01_desde_landxml.EJE", "r03_desde_inroads.EJE", "r04_desde_topograph.EJE", "r05_desde_triton.EJE"))
            { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\ejes_062c)"); return; }
            var eje = Nodes062c("Eje1.EJE");
            // LandXML: la vuelta de el programa de referencia (r01)
            var lx = AxisConverter.Read(Pr062c("c01_Eje1_landxml.xml"), AxisFormat.LandXml, 0);
            CompareNodes062c("vuelta de LandXML frente a r01", lx.Elements, Nodes062c("r01_desde_landxml.EJE"), 1.5e-6, 2e-5, 1e-4, 1.5e-6);
            // Inroads (c03 de el programa de referencia, con la curva inicial como LIN): nuestra lectura da la A y no la longitud (D-4)
            var inr = AxisConverter.Read(Pr062c("c03_Eje1_inroads.asc"), AxisFormat.Inroads, 0);
            var r03 = Nodes062c("r03_desde_inroads.EJE");
            Check(Math.Abs(r03[1].ClothoidParameter - 63.865) < 1e-6, "r03: el programa de referencia pone la longitud (63,865) en la A");
            var exp03 = r03.Select(n => new EjeElement { Pk = n.Pk, X = n.X, Y = n.Y, Azimuth = n.Azimuth, ClothoidParameter = n.ClothoidParameter, Radius = n.Radius }).ToList();
            for (int i = 0; i < exp03.Count; i++) exp03[i].ClothoidParameter = eje[i].ClothoidParameter;
            exp03[0].Radius = 0; exp03[1].ClothoidParameter = 0; exp03[1].Radius = 0; // c03 dice LIN en la curva y LIN antes de la clotoide: queda una clotoide sin curvas, que se lee como recta
            CompareNodes062c("vuelta de Inroads (c03) frente a r03 con D-4", Skip(inr.Elements, 2), Skip(exp03, 2), 5e-4, 1.5e-4, 2e-3, 5e-4);
            // nuestro Inroads, leído: los nodos de Eje1
            var inr2 = AxisConverter.Read(Out062c("c03_Eje1_inroads.asc"), AxisFormat.Inroads, 0);
            CompareNodes062c("nuestro Inroads leído", inr2.Elements, eje, 5e-4, 1.5e-4, 2e-3, 5e-4);
            // Topograph: el nuestro tiene los 14 nodos; el de el programa de referencia (r04) 13, sin la curva inicial
            var top = AxisConverter.Read(Out062c("c04_Eje1_topograph.TGH"), AxisFormat.Topograph, 0);
            CompareNodes062c("nuestro Topograph leído", top.Elements, eje, 5e-4, 1.5e-4, 1e-3, 1e-3);
            var r04 = Nodes062c("r04_desde_topograph.EJE");
            Check(r04.Count == 13, "r04: el programa de referencia pierde un nodo");
            CompareNodes062c("vuelta de Topograph frente a r04 (sin los dos primeros tramos)", Skip(top.Elements, 2), Skip(r04, 1), 5e-4, 1.5e-4, 1e-3, 1e-3);
            var topRef = AxisConverter.Read(Pr062c("c04_Eje1_topograph.TGH"), AxisFormat.Topograph, 0);
            CompareNodes062c("c04 de el programa de referencia leído frente a r04", Skip(topRef.Elements, 1), Skip(r04, 1), 5e-4, 1.5e-4, 1e-3, 1e-3);
            // Tritón: c05 y r05
            var tri = AxisConverter.Read(Pr062c("c05_Eje1_triton.CL"), AxisFormat.Triton, 0);
            CompareNodes062c("c05 leído", tri.Elements, eje, 5e-5, 5e-5, 2e-4, 2e-5);
            CompareNodes062c("vuelta de Tritón frente a r05", tri.Elements, Nodes062c("r05_desde_triton.EJE"), 5e-5, 5e-5, 2e-4, 2e-5);
        }

        static List<EjeElement> Skip(IList<EjeElement> l, int n) { return l.Skip(n).ToList(); }

        // ------------------------------------------------------------------ ida y vuelta (RF-4) y casos límite

        /// <summary>Tolerancias de cada formato al leer lo escrito: PK/X/Y, azimut, A y R.</summary>
        static double[] Tol062c(AxisFormat f)
        {
            switch (f)
            {
                case AxisFormat.LandXml: return new[] { 1.5e-6, 3e-5, 1e-4, 1e-4 };
                case AxisFormat.ClipPlt: return new[] { 1.5e-6, 1.5e-6, 1.5e-6, 1.5e-6 };
                case AxisFormat.Inroads: return new[] { 6e-4, 1.5e-4, 5e-3, 5e-3 };
                case AxisFormat.Topograph: return new[] { 6e-4, 1.5e-4, 5e-3, 5e-2 };
                case AxisFormat.Triton: return new[] { 6e-5, 1e-4, 1e-3, 1e-3 };
                default: return new[] { 1.5e-4, 1.5e-5, 1.5e-4, 1.5e-4 };
            }
        }

        static void RoundTrip062c(string what, EjeDocument doc)
        {
            foreach (var f in AxisFormats.All)
            {
                string path = Out062c("ida_" + what + AxisFormats.Extension(f));
                AxisConverter.Write(doc, f, path, true);
                var back = AxisConverter.Read(path, f, 0);
                var t = Tol062c(f);
                // el radio relativo: en los radios grandes la tolerancia crece con R² (la curvatura es lo que se conserva)
                // el azimut de una recta o curva corta sale de sus coordenadas, redondeadas: se admite el giro que da su error en los dos extremos
// (el nodo final, el de la recta anterior)
                Func<int, double> azExtra = i =>
                {
                    int j = i + 1 < doc.Elements.Count ? i : i - 1;
                    var n = doc.Elements[j];
                    return n.ClothoidParameter == 0 ? AxisMath.RadToGon(2 * t[0] / Math.Max(1e-3, doc.Elements[j + 1].Pk - n.Pk)) : 0;
                };
                CompareNodes062c(what + " por " + AxisFormats.Name(f), back.Elements, doc.Elements, t[0], t[1], t[2], t[3] * Math.Max(1, MaxRadius062c(doc) / 100), azExtra);
                AxisEje.FromDocument(back); // vuelve a ser un eje
            }
        }

        static double MaxRadius062c(EjeDocument d) { double m = 0; foreach (var n in d.Elements) m = Math.Max(m, Math.Abs(n.Radius)); return m; }

        /// <summary>Eje encadenado a partir de elementos que empiezan donde acaba el anterior.</summary>
        static EjeDocument Chain062c(double x, double y, double az, params Func<double, double, double, double, AxisElement>[] parts)
        {
            var axis = new PlanAxis(); double pk = 0;
            foreach (var p in parts)
            {
                var e = p(pk, x, y, az); axis.Elements.Add(e);
                e.EndPoint(out x, out y); az = e.EndAzimuth; pk = e.EndPk;
            }
            var doc = new EjeDocument(); doc.Elements.AddRange(axis.ToNodes());
            return doc;
        }

        static void TestRoundTrip062c()
        {
            if (Have062c("Eje1.EJE")) RoundTrip062c("Eje1", EjeFile.Read(Pr062c("Eje1.EJE")));
            if (Have062c(@"ej11\Solera.EJE")) RoundTrip062c("Solera", EjeFile.Read(Pr062c(@"ej11\Solera.EJE")));
            foreach (var n in new[] { "N4_clotmin.EJE", "N5_vertice.EJE" })
            {
                string p = Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "normativa_062b", n);
                if (p != null && File.Exists(p)) RoundTrip062c(Path.GetFileNameWithoutExtension(n), EjeFile.Read(p));
            }
            // ovoide: recta, curva a izquierdas R 100, clotoide de R 100 a R 250 (A 100, L = A²·|1/100 − 1/250| = 60), curva R 250, clotoide de salida y recta
            var ov = Chain062c(500000, 4000000, 50,
                (pk, x, y, az) => AxisElement.NewLine(pk, x, y, az, 80),
                (pk, x, y, az) => AxisElement.NewArc(pk, x, y, az, 40, -100),
                (pk, x, y, az) => AxisElement.NewClothoid(pk, x, y, az, 60, 100, -100, false, -250),
                (pk, x, y, az) => AxisElement.NewArc(pk, x, y, az, 50, -250),
                (pk, x, y, az) => AxisElement.NewClothoid(pk, x, y, az, 40, 100, -250, false),
                (pk, x, y, az) => AxisElement.NewLine(pk, x, y, az, 30));
            RoundTrip062c("ovoide", ov);
            // eje que empieza en clotoide (de entrada, a derechas) y eje de un solo tramo
            RoundTrip062c("empieza_en_clotoide", Chain062c(1000, 2000, 120,
                (pk, x, y, az) => AxisElement.NewClothoid(pk, x, y, az, 50, 100, 200, true),
                (pk, x, y, az) => AxisElement.NewArc(pk, x, y, az, 30, 200)));
            RoundTrip062c("una_recta", Chain062c(1000, 2000, 120, (pk, x, y, az) => AxisElement.NewLine(pk, x, y, az, 50)));
            RoundTrip062c("una_curva", Chain062c(1000, 2000, 120, (pk, x, y, az) => AxisElement.NewArc(pk, x, y, az, 50, -80)));
        }

        static void TestConvertEdge062c()
        {
            string path = Out062c("vacio.asc");
            File.WriteAllText(path, "");
            foreach (var f in AxisFormats.All)
                ExpectThrows062c(() => AxisConverter.Read(path, f, 0), f == AxisFormat.LandXml ? "XML" : "vacío", "fichero vacío en " + AxisFormats.Name(f));
            // fila mal formada: el mensaje lleva la línea
            File.WriteAllText(path, "*PLT1\r\nEje\r\n0, 1, 2, 3, 0, 0\r\n10, 11, 2, 3, 0\r\n");
            ExpectThrows062c(() => AxisConverter.Read(path, AxisFormat.ClipPlt, 0), "línea 4", "Clip con 5 campos");
            File.WriteAllText(path, "XYZ  1 0 0 0 0 0 0 0 0\r\n");
            ExpectThrows062c(() => AxisConverter.Read(path, AxisFormat.Topograph, 0), "línea 1", "Topograph con tipo desconocido");
            File.WriteAllText(path, "0,0.0000,PC,0,0\r\n0,10.0000,PT,0,10\r\n");
            ExpectThrows062c(() => AxisConverter.Read(path, AxisFormat.Triton, 0), "línea 2", "Tritón con PT sin R");
            // destino existente: no se sobrescribe sin pedirlo
            var one = Chain062c(0, 0, 0, (pk, x, y, az) => AxisElement.NewLine(pk, x, y, az, 10));
            string dest = Out062c("existe.CL");
            AxisConverter.Write(one, AxisFormat.Triton, dest, true);
            ExpectThrows062c(() => AxisConverter.Write(one, AxisFormat.Triton, dest, false), "ya existe", "destino existente");
            // un solo nodo: no es un eje
            var single = new EjeDocument(); single.Elements.Add(new EjeElement());
            ExpectThrows062c(() => AxisConverter.ToText(single, AxisFormat.ClipPlt, "x.asc"), "dos nodos", "un nodo");
            // estación de Inroads
            Check(InroadsAxis.Station(0) == "0+000.000" && InroadsAxis.Station(1234.5678) == "1+234.568" && InroadsAxis.Station(999.9996) == "1+000.000", "estaciones de Inroads");
        }

        // ------------------------------------------------------------------ tabla de nodos (RF-6): Insertar, Desplazar P.K. e Invertir

        static void TestEntryTable062c()
        {
            if (!Have062c("Eje1.EJE")) { Console.WriteLine("       (omitida: falta ITCP_PRUEBAS25\\ejes_062c\\Eje1.EJE)"); return; }
            var doc = EjeFile.Read(Pr062c("Eje1.EJE"));
            var axis = AxisEje.FromDocument(doc);
            // Invertir = AxisEdit.Reverse
            var t = AxisEntryTable.FromNodes(doc.Elements, 80, "Generica");
            t.Reverse();
            var exp = AxisEdit.Reverse(axis).ToNodes();
            CompareNodes062c("Invertir", t.Nodes(), exp, 1e-6, 1e-6, 1e-6, 1e-6);
            Check(Math.Abs(t.Rows[0].Pk - doc.Elements[0].Pk) < 1e-9, "Invertir conserva el PK inicial");
            t.Reverse();
            CompareNodes062c("Invertir dos veces", t.Nodes(), axis.ToNodes(), 1e-6, 1e-6, 1e-6, 1e-6);
            // Desplazar P.K. = AxisEdit.ShiftPk
            t = AxisEntryTable.FromNodes(doc.Elements, 80, "Generica");
            t.ShiftPk(1000);
            CompareNodes062c("Desplazar P.K.", t.Nodes(), AxisEdit.ShiftPk(axis, 1000).ToNodes(), 1e-6, 1e-6, 1e-6, 1e-6);
            // Insertar: un tramo al final; recta de 50 m y curva a derechas de R 200 y 30 m
            t = AxisEntryTable.FromNodes(doc.Elements, 80, "Generica");
            int n0 = t.Rows.Count;
            var last = t.Rows[n0 - 1];
            t.Append(0, 0, 50);
            t.Append(200, 0, 30);
            Check(t.Rows.Count == n0 + 2, "Insertar añade dos nodos");
            var l1 = t.Rows[n0];
            double az = AxisMath.GonToRad(last.Azimuth);
            Check(Math.Abs(l1.Pk - last.Pk - 50) < 1e-9 && Math.Abs(l1.X - (last.X + 50 * Math.Sin(az))) < 1e-9 && Math.Abs(l1.Y - (last.Y + 50 * Math.Cos(az))) < 1e-9, "la recta insertada");
            var end = t.Rows[n0 + 1];
            Check(Math.Abs(end.Pk - l1.Pk - 30) < 1e-9 && Math.Abs(AxisMath.DiffGon(end.Azimuth, l1.Azimuth) - AxisMath.RadToGon(30.0 / 200)) < 1e-9, "la curva insertada gira 30/200 rad a derechas");
            var ax2 = t.ToAxis("x");
            Check(ax2.Elements.Count == axis.Elements.Count + 2, "el eje con los tramos insertados");
            ExpectThrows062c(() => t.Append(0, 0, -1), "positiva", "Insertar con longitud negativa");
        }

        // ------------------------------------------------------------------ Paso 0 bis (T0): Solera y N4 en los seis formatos de el programa de referencia

        /// <summary>Compara nuestra salida de un .EJE con la de el programa de referencia (<c>cNM_*</c>) en un formato.</summary>
        static void CompareRefOutput062c(string eje, string prefix, AxisFormat f)
        {
            int n = Array.IndexOf(AxisFormats.All, f) + 1;
            var found = Directory.GetFiles(Path.Combine(Pruebas25Dir, "ejes_062c"), prefix + n + "_*");
            Check(found.Length == 1, "falta el fichero de el programa de referencia " + prefix + n + "_*");
            string oracleName = Path.GetFileName(found[0]);
            var doc = EjeFile.Read(Pr062c(eje));
            string got = WriteAs062c(doc, f, oracleName);
            string what = AxisFormats.Name(f) + " de " + eje + " frente a " + oracleName;
            if (f == AxisFormat.LandXml)
            {
                string oracle = File.ReadAllText(found[0]).Replace("\r\r\n", "\r\n");
                var ol = RoadText.SplitLines(oracle);
                // centro: el de el programa de referencia en la curva de R 1000 de Solera difiere 4,5e-5 m del calculado con el inicio y el azimut (el de su Tritón y el nuestro)
                CompareText062c(what, got, oracle, 1, i => i == 1 || i == 6, (i, k) => ol[i].Contains("tanLong") && Decimals062c(Tokens062c(ol[i])[k]) == 8 ? 1e-7 : ol[i].Contains("<Center>") ? 1e-4 : -1);
            }
            else if (f == AxisFormat.Inroads) CompareText062c(what, got, File.ReadAllText(found[0], RoadText.Latin1), 1, i => i == 0);
            else if (f == AxisFormat.Triton)
            {
                var lines = File.ReadAllLines(found[0]);
                CompareText062c(what, got, File.ReadAllText(found[0]), 1, null, (i, k) => Decimals062c(Tokens062c(lines[i])[k]) == 16 ? -2 : -1);
            }
            else CompareText062c(what, got, File.ReadAllText(found[0]));
        }

        static void TestRefMore062c()
        {
            if (!Have062c("Solera.EJE", "N4.EJE")) { Console.WriteLine("       (omitida: faltan Solera.EJE y N4.EJE del Paso 0 bis en ITCP_PRUEBAS25\\ejes_062c)"); return; }
            var errors = new List<string>();
            foreach (var axis in new[] { Tuple.Create("Solera.EJE", "c1"), Tuple.Create("N4.EJE", "c2") })
                foreach (var f in AxisFormats.All)
                {
                    try { CompareRefOutput062c(axis.Item1, axis.Item2, f); }
                    catch (Exception e) { errors.Add(e.Message); }
                }
            Check(errors.Count == 0, errors.Count + " diferencias:\n" + string.Join("\n", errors));
            // vueltas de el programa de referencia desde Topograph y Tritón (r14, r15, r24, r25): nuestra lectura de sus ficheros da los mismos nodos
            if (!Have062c("r14_sol.EJE", "r15_sol.EJE", "r24_n4.EJE", "r25_n4.EJE")) { Console.WriteLine("       (vueltas omitidas: faltan r14, r15, r24 y r25)"); return; }
            foreach (var v in new[] { Tuple.Create("c14_sol.TGH", "r14_sol.EJE", AxisFormat.Topograph), Tuple.Create("c15_sol.CL", "r15_sol.EJE", AxisFormat.Triton),
                                      Tuple.Create("c24_n4.TGH", "r24_n4.EJE", AxisFormat.Topograph), Tuple.Create("c25_n4.CL", "r25_n4.EJE", AxisFormat.Triton) })
            {
                var ours = AxisConverter.Read(Pr062c(v.Item1), v.Item3, 0);
                var t = Tol062c(v.Item3);
                CompareNodes062c("lectura de " + v.Item1 + " frente a " + v.Item2, ours.Elements, Nodes062c(v.Item2), t[0], t[1], t[2], t[3]);
            }
        }
    }
}
