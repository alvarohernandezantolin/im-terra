using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Guitarra definible en transversales (spec 035, RF-6, RF-9).</summary>
    static partial class Program
    {
        static TraDocument GuitarCrossDoc()
        {
            var doc = new TraDocument();
            var a = new TraProfile { Pk = 0 };
            a.Points.Add(new TraPoint { Offset = -6, Elevation = 10.5, Layer = "TN" }); a.Points.Add(new TraPoint { Offset = 0, Elevation = 10, Layer = "Eje" }); a.Points.Add(new TraPoint { Offset = 4, Elevation = 10.8, Layer = "TN" });
            var b = new TraProfile { Pk = 20 };
            b.Points.Add(new TraPoint { Offset = -5, Elevation = 11.25, Layer = "TN" }); b.Points.Add(new TraPoint { Offset = 0, Elevation = 11, Layer = "Eje" }); b.Points.Add(new TraPoint { Offset = 7, Elevation = 11.5, Layer = "AB" });
            doc.Profiles.Add(a); doc.Profiles.Add(b);
            return doc;
        }

        static bool SamePlan(DrawPlan x, DrawPlan y)
        {
            if (x.Count != y.Count) return false;
            for (int i = 0; i < x.Count; i++)
            {
                var p = x.Items[i]; var q = y.Items[i];
                if (p.Kind != q.Kind || p.Layer != q.Layer || p.Text != q.Text || p.Points.Count != q.Points.Count || Math.Abs(p.Height - q.Height) > 1e-12 || p.HJust != q.HJust || p.VJust != q.VJust) return false;
                for (int k = 0; k < p.Points.Count; k++) if (Math.Abs(p.Points[k].X - q.Points[k].X) > 1e-9 || Math.Abs(p.Points[k].Y - q.Points[k].Y) > 1e-9) return false;
            }
            return true;
        }

        /// <summary>T4.1 (RF-6, RF-9): la guitarra propia de transversales reproduce el dibujo de siempre y otras guitarras cambian las filas.</summary>
        static void TestGuitarCross()
        {
            var doc = GuitarCrossDoc();
            var org = new XYZ(0, 0, 0);
            var legacy = CrossDrawer.Build(doc, new CrossDrawOptions(), org, "T");
            var g = GuitarDefinition.Template("IMTerra-transversal").Clone(); g.Legacy = "";
            var o = new CrossDrawOptions { GuitarDef = g };
            Check(SamePlan(legacy, CrossDrawer.Build(doc, o, org, "T")), "la guitarra propia (distancias, cota de terreno, códigos) da el mismo plan que las filas fijas");
            // Otra guitarra: terreno y distancias, y un elemento de longitudinal que no se dibuja
            var g2 = new GuitarDefinition();
            g2.Elements.Add(GuitarDefinition.NewElement(GuitarElementType.Terrain)); g2.Elements.Add(GuitarDefinition.NewElement(GuitarElementType.Slopes)); g2.Elements.Add(GuitarDefinition.NewElement(GuitarElementType.Codes));
            var p2 = CrossDrawer.Build(doc, new CrossDrawOptions { GuitarDef = g2 }, org, "T");
            var titles = p2.OfKind(DrawKind.Text).Select(t => t.Text).ToList();
            Check(titles.Contains("Cotas de Terreno") && titles.Contains("Códigos") && !titles.Contains("Pendientes") && !titles.Contains("Distancias"), "filas de la guitarra elegida; las pendientes de longitudinal no se dibujan en un corte");
            Check(p2.Count < legacy.Count + 20 && p2.OnLayer("PERTRAN-GUITARRA").Count(p => p.Kind == DrawKind.Line) > 0, "se dibuja la guitarra");
            // Segundo terreno sin datos: la fila no se dibuja
            var dt = GuitarDefinition.Template("Doster");
            var p3 = CrossDrawer.Build(doc, new CrossDrawOptions { GuitarDef = dt }, org, "T");
            Check(p3.OfKind(DrawKind.Text).Count(t => t.Text == "Cotas de Terreno") == 2 && p3.OfKind(DrawKind.Text).Any(t => t.Text == "Distancias a Origen"), "Doster: dos filas de terreno con datos solo la primera");
            // Elementos de las opciones fijas ignorados con una guitarra elegida
            var p4 = CrossDrawer.Build(doc, new CrossDrawOptions { GuitarDef = g2, GuitarDistances = true }, org, "T");
            Check(!p4.OfKind(DrawKind.Text).Any(t => t.Text == "Distancias"), "con guitarra elegida no se usan las casillas de filas fijas");
        }

        /// <summary>T4.1 (RF-2): resolución de la guitarra elegida en un cuadro.</summary>
        static void TestGuitarResolve()
        {
            Check(GuitarFile.Resolve("") == null && GuitarFile.Resolve("  ") == null, "vacío = el dibujo de siempre");
            Check(GuitarFile.Resolve("IMTerra-longitudinal") == null && GuitarFile.Resolve("imterra-transversal") == null, "guitarras propias = el dibujo de siempre");
            var m = GuitarFile.Resolve(RefProgram.CodeLower);
            Check(m != null && m.Elements.Count == 7 && m.Legacy == "", "plantilla de referencia");
            m.Elements.Clear();
            Check(GuitarFile.Resolve(RefProgram.CodeLower).Elements.Count == 7, "la plantilla no se modifica por el uso");
            string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "r035.ITGTR");
            GuitarFile.Save(tmp, GuitarDefinition.Template("Doster"));
            Check(GuitarFile.Resolve(tmp).Elements.Count == 3, "fichero .ITGTR");
            System.IO.File.WriteAllText(tmp, "basura");
            Check(Throws(() => GuitarFile.Resolve(tmp)), "fichero ilegible: error claro");
            System.IO.File.Delete(tmp);
            Check(Throws(() => GuitarFile.Resolve(@"C:\no\existe.ITGTR")), "fichero inexistente");
        }

        /// <summary>T4.2 (RF-8): datos de la rasante para las filas de la guitarra.</summary>
        static void TestGuitarGrade()
        {
            var g = GradeCircAsym();
            var d = GuitarGrade.FromGrade(g, pk => 101.0, 0);
            Check(d.GradeSlopes.Count == 3 && d.GradeSlopes[0].D0 == 0 && d.GradeSlopes[0].D1 == 100 && Math.Abs(d.GradeSlopes[0].SlopePercent - 2) < 1e-9, "tres tramos rectos entre vértices; el primero al 2 %");
            Check(d.Marks.Any(m => Math.Abs(m - 75.001) < 0.002) && d.Marks.Any(m => Math.Abs(m - 124.999) < 0.002) && d.Marks.SequenceEqual(d.Marks.OrderBy(m => m)), "marcas en los vértices y en las tangencias, ordenadas");
            var slopes = GuitarRows.Compute(GuitarDefinition.NewElement(GuitarElementType.Slopes), d, null);
            Check(slopes.Count == 3 && slopes[0].Text == "i = 2.0000%  d = 100.000", "texto de la primera pendiente: " + slopes[0].Text);
            var cut = GuitarRows.Compute(GuitarDefinition.NewElement(GuitarElementType.CutRed), d, null);
            var fill = GuitarRows.Compute(GuitarDefinition.NewElement(GuitarElementType.FillRed), d, null);
            Check(cut.Count + fill.Count == d.Marks.Count && cut[0].Text == "1.000" && cut[0].D == 0, "rojas: en el PK 0 la rasante (100) queda por debajo del terreno (101): desmonte de 1");
            Check(GuitarGrade.FromGrade(g, null, 0).Terrain == null, "sin terreno no hay fila de rojas");
            var refData = GuitarDefinition.Template(RefProgram.CodeLower);
            var prof = GuitarGrade.ForProfile(refData);
            Check(prof.Active.Select(e => e.Type).SequenceEqual(new[] { GuitarElementType.Terrain, GuitarElementType.OriginDistance, GuitarElementType.PartialDistance }), "el perfil dibuja los elementos de terreno");
            Check(GuitarGrade.GradeElements(refData).Select(e => e.Type).SequenceEqual(new[] { GuitarElementType.Slopes, GuitarElementType.CutRed, GuitarElementType.FillRed, GuitarElementType.Grade }), "la rasante añade pendientes, rojas y rasante, en el orden de la guitarra");
            Check(refData.Active.Count() == 7, "la guitarra original no se modifica");
        }
    }
}
