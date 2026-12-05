using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de la edición y del .EJE del eje en planta (spec 006a, RF-5 y RF-7).</summary>
    static partial class Program
    {
        static bool SameAxis(PlanAxis a, PlanAxis b, double tol)
        {
            if (a.Elements.Count != b.Elements.Count) return false;
            for (int i = 0; i < a.Elements.Count; i++)
            {
                var x = a.Elements[i]; var y = b.Elements[i];
                if (x.Kind != y.Kind || !Near(x.Pk, y.Pk, tol) || !Near(x.X, y.X, tol) || !Near(x.Y, y.Y, tol) || !Near(x.Length, y.Length, tol)
                    || Math.Abs(AxisMath.DiffGon(x.Azimuth, y.Azimuth)) > tol || !Near(x.Radius, y.Radius, tol)) return false;
            }
            return true;
        }

        /// <summary>T3 (RF-5): invertir, desplazar el PK y recortar.</summary>
        static void TestAxisEdit()
        {
            var a = OracleAxis();
            var r = AxisEdit.Reverse(a);
            double ex, ey; a.EndPoint(out ex, out ey);
            Check(r.Elements.Count == a.Elements.Count && Near(r.Elements[0].X, ex, 1e-9) && Near(r.Elements[0].Y, ey, 1e-9) && Near(r.StartPk, a.StartPk, 1e-9) && Near(r.Length, a.Length, 1e-9),
                "invertir: empieza donde acababa, mismo PK inicial y longitud");
            Check(Near(r.Elements[0].Azimuth, 300, 1e-6) && Near(r.Elements[1].Radius, -200, 1e-6) && Near(r.Elements[3].Radius, 200, 1e-6), "invertir: azimut +200 y radio con el signo cambiado");
            Check(SameAxis(AxisEdit.Reverse(r), a, 1e-7), "invertir dos veces = original");
            // el eje invertido pasa por los mismos puntos: PK de un punto del original → longitud - PK relativo
            var p = AxisQuery.PointAt(a, a.StartPk + 120);
            var q = AxisQuery.Project(r, p.X, p.Y);
            Check(Near(q.Pk, r.StartPk + a.Length - 120, 1e-6) && Near(q.Offset, 0, 1e-6), "invertir: un punto del eje conserva su posición");

            var s = AxisEdit.ShiftPk(a, -1000);
            Check(Near(s.StartPk, 0, 1e-12) && Near(s.EndPk, a.Length, 1e-9) && Near(s.Elements[2].X, a.Elements[2].X, 1e-12), "desplazar el PK -1000: geometría igual");

            var t = AxisEdit.Trim(a, 1100, 1250);
            Check(Near(t.StartPk, 1100, 1e-9) && Near(t.EndPk, 1250, 1e-9) && Near(t.Length, 150, 1e-9), "recortar: PK conservados y longitud 150");
            var p2 = AxisQuery.PointAt(t, 1200); var p3 = AxisQuery.PointAt(a, 1200);
            Check(Near(p2.X, p3.X, 1e-7) && Near(p2.Y, p3.Y, 1e-7) && Near(p2.Azimuth, p3.Azimuth, 1e-7) && Near(p2.Radius, p3.Radius, 1e-9), "recortar conserva la geometría");
            var p4 = AxisQuery.PointAt(t, 1100); var p5 = AxisQuery.PointAt(a, 1100);
            Check(Near(p4.X, p5.X, 1e-7) && Near(p4.Azimuth, p5.Azimuth, 1e-7) && t.Elements[0].Kind == AxisKind.Arc && Near(t.Elements[0].Radius, -200, 1e-6), "recortar parte un arco por la mitad");
            var whole = AxisEdit.Trim(a, a.StartPk, a.EndPk);
            Check(SameAxis(whole, a, 1e-7), "recortar al intervalo completo = original");

            bool bad = false; try { AxisEdit.Trim(a, 0, 100); } catch (ArgumentException) { bad = true; }
            Check(bad, "recorte fuera del eje: error");
            bad = false; try { AxisEdit.Trim(a, 1100, 1100); } catch (ArgumentException) { bad = true; }
            Check(bad, "recorte de longitud nula: error");
        }

        /// <summary>T4 (RF-7): exportar e importar el .EJE.</summary>
        static void TestAxisEje()
        {
            var a = AxisFrom(new[] { 0.0, 100, 150, 150 }, new[] { 0.0, 0, 50, 150 }, new[] { 0.0, 0.41421356, 0, 0 });
            var doc = AxisEje.ToDocument(a);
            Check(doc.HasHeader && doc.Norm == "Generica" && doc.Speed == 80 && doc.Elements.Count == 4 && doc.Extra == "0", "documento .EJE: cabecera y 4 nodos");
            string text = AxisEje.ToText(a);
            Check(text.StartsWith("* Generica   80.000 0\r\n\r\n") && text.EndsWith("\r\n"), "texto .EJE: cabecera «* Generica   80.000 0»");
            if (Pruebas25Dir != null && !Skip25)
            {
                string oracle = File.ReadAllText(Pruebas25(@"eje006\recta_arco_recta.EJE"));
                var ol = oracle.Split(new[] { "\r\n" }, StringSplitOptions.None); var gl = text.Split(new[] { "\r\n" }, StringSplitOptions.None);
                Check(ol.Length == gl.Length && ol.Select(l => l.Length).SequenceEqual(gl.Select(l => l.Length)) && ol[0] == gl[0], "mismas líneas, anchos y cabecera que recta_arco_recta.EJE");
                var c = OracleAxis().Clone(); var cs = AxisEdit.ShiftPk(c, -1000);
                string t2 = AxisEje.ToText(cs);
                var o2 = File.ReadAllText(Pruebas25(@"eje006\rectas_curvas.EJE")).Split(new[] { "\r\n" }, StringSplitOptions.None); var g2 = t2.Split(new[] { "\r\n" }, StringSplitOptions.None);
                Check(o2.Length == g2.Length && o2.Select(l => l.Length).SequenceEqual(g2.Select(l => l.Length)), "mismas líneas y anchos que rectas_curvas.EJE");
                // Eje1.EJE (6 rectas) se lee como eje y se reescribe con los mismos nodos
                var e1 = EjeFile.Read(Pruebas25(@"Eje1.EJE"));
                var ax = AxisEje.FromDocument(e1);
                var back = AxisEje.ToDocument(ax);
                bool same = back.Elements.Count == e1.Elements.Count;
                for (int i = 0; same && i < e1.Elements.Count; i++)
                {
                    var g = back.Elements[i]; var o = e1.Elements[i];
                    same = Near(g.Pk, o.Pk, 1e-6) && Near(g.X, o.X, 1e-5) && Near(g.Y, o.Y, 1e-5) && Math.Abs(AxisMath.DiffGon(g.Azimuth, o.Azimuth)) < 1e-6 && Near(g.Radius, o.Radius, 1e-9);
                }
                Check(same, "Eje1.EJE: lectura como eje y reescritura con los mismos nodos");
            }

            // ida y vuelta: eje → .EJE → eje
            var rt = AxisEje.FromDocument(EjeFile.Parse(text, "ida.EJE"));
            Check(SameAxis(rt, a, 1e-6) && rt.Name == "ida" && rt.Category == "Generica" && rt.Speed == 80 && rt.Issues.Count == 0, "ida y vuelta eje → .EJE → eje");
            // categoría con espacios
            var cat = a.Clone(); cat.Category = "Carretera general"; cat.Speed = 100;
            Check(AxisEje.ToText(cat).StartsWith("* Carretera_general  100.000 0"), "categoría con espacios: «_» en la cabecera");

            // clotoide entre dos curvas del mismo radio: rechazo con mensaje (la de radios distintos se admite desde la 057)
            string clo = "* Generica 80.000 0\r\n\r\n 0.0 0.0 0.0 100.0 0.0 100.0\r\n 50.0 50.0 0.0 100.0 80.0 100.0\r\n 80.0 80.0 0.0 100.0 0.0 0.0\r\n";
            bool bad = false; string msg = "";
            try { AxisEje.FromDocument(EjeFile.Parse(clo, "c.EJE")); } catch (ArgumentException e) { bad = true; msg = e.Message; }
            Check(bad && msg.Contains("clotoide entre dos curvas"), "un .EJE con una clotoide entre curvas se rechaza: " + msg);
            bad = false; try { AxisEje.FromDocument(EjeFile.Parse("* Generica 80.000 0\r\n\r\n 0.0 0.0 0.0 100.0 0.0 0.0\r\n", "u.EJE")); } catch (ArgumentException) { bad = true; }
            Check(bad, "un solo nodo: error");
            // escritura en disco: no sobrescribe sin permiso
            string path = Path.Combine(_out, "eje006_a.EJE");
            if (File.Exists(path)) File.Delete(path);
            AxisEje.Write(a, path, false);
            bad = false; try { AxisEje.Write(a, path, false); } catch (Exception) { bad = true; }
            Check(bad && File.ReadAllText(path) == text.Replace("\r\n", "\r\n"), "escritura al disco y sin sobrescribir");
            Check(SameAxis(AxisEje.Read(path), a, 1e-6), "lectura desde disco");
        }
    }
}

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>T5 (RF-10): suma de control de los vértices.</summary>
        static void TestAxisChecksum()
        {
            var x = new[] { 0.0, 100, 150, 150 }; var y = new[] { 0.0, 0, 50, 150 }; var b = new[] { 0.0, 0.41421356, 0, 0 };
            string s = AxisChecksum.Compute(x, y, b);
            Check(s.Length == 16 && s == AxisChecksum.Compute(x, y, b), "suma de control estable (16 hex)");
            Check(s == AxisChecksum.Compute(new[] { 0.0, 100, 150, 150.0000000001 }, y, b), "insensible a ruido por debajo de 1e-6");
            Check(s != AxisChecksum.Compute(new[] { 0.0, 100, 150, 150.001 }, y, b), "cambia al mover un vértice 1 mm");
            Check(s != AxisChecksum.Compute(x, y, new[] { 0.0, 0.4, 0, 0 }), "cambia al cambiar un bulge");
            Check(AxisChecksum.Compute(new[] { -0.0000001, 1 }, new[] { 0.0, 1 }, null) == AxisChecksum.Compute(new[] { 0.0, 1 }, new[] { 0.0, 1 }, null), "el cero negativo no cambia la suma");
        }
    }
}
