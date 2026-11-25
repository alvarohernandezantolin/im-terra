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
        /// <summary>
        /// Lee un volcado de puntos de el programa de referencia (<c>pdump.lsp</c>, spec 021): <c>manejador|capa|X Y Z|nombre;código;…|códigos de grupo</c>.
        /// El nivel es el código de grupo 280 (los volcados anteriores a la prueba de niveles no lo traen: nivel 1, el de la importación).
        /// </summary>
        static List<EditPoint> ReadPointDump(string file)
        {
            var res = new List<EditPoint>();
            foreach (string raw in File.ReadAllLines(file))
            {
                string l = raw.TrimEnd();
                if (l.Length == 0) continue;
                string[] f = l.Split('|');
                string[] xyz = f[2].Split(' ');
                string[] props = f[3].Split(';');
                var m = f.Length > 4 ? Regex.Match(f[4], @"280=(\d+)") : Match.Empty;
                res.Add(new EditPoint
                {
                    Tag = f[0], Layer = f[1],
                    X = double.Parse(xyz[0], CultureInfo.InvariantCulture), Y = double.Parse(xyz[1], CultureInfo.InvariantCulture),
                    Z = double.Parse(xyz[2], CultureInfo.InvariantCulture),
                    Name = props[0], Code = props.Length > 1 ? props[1] : "",
                    Level = m.Success ? int.Parse(m.Groups[1].Value) : 1
                });
            }
            return res;
        }

        /// <summary>Aplica un resultado a una copia de la lista (por <see cref="EditPoint.Tag"/>) y devuelve la lista resultante.</summary>
        static List<EditPoint> ApplyResult(IList<EditPoint> pts, EditResult r)
        {
            var mod = new Dictionary<object, EditPoint>();
            foreach (var m in r.Modified) mod[m.Tag] = m;
            var gone = new HashSet<object>(r.Erased.Select(e => e.Tag));
            var res = new List<EditPoint>();
            foreach (var p in pts)
            {
                if (gone.Contains(p.Tag)) continue;
                res.Add(mod.TryGetValue(p.Tag, out EditPoint q) ? q : p);
            }
            res.AddRange(r.Added);
            return res;
        }

        static EditPoint EP(string name, double x, double y, double z, string code = "", string layer = "PUNTOS", int level = 0)
        {
            return new EditPoint { Name = name, X = x, Y = y, Z = z, Code = code, Layer = layer, Level = level, Tag = name };
        }

        /// <summary>Spec 021, RF-16: punto editable y resultado de operación.</summary>
        static void TestEditModel()
        {
            var rec = new PointRecord { Name = "12", X = 1, Y = 2, Z = double.NaN, Code = "BT I" };
            var p = EditPoint.From(rec, "CAPA", 3, "id1");
            Check(p.Name == "12" && p.X == 1 && p.Y == 2 && !p.HasZ && p.Code == "BT I" && p.Layer == "CAPA" && p.Level == 3 && (string)p.Tag == "id1", "From copia todos los campos: " + p);
            var back = p.ToRecord();
            Check(back.Name == "12" && back.X == 1 && back.Y == 2 && !back.HasZ && back.Code == "BT I", "ToRecord");
            var nul = EditPoint.From(new PointRecord { X = 5, Y = 6, Z = 7 });
            Check(nul.Name == "" && nul.Code == "" && nul.Layer == "" && nul.Level == 0 && nul.HasZ, "nulos pasan a cadenas vacías");

            // Clone es independiente pero conserva la referencia
            var c = p.Clone();
            c.Code = "otro"; c.Z = 9;
            Check(p.Code == "BT I" && !p.HasZ && c.Z == 9 && (string)c.Tag == "id1", "Clone independiente con la misma Tag");

            var r = new EditResult();
            Check(r.IsEmpty && r.Selected == 0, "resultado vacío");
            r.Modified.Add(c);
            Check(!r.IsEmpty, "con un modificado ya no está vacío");
            r.AddLayer("PTE"); r.AddLayer("pte"); r.AddLayer(""); r.AddLayer(null); r.AddLayer("LEL");
            Check(string.Join(",", r.Layers) == "PTE,LEL", "las capas no se repiten (sin mayúsculas) ni vacías: " + string.Join(",", r.Layers));

            // ApplyResult (auxiliar de las pruebas): sustituye por Tag, borra y añade
            var lst = new List<EditPoint> { EP("1", 0, 0, 0), EP("2", 1, 1, 1), EP("3", 2, 2, 2) };
            var res = new EditResult();
            var m2 = lst[1].Clone(); m2.Z = 50;
            res.Modified.Add(m2); res.Erased.Add(lst[2]); res.Added.Add(EP("9", 5, 5, 5));
            var after = ApplyResult(lst, res);
            Check(string.Join(",", after.Select(a => a.Name + "=" + a.Z)) == "1=0,2=50,9=5", "aplicar resultado: " + string.Join(",", after.Select(a => a.Name + "=" + a.Z)));
            Check(lst[1].Z == 1, "la lista de entrada no se modifica");
        }

        /// <summary>Spec 021, RF-5: niveles de el programa de referencia.</summary>
        static void TestLevels()
        {
            Check(Levels.Names.Length == 5 && Levels.Names[0] == "Por_defecto" && Levels.Names[1] == "Relleno" && Levels.Names[2] == "Rotura" && Levels.Names[3] == "Informacion" && Levels.Names[4] == "Replanteo", "los cinco niveles de el programa de referencia");
            Check(Levels.Name(3) == "Informacion" && Levels.Name(9) == "Nivel 9" && Levels.Name(-1) == "Nivel -1", "nombres y fuera de rango");
            Check(Levels.IsValid(0) && Levels.IsValid(4) && !Levels.IsValid(5) && !Levels.IsValid(-1), "rango válido 0-4");
            Check(Levels.Normalize(2) == 2 && Levels.Normalize(7) == 0 && Levels.Normalize(-3) == 0 && Levels.Default == 0, "los valores fuera de rango son el nivel por defecto");

            int n;
            Check(Levels.TryParse("3", out n) && n == 3, "TryParse número");
            Check(Levels.TryParse(" rotura ", out n) && n == 2, "TryParse nombre sin mayúsculas");
            Check(Levels.TryParse("Información", out n) && n == 3, "TryParse con tilde");
            Check(Levels.TryParse("por defecto", out n) && n == 0, "TryParse con espacio por guion bajo");
            Check(!Levels.TryParse("7", out n) && !Levels.TryParse("", out n) && !Levels.TryParse(null, out n) && !Levels.TryParse("nada", out n), "TryParse rechaza lo no válido");

            // Cambiar nivel (oráculo p5: todos los puntos de Demo1 filtrado pasan al nivel 3)
            string p4 = Path.Combine(Pruebas25("puntos021"), "p4_quitar_PT.txt");
            string p5 = Path.Combine(Pruebas25("puntos021"), "p5_nivel3.txt");
            var pts = ReadPointDump(p4);
            var exp = ReadPointDump(p5);
            var r = Levels.SetLevel(pts, 3);
            Check(r.Selected == 97 && r.Modified.Count == 97, "97 puntos cambian de nivel (" + r.Modified.Count + ")");
            var after = ApplyResult(pts, r);
            Check(after.Count == exp.Count && after.Zip(exp, (a, b) => a.Name == b.Name && a.Level == b.Level).All(x => x), "niveles idénticos al volcado p5 de el programa de referencia");
            Check(pts.All(x => x.Level == 1), "la entrada no cambia");
            // Los que ya están en ese nivel no entran
            var r2 = Levels.SetLevel(after, 3);
            Check(r2.Modified.Count == 0 && r2.IsEmpty, "sin cambios si ya están en el nivel");
            // Nivel no válido: avisa y no cambia nada
            var r3 = Levels.SetLevel(pts, 9);
            Check(r3.IsEmpty && r3.Warnings.Count == 1, "nivel no válido avisa");
        }
    }
}
