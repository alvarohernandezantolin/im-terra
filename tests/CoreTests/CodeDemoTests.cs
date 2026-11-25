using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        class OracleLine { public string Layer, Type; public List<string> Vertices = new List<string>(); public double Elev; }
        class OracleInsert { public string Layer, Block, Pt, Scale; }

        /// <summary>Lee un volcado de entidades de el programa de referencia (<c>salida_*.txt</c>): polilíneas con sus vértices e inserciones de bloque.</summary>
        static void ReadOracleDump(string file, List<OracleLine> lines, List<OracleInsert> inserts)
        {
            OracleLine cur = null;
            foreach (string raw in File.ReadAllLines(file))
            {
                string l = raw.TrimEnd();
                if (l.Length == 0) continue;
                if (l.StartsWith("    v "))
                {
                    var m = Regex.Match(l, @"\(([^,]+),([^,]+),([^)]+)\)");
                    cur.Vertices.Add(Num(m.Groups[1].Value) + "," + Num(m.Groups[2].Value) + "," + Num(m.Groups[3].Value));
                    continue;
                }
                var h = Regex.Match(l, @"^\S+ (\S+) capa=(\S+)");
                if (!h.Success) continue;
                string type = h.Groups[1].Value, layer = h.Groups[2].Value;
                if (type == "POLYLINE") { cur = new OracleLine { Layer = layer, Type = type }; lines.Add(cur); }
                else if (type == "LWPOLYLINE")
                {
                    cur = new OracleLine { Layer = layer, Type = type };
                    cur.Elev = double.Parse(Regex.Match(l, @"elev=(\S+)").Groups[1].Value, CultureInfo.InvariantCulture);
                    foreach (Match v in Regex.Matches(l, @"\(([^,\s]+),([^\s]+) b="))
                        cur.Vertices.Add(Num(v.Groups[1].Value) + "," + Num(v.Groups[2].Value) + "," + N(cur.Elev));
                    lines.Add(cur);
                }
                else if (type == "INSERT")
                {
                    var pt = Regex.Match(l, @"pt=\(([^,]+),([^,]+),([^)]+)\)");
                    inserts.Add(new OracleInsert
                    {
                        Layer = layer, Block = Regex.Match(l, @"bloque=(\S+)").Groups[1].Value,
                        Pt = Num(pt.Groups[1].Value) + "," + Num(pt.Groups[2].Value) + "," + Num(pt.Groups[3].Value), Scale = Num(Regex.Match(l, @"esc=(\S+)").Groups[1].Value)
                    });
                }
            }
        }

        static string Num(string s) => N(double.Parse(s, CultureInfo.InvariantCulture));

        /// <summary>Spec 010, criterio 1: Demo1.pun con REF.BDC da las mismas entidades que el programa de referencia (6 polilíneas y 4 bloques, vértice a vértice).</summary>
        static void TestCodeDemo1()
        {
            string dir = Pruebas25("codigos010");
            string pun = Path.Combine(Pruebas25("ejemplos_copia"), @"Ejemplo01\Demo1.pun");
            var lines = PointFile.ReadLines(pun);
            var pts = PointFile.Parse(lines, PointFile.Guess(lines), null);
            Check(pts.Count == 101, "Demo1.pun: " + pts.Count + " puntos");
            var table = BdcFile.Read(Path.Combine(dir, "bdc", "es_REF.BDC")).Entries;

            var ol = new List<OracleLine>(); var oi = new List<OracleInsert>();
            ReadOracleDump(Path.Combine(dir, "salida_12_demo1.txt"), ol, oi);
            Check(ol.Count == 6 && oi.Count == 4, "oráculo: " + ol.Count + " polilíneas y " + oi.Count + " bloques");

            var plan = CodePlanner.Build(pts, table, new CodePlanOptions());
            Check(plan.Lines.Count == 6 && plan.Symbols.Count == 4, "IM-Terra: " + plan.Lines.Count + " líneas y " + plan.Symbols.Count + " símbolos");

            // Líneas: capa, tipo (LWPOLYLINE con elevación si Z constante; polilínea 3D si no) y vértices
            Func<CodeLine, string> txt = l => l.Entry.Layer + "|" + (l.ConstantZ ? "LW" : "3D") + "|" + string.Join(";", l.Vertices.Select(v => N(v.X) + "," + N(v.Y) + "," + N(v.Z)));
            var got = plan.Lines.Select(txt).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var exp = ol.Select(o => o.Layer + "|" + (o.Type == "LWPOLYLINE" ? "LW" : "3D") + "|" + string.Join(";", o.Vertices)).OrderBy(x => x, StringComparer.Ordinal).ToList();
            Check(got.SequenceEqual(exp), "líneas distintas de el programa de referencia:\n  IM-Terra:\n   " + string.Join("\n   ", got) + "\n  el programa de referencia:\n   " + string.Join("\n   ", exp));

            // Bloques: capa, nombre, punto de inserción y escala
            var gs = plan.Symbols.Select(s => s.Entry.Layer + "|" + s.Entry.Element + "|" + N(s.Point.X) + "," + N(s.Point.Y) + "," + N(s.Point.Z) + "|" + N(s.Scale)).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var es = oi.Select(i => i.Layer + "|" + i.Block + "|" + i.Pt + "|" + i.Scale).OrderBy(x => x, StringComparer.Ordinal).ToList();
            Check(gs.SequenceEqual(es), "bloques distintos de el programa de referencia:\n  IM-Terra: " + string.Join(" ; ", gs) + "\n  el programa de referencia:   " + string.Join(" ; ", es));

            // Informe: los códigos sin definición de Demo1 (ALB, BMU, AES, PTE, LTE, CMI, LEL)
            var sin = plan.Report.Unknown.Select(u => u.Code).OrderBy(x => x, StringComparer.Ordinal).ToList();
            Check(sin.SequenceEqual(new[] { "AES", "ALB", "BMU", "CMI", "LEL", "LTE", "PTE" }), "sin definición: " + string.Join(",", sin));
        }
    }
}
