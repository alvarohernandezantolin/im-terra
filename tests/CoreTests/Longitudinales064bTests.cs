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
        // Pruebas de la spec 064b (Longitudinales ▸ perfil dibujado) con los oráculos de el programa de referencia de ITCP_PRUEBAS25\longitudinales_064b\ (§85):
        // el perfil simple de Solera.LON que dibujó el programa de referencia (paso0_064b.dxf) tiene x = 468962,697 + PK e y = 4169442,89 + (cota − 1232,50)·10.

        static readonly CultureInfo Inv064b = CultureInfo.InvariantCulture;
        static string Pr064b(string name) { return Pruebas25Dir == null ? null : Path.Combine(Pruebas25Dir, "longitudinales_064b", name); }
        static bool Have064b(params string[] names) { return Pruebas25Dir != null && names.All(n => File.Exists(Pr064b(n))); }
        static void Skip064b() { Console.WriteLine("       (omitida: faltan los oráculos de ITCP_PRUEBAS25\\longitudinales_064b)"); }

        static ProfileFrame Frame064b() { return new ProfileFrame { OriginX = 468962.697, OriginY = 4169442.89, Datum = 1232.5, Exaggeration = 10, Pk0 = 0 }; }

        static void TestProfileLink064b()
        {
            var l = new ProfileLink
            {
                Name = "Solera", LonPath = @"C:\a b\Solera.LON", AxisPath = @"C:\x\Solera.EJE", SurfacePath = "", Frame = Frame064b(), Length = 358.332,
                OptionsXml = "<LongProfileOptions>\r\n  <Exaggeration>10</Exaggeration>\r\n</LongProfileOptions>"
            };
            l.Base.AddRange(new[] { "1A2", "1A3", "FF0" });
            l.Extras.Add(new ProfileLinkExtra { Kind = "TERRENO", Name = "Cota B", Handles = new List<string> { "2B0" } });
            l.Extras.Add(new ProfileLinkExtra { Kind = "ROTULO", Name = "", Handles = new List<string> { "2C0", "2C1" } });
            var b = ProfileLink.Parse(l.ToText());
            Check(b.Name == "Solera" && b.LonPath == l.LonPath && b.AxisPath == l.AxisPath && b.SurfacePath == "" && Math.Abs(b.Length - 358.332) < 1e-9, "datos generales");
            Check(Math.Abs(b.Frame.OriginX - 468962.697) < 1e-9 && Math.Abs(b.Frame.OriginY - 4169442.89) < 1e-9 && b.Frame.Datum == 1232.5 && b.Frame.Exaggeration == 10, "marco");
            Check(b.OptionsXml == l.OptionsXml, "opciones en XML con saltos de línea");
            Check(b.Base.SequenceEqual(l.Base) && b.Extras.Count == 2 && b.Extras[0].Kind == "TERRENO" && b.Extras[0].Name == "Cota B" && b.Extras[1].Handles.Count == 2, "manejadores");
            Check(b.AllHandles().Count() == 6, "todos los manejadores: " + b.AllHandles().Count());
        }

        static void TestProfileProperties064b()
        {
            if (!Have064b("Solera.LON")) { Skip064b(); return; }
            var p = ProfileTools.Properties(LonFile.Read(Pr064b("Solera.LON")).Points);
            Func<double, string> F = v => v.ToString("0.000", Inv064b);
            Check(F(p.PkStart) == "0.000" && F(p.PkEnd) == "358.332" && F(p.Length) == "358.332", "PK: " + F(p.PkStart) + " " + F(p.PkEnd) + " " + F(p.Length));
            Check(F(p.ZStart) == "1234.047" && F(p.ZEnd) == "1234.412" && F(p.ZMin) == "1232.863" && F(p.ZMax) == "1235.102", "cotas: " + F(p.ZStart) + " " + F(p.ZEnd) + " " + F(p.ZMin) + " " + F(p.ZMax));
            // el programa de referencia da 1233,982: la media es (mín + máx)/2 = 1233,9825
            Check(Math.Abs(p.ZMean - 1233.9825) < 1e-9, "media (mín + máx)/2: " + p.ZMean);
        }

        static List<PointRecord> Points064b()
        {
            return File.ReadAllLines(Pr064b("puntos_regresion2.txt")).Where(l => l.Trim().Length > 0)
                .Select(l => l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                .Select(t => new PointRecord { Name = t[0], Code = t[1], X = double.Parse(t[2], Inv064b), Y = double.Parse(t[3], Inv064b), Z = double.Parse(t[4], Inv064b) })
                .ToList();
        }

        static void TestProjectPoints064b()
        {
            if (!Have064b("Solera.EJE", "puntos_regresion2.txt")) { Skip064b(); return; }
            var axis = AxisEje.Read(Pr064b("Solera.EJE"));
            // Los textos de las 14 MLEADER que dibujó el programa de referencia (número, D:desplazamiento, código, Z:cota)
            string[] want =
            {
                "101|D:-1.201|R1|Z:1230.120", "102|D:0.800|R2|Z:1230.420", "103|D:2.400|R3|Z:1230.710", "104|D:2.600|FUERA|Z:1230.800",
                "105|D:-2.400|R4|Z:1230.380", "106|D:4.000|FUERA|Z:1231.160", "107|D:0.500|CERO|Z:0.000", "108|D:-0.400|R5|Z:1231.060",
                "109|D:-1.000|R6a|Z:1231.160", "110|D:1.000|R6b|Z:1231.360", "111|D:1.700|R7|Z:1231.610", "112|D:-2.000|R8|Z:1231.400",
                "113|D:0.300|R9|Z:1231.850", "114|D:-0.700|R10|Z:1232.010"
            };
            var o = new ProfilePointsOptions { Number = true, Offset = true, Elevation = true, Code = true };
            var marks = ProfileTools.ProjectPoints(axis, Frame064b(), 358.332, Points064b(), o);
            Check(marks.Count == 14, marks.Count + " marcas");
            int bad = 0; string first = null;
            for (int i = 0; i < Math.Min(14, marks.Count); i++)
            {
                var w = want[i].Split('|'); var g = marks[i].Text.Split(new[] { "\\P" }, StringSplitOptions.None);
                bool ok = g.Length == 4 && g[0] == w[0] && g[2] == w[2] && g[1].StartsWith("D:") && g[3].StartsWith("Z:")
                    && Math.Abs(double.Parse(g[1].Substring(2), Inv064b) - double.Parse(w[1].Substring(2), Inv064b)) <= 0.0011
                    && Math.Abs(double.Parse(g[3].Substring(2), Inv064b) - double.Parse(w[3].Substring(2), Inv064b)) <= 0.0011;
                if (!ok) { bad++; if (first == null) first = marks[i].Text + " en lugar de " + want[i]; }
            }
            Check(bad == 0, bad + " textos distintos; " + first);
            // La flecha del 101, como la MLEADER de el programa de referencia: (468974,697; 4169419,09)
            var m = marks[0];
            Check(Math.Abs(m.X - 468974.6972763888) < 0.002 && Math.Abs(m.Y - 4169419.09) < 0.002, "flecha del 101: " + m.X + " " + m.Y);
            // Exteriores: con las cotas por debajo del plano de comparación (1232,50) los 14 lo son, como en el programa de referencia (P-5)
            Check(marks.All(k => k.Exterior), "los 14 por debajo del plano de comparación son exteriores");
            var hi = Frame064b(); hi.Datum = 1200;
            Check(ProfileTools.ProjectPoints(axis, hi, 358.332, Points064b(), o).Count(k => k.Exterior) == 1, "con plano 1200, solo el de cota 0 es exterior");
            // Solo número y cota
            var o2 = new ProfilePointsOptions { Number = true, Offset = false, Elevation = true, Code = false };
            Check(ProfileTools.ProjectPoints(axis, Frame064b(), 358.332, Points064b(), o2)[0].Text == "101\\PZ:1230.120", "texto con número y cota");
        }

        static void TestProjectPolyline064b()
        {
            if (!Have064b("Solera.EJE", "polilinea3d.txt")) { Skip064b(); return; }
            var axis = AxisEje.Read(Pr064b("Solera.EJE"));
            var verts = File.ReadAllLines(Pr064b("polilinea3d.txt")).Where(l => l.Trim().Length > 0)
                .Select(l => l.Split(',')).Select(t => new XYZ(double.Parse(t[0], Inv064b), double.Parse(t[1], Inv064b), double.Parse(t[2], Inv064b))).ToList();
            var got = ProfileTools.ProjectPolyline(axis, Frame064b(), 358.332, verts);
            var want = new[] { new XYZ(468992.6973325604, 4169470.89, 0), new XYZ(469012.696751269, 4169472.89, 0), new XYZ(469032.6971483721, 4169474.89, 0), new XYZ(469052.6968863015, 4169476.89, 0) };
            Check(got.Count == 4 && got.Zip(want, (g, w) => Math.Abs(g.X - w.X) < 0.002 && Math.Abs(g.Y - w.Y) < 0.002).All(b => b),
                "la POLYLINE _Alzado de el programa de referencia: " + string.Join(" ", got.Select(g => g.X.ToString("0.000", Inv064b) + "," + g.Y.ToString("0.000", Inv064b))));
        }

        static void TestPlanPoints064b()
        {
            if (!Have064b("Solera.EJE", "Solera.LON")) { Skip064b(); return; }
            var axis = AxisEje.Read(Pr064b("Solera.EJE"));
            // Los dos círculos del perfil → las filas del listado «Puntos» y los bloques en planta
            var a = ProfileTools.PlanPoint(axis, Frame064b(), 469029.422, 4169453.610000001);
            var b = ProfileTools.PlanPoint(axis, Frame064b(), 469173.9749460306, 4169458.918417843);
            Check(Math.Abs(a.Pk - 66.725) < 0.0006 && Math.Abs(a.X - 468430.132196149) < 0.002 && Math.Abs(a.Y - 4169302.632075065) < 0.002 && Math.Abs(a.Z - 1233.572) < 0.0006,
                "PK 66,725: " + a.Pk + " " + a.X + " " + a.Y + " " + a.Z);
            Check(Math.Abs(b.Pk - 211.278) < 0.0006 && Math.Abs(b.X - 468507.2881229341) < 0.002 && Math.Abs(b.Y - 4169419.45208908) < 0.002 && Math.Abs(b.Z - 1234.102841784293) < 0.0006,
                "PK 211,278: " + b.Pk + " " + b.X + " " + b.Y + " " + b.Z);
            var t = ProfileTools.PlanTable(new List<ProfilePlanPoint> { a, b });
            var cells = t.Format(false);
            Check(cells.Count() == 2 && cells[0][0] == "66.725" && cells[0][1] == "0.000" && cells[1][4] == "1234.103", "listado: " + string.Join(" / ", cells.Select(c => string.Join(" ", c))));
            // El perfil entero en planta: 92 vértices sobre el eje con su cota
            var pl = ProfileTools.PlanPolyline(axis, LonFile.Read(Pr064b("Solera.LON")).Points);
            Check(pl.Count == 92, pl.Count + " vértices");
            var want = new[] { new XYZ(468415.70081285, 4169237.55121388, 1234.047), new XYZ(468416.0527723189, 4169239.239926269, 1234.061), new XYZ(468588.32066745, 4169534.53777755, 1234.412) };
            var got = new[] { pl[0], pl[1], pl[91] };
            Check(want.Zip(got, (w, g) => Math.Abs(w.X - g.X) < 0.002 && Math.Abs(w.Y - g.Y) < 0.002 && Math.Abs(w.Z - g.Z) < 1e-6).All(k => k), "vértices como la POLYLINE de el programa de referencia");
        }

        static void TestLabels064b()
        {
            if (!Have064b("Solera.LON")) { Skip064b(); return; }
            var f = Frame064b();
            var o = new ProfileLabelOptions { Pk = true, Elevation = true, Prefix = true, Decimals = 2 };
            var l1 = ProfileTools.LabelTexts(f, 469228.1786063128, 4169474.933135654, o);
            var l2 = ProfileTools.LabelTexts(f, 469262.697, 4169442.89, o);
            Check(l1.SequenceEqual(new[] { "PK 265.48", "Cota 1235.70" }) && l2.SequenceEqual(new[] { "PK 300.00", "Cota 1232.50" }), "rótulos: " + string.Join(", ", l1.Concat(l2)));
            var l3 = ProfileTools.LabelTexts(f, 469228.1786063128, 4169474.933135654, new ProfileLabelOptions { Pk = false, Elevation = true, Prefix = false, Decimals = 3 });
            Check(l3.SequenceEqual(new[] { "1235.704" }), "solo la cota, sin prefijo: " + string.Join(",", l3));
            // Bloque con altura 2 en el PK 324,225: (469286,922; 4169487,785); texto vertical 5 alturas por debajo
            XYZ textAt;
            var blk = ProfileTools.BlockAt(f, LonFile.Read(Pr064b("Solera.LON")).Points, 469286.922, 2, 1.5, out textAt);
            Check(Math.Abs(blk.X - 469286.922) < 1e-6 && Math.Abs(blk.Y - 4169487.785) < 0.002 && Math.Abs(textAt.Y - 4169480.285) < 0.002 && Math.Abs(textAt.X - 469286.922) < 1e-6,
                "bloque: " + blk.X + " " + blk.Y + "; texto " + textAt.Y);
            // Texto entre dos puntos: punto medio y anchura
            double w;
            var mid = ProfileTools.TextBetween(new XYZ(10, 5, 0), new XYZ(96.643729693606, 5, 0), out w);
            Check(Math.Abs(mid.X - 53.321864846803) < 1e-9 && Math.Abs(w - 86.643729693606) < 1e-9, "texto entre puntos: " + mid.X + " " + w);
        }
    }
}
