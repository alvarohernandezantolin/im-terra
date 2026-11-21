using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static string P021(string file) { return Path.Combine(Pruebas25("puntos021"), file); }

        /// <summary>Compara una lista de puntos con un volcado esperado de el programa de referencia (mismo orden) en nombre, Z, código, capa y nivel según <paramref name="what"/>.</summary>
        static void CheckAgainstDump(IList<EditPoint> got, string expectedFile, string what, bool z = false, bool code = false, bool layer = false, bool level = false, double tol = 1.5e-3)
        {
            var exp = ReadPointDump(expectedFile);
            Check(got.Count == exp.Count, what + ": " + got.Count + " puntos y se esperaban " + exp.Count);
            var byTag = got.ToDictionary(p => (string)p.Tag);
            foreach (var e in exp)
            {
                Check(byTag.ContainsKey((string)e.Tag), what + ": falta el punto " + e.Name);
                var g = byTag[(string)e.Tag];
                Check(g.Name == e.Name, what + ": nombre " + g.Name + " en vez de " + e.Name);
                if (z) Check(Math.Abs(g.Z - e.Z) <= tol, what + ": punto " + e.Name + " Z=" + g.Z + " y se esperaba " + e.Z);
                if (code) Check(g.Code == e.Code, what + ": punto " + e.Name + " código '" + g.Code + "' y se esperaba '" + e.Code + "'");
                if (layer) Check(g.Layer == e.Layer, what + ": punto " + e.Name + " capa " + g.Layer + " y se esperaba " + e.Layer);
                if (level) Check(g.Level == e.Level, what + ": punto " + e.Name + " nivel " + g.Level + " y se esperaba " + e.Level);
            }
        }

        /// <summary>Spec 021, RF-2: cota absoluta, relativa y de la superficie.</summary>
        static void TestElevation()
        {
            // Oráculo p2: +2,5 a los 97 puntos de Demo1 filtrado (p1)
            var p1 = ReadPointDump(P021("p1_filtro_2d_0.5.txt"));
            var r = ElevationOps.SetZ(p1, ElevationMode.Relative, 2.5);
            Check(r.Selected == 97 && r.Modified.Count == 97, "relativa +2,5 sobre 97 puntos: " + r.Modified.Count);
            CheckAgainstDump(ApplyResult(p1, r), P021("p2_cota_rel_2.5.txt"), "relativa +2,5 (p2)", z: true);
            Check(p1.All(p => p.Z < 100) && Math.Abs(p1[0].Z - ReadPointDump(P021("p1_filtro_2d_0.5.txt"))[0].Z) < 1e-12, "la entrada no cambia");

            // Absoluta (p17c: todos al mismo valor)
            var abs = ElevationOps.SetZ(p1, ElevationMode.Absolute, 150);
            Check(abs.Modified.Count == 97 && abs.Modified.All(p => p.Z == 150), "absoluta: todos a 150");
            Check(ElevationOps.SetZ(ApplyResult(p1, abs), ElevationMode.Absolute, 150).IsEmpty, "sin cambios si ya tienen esa cota");
            Check(ElevationOps.SetZ(p1, ElevationMode.Relative, 0).IsEmpty, "relativa 0 no cambia nada");

            // Puntos sin cota: la relativa no los toca (avisa); la absoluta les da cota
            var mixed = new List<EditPoint> { EP("1", 0, 0, 10), EP("2", 1, 1, double.NaN), EP("3", 2, 2, 12) };
            var rel = ElevationOps.SetZ(mixed, ElevationMode.Relative, 1);
            Check(Names(rel.Modified) == "1,3" && rel.Warnings.Count == 1 && rel.Modified[1].Z == 13, "relativa con un punto sin cota");
            var ab2 = ElevationOps.SetZ(mixed, ElevationMode.Absolute, 5);
            Check(Names(ab2.Modified) == "1,2,3" && ab2.Modified.All(p => p.Z == 5), "absoluta da cota al punto que no tenía");

            // «Cota de la superficie» (p17b): plano Z = 100 + 0,1·X + 0,05·Y sobre el cuadrado (0,0)-(100,100); fuera, sin superficie
            SurfaceZ plane = delegate (double x, double y, out double zz)
            {
                zz = 100 + 0.1 * x + 0.05 * y;
                return x >= 0 && x <= 100 && y >= 0 && y <= 100;
            };
            var a = ReadPointDump(P021("p17a_antes_cota.txt"));
            var s = ElevationOps.ToSurface(a, ElevationMode.Relative, 0, plane);
            Check(a.Count == 47, "p17a trae 47 puntos (" + a.Count + ")");
            Check(s.Selected == 47 && s.Modified.Count == 10 && s.Warnings.Count == 1, "de 47 puntos solo los 10 de «en pendiente» difieren del plano y el 47 queda fuera: " + s.Modified.Count);
            CheckAgainstDump(ApplyResult(a, s), P021("p17b_cota_superficie.txt"), "cota de la superficie (p17b)", z: true);
            Check(ApplyResult(a, s).First(p => p.Name == "47").Z == a.First(p => p.Name == "47").Z, "el punto fuera de la superficie no cambia");
            // Con valor relativo se suma; con absoluta se ignora el valor
            var s2 = ElevationOps.ToSurface(new[] { EP("1", 10, 10, 0) }, ElevationMode.Relative, 2, plane);
            Check(Math.Abs(s2.Modified[0].Z - 103.5) < 1e-9, "superficie + 2 relativa: " + s2.Modified[0].Z);
            var s3 = ElevationOps.ToSurface(new[] { EP("1", 10, 10, 0) }, ElevationMode.Absolute, 2, plane);
            Check(Math.Abs(s3.Modified[0].Z - 101.5) < 1e-9, "con absoluta el valor no se usa: " + s3.Modified[0].Z);
            Check(ElevationOps.ToSurface(new[] { EP("1", 10, 10, 0) }, ElevationMode.Relative, 0, null).Warnings.Count == 1, "sin superficie avisa");
        }

        /// <summary>Spec 021, RF-3 y RF-4: añadir, quitar y sustituir códigos; capa por código.</summary>
        static void TestCodeOps()
        {
            // Oráculos p3 y p4: «PT» al último con coma y su retirada
            var p2 = ReadPointDump(P021("p2_cota_rel_2.5.txt"));
            var add = CodeOps.AddCode(p2, "PT", false);
            Check(add.Selected == 97 && add.Modified.Count == 97, "añadir PT a 97 puntos");
            var p3 = ApplyResult(p2, add);
            CheckAgainstDump(p3, P021("p3_anadir_PT_ultimo_sep.txt"), "añadir PT al último (p3)", code: true);
            var rem = CodeOps.RemoveCode(p3, "PT");
            var p4 = ApplyResult(p3, rem);
            CheckAgainstDump(p4, P021("p4_quitar_PT.txt"), "quitar PT (p4)", code: true);
            CheckAgainstDump(p4, P021("p2_cota_rel_2.5.txt"), "quitar PT devuelve los códigos de antes (p2)", code: true);

            // Los casos de §25.4
            Func<string, bool, bool, string> one = (code, first, sepOn) => CodeOps.AddCode(new[] { EP("1", 0, 0, 0, code) }, "PT", first, sepOn).Modified[0].Code;
            Check(one("", false, true) == "PT" && one("ALB", false, true) == "ALB,PT" && one("ALB I", false, true) == "ALB I,PT" && one("LEL,CAS", false, true) == "LEL,CAS,PT", "últimos con separador");
            Check(one("ALB", true, true) == "PT,ALB" && one("", true, true) == "PT", "primero con separador");
            Check(one("ALB", false, false) == "ALBPT" && one("ALB", true, false) == "PTALB", "sin separador se concatena");
            Check(CodeOps.AddCode(new[] { EP("1", 0, 0, 0, "A") }, "X", false, true, " - ").Modified[0].Code == "A - X", "separador a medida");
            Check(CodeOps.AddCode(new[] { EP("1", 0, 0, 0, "A") }, "", false).IsEmpty && CodeOps.AddCode(new[] { EP("1", 0, 0, 0, "A") }, "", false).Warnings.Count == 1, "código vacío avisa");

            // Quitar
            Func<string, string, string> rm = (code, q) => { var x = CodeOps.RemoveCode(new[] { EP("1", 0, 0, 0, code) }, q); return x.Modified.Count == 0 ? "(igual)" : x.Modified[0].Code; };
            Check(rm("ALB,PT", "PT") == "ALB" && rm("PT", "PT") == "" && rm("LEL,CAS,PT", "PT") == "LEL,CAS" && rm("PT,ALB", "pt") == "ALB", "quitar la parte exacta sin mayúsculas");
            Check(rm("ALB I,PT", "PT") == "ALB I" && rm("ALB,PTE", "PT") == "(igual)" && rm("ALB", "PT") == "(igual)" && rm("", "PT") == "(igual)", "no quita lo que no es exacto");
            Check(rm("A,PT,B,PT", "PT") == "A,B", "quita todas las apariciones");
            Check(CodeOps.RemoveCode(new[] { EP("1", 0, 0, 0, "A") }, " ").Warnings.Count == 1, "código vacío avisa");

            // Sustituir (p17d): el código completo de todos pasa al elegido
            var rep = CodeOps.ReplaceCode(p2, "NUEVO X");
            Check(rep.Modified.Count == 97 && rep.Modified.All(p => p.Code == "NUEVO X"), "sustituir: todos con el mismo código");
            Check(CodeOps.ReplaceCode(rep.Modified, "NUEVO X").IsEmpty, "sin cambios si ya lo tienen");
            Check(CodeOps.ReplaceCode(new[] { EP("1", 0, 0, 0, "BT") }, "").Modified[0].Code == "", "sustituir por vacío limpia el código");
        }

        /// <summary>Spec 021, RF-4: capa por código y capa elegida.</summary>
        static void TestLayerByCode()
        {
            Check(CodeOps.LayerOf("PTE,LTE I", "PUNTOS") == "PTE" && CodeOps.LayerOf("LEL I,CAS", "PUNTOS") == "LEL" && CodeOps.LayerOf("ALB I", "PUNTOS") == "ALB", "primer componente antes de coma o espacio");
            Check(CodeOps.LayerOf("", "PUNTOS") == "PUNTOS" && CodeOps.LayerOf("   ", "PUNTOS") == "PUNTOS" && CodeOps.LayerOf(null, "X") == "X" && CodeOps.LayerOf(" BT ", "P") == "BT", "sin código, la capa por defecto");
            Check(CodeOps.LayerOf(",A", "P") == "P" && CodeOps.LayerOf("A", "P") == "A", "código que empieza por coma");

            // Oráculo p6: Demo1 (p5, todos en PUNTOS y nivel 3) pasa a la capa de su código
            var p5 = ReadPointDump(P021("p5_nivel3.txt"));
            var r = CodeOps.LayerByCode(p5, "PUNTOS");
            var p6 = ApplyResult(p5, r);
            CheckAgainstDump(p6, P021("p6_capa_por_codigo.txt"), "capa por código (p6)", layer: true, level: true);
            Check(r.Layers.Count > 3 && !r.Layers.Contains("PUNTOS"), "capas a crear: " + string.Join(",", r.Layers));
            Check(r.Modified.Count == p5.Count(p => CodeOps.LayerOf(p.Code, "PUNTOS") != "PUNTOS"), "solo cambian los que tienen código");
            Check(CodeOps.LayerByCode(p6, "PUNTOS").IsEmpty, "repetir no cambia nada");

            // Limpieza de nombres de capa y capas no válidas
            var pts = new List<EditPoint> { EP("1", 0, 0, 0, "a/b"), EP("2", 0, 0, 0, "ok"), EP("3", 0, 0, 0, "///") };
            var c = CodeOps.LayerByCode(pts, "PUNTOS", s => s.Replace("/", ""));
            Check(Names(c.Modified) == "1,2" && c.Modified[0].Layer == "ab" && c.Warnings.Count == 1, "capa limpiada y un nombre no válido avisa: " + Names(c.Modified));

            // Capa elegida
            var sl = CodeOps.SetLayer(pts, "ALB");
            Check(sl.Modified.Count == 3 && sl.Layers.Count == 1 && sl.Layers[0] == "ALB", "capa elegida");
            Check(CodeOps.SetLayer(sl.Modified, "ALB").IsEmpty && CodeOps.SetLayer(pts, " ").Warnings.Count == 1, "sin cambios y capa vacía avisa");
        }
    }
}
