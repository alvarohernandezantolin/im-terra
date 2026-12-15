using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Disposición de la guitarra (spec 035, RF-5) frente al volcado de la guitarra <c>REF</c> de el programa de referencia.</summary>
    static partial class Program
    {
        /// <summary>Tramos de pendiente del volcado (centro del texto, ordenados) como datos de la rasante.</summary>
        static List<GuitarSlopeSpan> OracleSlopeSpans(List<OracleText> txt)
        {
            var inv = CultureInfo.InvariantCulture;
            var sl = txt.Where(t => t.Layer == "PERLONG-GUIT-LINEA" && t.Text.StartsWith("i = ")).ToList();
            Func<OracleText, double> centre = t => (t.Rot > 1 ? t.X : t.X11) - GuitX0;
            var res = new List<GuitarSlopeSpan>(); double acc = 0;
            foreach (var t in sl.OrderBy(centre))
            {
                double d = double.Parse(t.Text.Substring(t.Text.IndexOf("d = ") + 4), inv), i = double.Parse(t.Text.Substring(4, t.Text.IndexOf('%') - 4), inv);
                res.Add(new GuitarSlopeSpan { D0 = acc, D1 = acc + d, SlopePercent = i }); acc += d;
            }
            return res;
        }

        /// <summary>T3.1 (RF-5): rayas, marcas, textos y títulos de la guitarra REF iguales a los de el programa de referencia.</summary>
        static void TestGuitarLayout()
        {
            var txt = LoadGuitarOracle();
            if (txt == null) { Console.WriteLine("  (sin el volcado de la guitarra REF: se omite)"); return; }
            var inv = CultureInfo.InvariantCulture;
            List<OracleText> origin, terrain, grade;
            var data = OracleData(txt, out origin, out terrain, out grade);
            data.GradeSlopes = OracleSlopeSpans(txt);
            var res = GuitarLayout.Build(GuitarDefinition.Template("REF"), data, 557.652, 136.584, new GuitarLayoutOptions());
            var plan = res.Plan;
            Check(Math.Abs(res.BottomY - 34.584) < 1e-9 && Math.Abs(res.Height - 102) < 1e-9, "altura de la guitarra: 6 + 6·16 = " + res.Height);

            // Rayas de la capa GUIT-LINEA: siete horizontales
            var lines = plan.OnLayer("PERLONG-GUIT-LINEA").Where(p => p.Kind == DrawKind.Line).ToList();
            Check(lines.Count == 7 && lines.All(l => Math.Abs(l.Points[0].X - 556.652) < 0.001 && Math.Abs(l.Points[1].X - 914.984) < 0.001 && l.Points[0].Y == l.Points[1].Y), "siete rayas horizontales");
            Check(lines.Select(l => Math.Round(l.Points[0].Y, 3)).OrderBy(y => y).SequenceEqual(new[] { 34.584, 50.584, 66.584, 82.584, 98.584, 114.584, 130.584 }), "ordenadas de las rayas");

            // Marcas: 386 como en el volcado (6 filas × 63 y 8 de las pendientes)
            var ticks = plan.OnLayer("PERLONG-GUIT-LINEASEP").Where(p => p.Kind == DrawKind.Line).ToList();
            Check(ticks.Count == 386, "386 marcas: " + ticks.Count);
            Check(ticks.Count(t => Math.Abs((t.Points[0].Y + t.Points[1].Y) / 2 - 130.584) < 1e-6) == 8 && ticks.Count(t => Math.Abs((t.Points[0].Y + t.Points[1].Y) / 2 - 34.584) < 1e-6) == 63, "8 marcas en las pendientes y 63 en la fila inferior");
            Check(ticks.Where(t => Math.Abs((t.Points[0].Y + t.Points[1].Y) / 2 - 98.584) < 1e-6).Select(t => Math.Round(t.Points[0].X, 3)).Distinct().Count() == 48, "48 abscisas distintas por fila");

            // Textos de las filas con marcas: mismos textos (≤ 1,1 mm) y misma alineación (≤ 2 mm) que el programa de referencia
            var mine = plan.OfKind(DrawKind.Text).ToList();
            var oracle = txt.Where(t => t.Layer.StartsWith("PERLONG-GUIT") && !t.Text.StartsWith("i = ")).ToList();
            Check(mine.Count(t => t.Layer == "PERLONG-GUIT-LINEASEP") == 305 && oracle.Count(t => t.Layer == "PERLONG-GUIT-LINEASEP") == 305, "305 textos en la capa LINEASEP (299 de filas + 6 títulos): " + mine.Count(t => t.Layer == "PERLONG-GUIT-LINEASEP"));
            int unmatched = 0;
            foreach (int row in new[] { 0, 1, 2, 3 })
                foreach (var o in oracle.Where(t => char.IsDigit(t.Text[0]) && OracleRow(t) == row))
                {
                    var m = mine.FirstOrDefault(p => p.Rotation > 1 && Math.Abs(p.Points[1].X - o.X11) < 0.002 && Math.Abs(p.Points[1].Y - o.Y11) < 0.01
                        && Math.Abs(double.Parse(p.Text, inv) - double.Parse(o.Text, inv)) < 0.0011 && Math.Abs(p.Height - o.H) < 1e-9);
                    if (m == null) { unmatched++; if (unmatched < 4) Console.WriteLine("    sin pareja: fila " + row + " " + o.Text + " en " + o.X11 + "," + o.Y11); }
                }
            Check(unmatched == 0, "los textos de parciales, distancias, terreno y rasante coinciden en posición y valor (" + unmatched + " sin pareja)");
            var redsMine = mine.Where(p => p.Rotation > 1 && (Math.Abs(p.Points[1].Y - 113.584) < 0.01 || Math.Abs(p.Points[1].Y - 129.584) < 0.01)).ToList();
            Check(redsMine.Count == 63, "63 rojas (terraplén + desmonte): " + redsMine.Count);

            // Títulos
            foreach (var o in oracle.Where(t => !char.IsDigit(t.Text[0])))
            {
                var m = mine.FirstOrDefault(p => p.Text == o.Text && Math.Abs(p.Points[0].X - o.X) < 0.002 && Math.Abs(p.Points[0].Y - o.Y) < 0.002 && Math.Abs(p.Height - 3) < 1e-9);
                Check(m != null, "título «" + o.Text + "» en " + o.X + "," + o.Y);
            }
            Check(mine.Any(p => p.Text == "Pendientes" && p.Layer == "PERLONG-GUIT-LINEA" && Math.Abs(p.Points[0].Y - 133.193) < 0.002), "título de las pendientes en la capa de las rayas, a 133,193");

            // Pendientes: texto, orientación y alineación
            var slopesO = txt.Where(t => t.Layer == "PERLONG-GUIT-LINEA" && t.Text.StartsWith("i = ")).ToList();
            var slopesM = mine.Where(p => p.Text.StartsWith("i = ")).ToList();
            Check(slopesM.Count == 6 && slopesM.All(p => p.Layer == "PERLONG-GUIT-LINEA"), "seis pendientes en la capa de las rayas");
            foreach (var o in slopesO)
            {
                var m = slopesM.FirstOrDefault(p => p.Text == o.Text);
                bool ok = m != null && (m.Rotation > 1) == (o.Rot > 1) && Math.Abs(m.Points[1].X - o.X11) < 0.01 + (o.Rot > 1 ? 1.01 : 0) && Math.Abs(m.Points[1].Y - o.Y11) < 0.01 && Math.Abs(m.Height - 2) < 1e-9;
                Check(ok, "pendiente «" + o.Text + "»: orientación y alineación (" + (m == null ? "no está" : m.Rotation.ToString("0.00") + " " + m.Points[1].X + "," + m.Points[1].Y + " frente a " + o.Rot.ToString("0.00") + " " + o.X11 + "," + o.Y11) + ")");
            }
        }

        /// <summary>T3.1 (RF-5): casos límite de la disposición.</summary>
        static void TestGuitarLayoutLimits()
        {
            var empty = GuitarLayout.Build(new GuitarDefinition(), new GuitarData(), 0, 0, null);
            Check(empty.Plan.Count == 0 && empty.Height == 0, "guitarra sin elementos: sin primitivas");
            var g = GuitarDefinition.Template("simple");
            var d = new GuitarData { Marks = { 0, 10, 20 }, Terrain = new GuitarLine().Add(0, 5).Add(20, 6) };
            var r = GuitarLayout.Build(g, d, 100, 50, null);
            Check(r.Height == 48 && r.BottomY == 2, "tres filas de 16: " + r.Height);
            Check(r.Plan.OfKind(DrawKind.Text).Count(p => p.Text == "Cotas de Terreno") == 1 && r.Plan.OfKind(DrawKind.Text).Count(p => p.Text == "Distancias Parciales") == 1, "títulos de las tres filas");
            g.Elements[1].Enabled = false;
            Check(GuitarLayout.Build(g, d, 100, 50, null).Height == 32, "un elemento desactivado no ocupa fila");
            var refData = GuitarLayout.Build(GuitarDefinition.Template("REF"), d, 0, 0, null);
            Check(refData.Warnings.Count >= 3 && refData.Plan.OfKind(DrawKind.Text).Any(p => p.Text == "Cotas de Rasante"), "sin rasante: avisos y filas con su título");
            var o = new GuitarLayoutOptions { OverlapControl = 5 };
            var dd = new GuitarData { Marks = { 0, 1, 2, 10 }, Terrain = new GuitarLine().Add(0, 5).Add(10, 6) };
            var gt = new GuitarDefinition(); gt.Elements.Add(GuitarDefinition.NewElement(GuitarElementType.Terrain));
            Check(GuitarLayout.Build(gt, dd, 0, 0, o).Plan.OfKind(DrawKind.Text).Count(p => p.Rotation > 1) == 2, "el control de solapes omite los textos que se pisan");
            gt.Elements.Add(new GuitarElement { Type = GuitarElementType.Unsupported, Title = "Apoyos" });
            Check(GuitarLayout.Build(gt, dd, 0, 0, null).Height == 16, "elemento no soportado: sin fila");
        }
    }
}
