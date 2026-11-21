using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        /// <summary>Spec 021, RF-6: grupos de puntos.</summary>
        static void TestGroups()
        {
            var g = new PointGroups();
            string err;
            Check(g.TryCreate("G1", new[] { "5", "15", "25", "35" }, out err) && err == null, "crear G1");
            Check(!g.TryCreate("g1", new[] { "1" }, out err) && err.Contains("g1"), "el nombre no se repite (sin mayúsculas): " + err);
            Check(!g.TrySet("  ", new[] { "1" }, out err) && err != null, "sin nombre no se crea");
            Check(g.Find(" G1 ") != null && g.Find("g1").Points.Count == 4 && g.Find("zz") == null, "buscar sin mayúsculas ni espacios");

            // Editar (sustituir los puntos) con duplicados y vacíos
            Check(g.TrySet("g1", new[] { "5", "5", "", null, "7", "5" }, out err), "editar");
            Check(string.Join(",", g.Find("G1").Points) == "5,7" && g.Items.Count == 1 && g.Items[0].Name == "G1", "los duplicados y vacíos se quitan y el nombre se conserva");
            // Grupo vacío válido
            Check(g.TryCreate("Vacio", new string[0], out err) && g.Find("Vacio").Points.Count == 0 && g.NamesOf("Vacio").Count == 0, "grupo vacío");
            Check(g.NamesOf("nada") == null && g.NamesOf("g1").Contains("7") && g.NamesOf("g1").Contains("5"), "NamesOf");

            // Renombrar y borrar
            Check(!g.TryRename("nada", "X", out err) && !g.TryRename("G1", "vacio", out err) && !g.TryRename("G1", "", out err), "renombrar: no existe, repetido y vacío");
            Check(g.TryRename("G1", "Principal", out err) && g.Find("G1") == null && g.Find("principal") != null, "renombrar");
            Check(g.TryRename("Principal", "PRINCIPAL", out err) && g.Items[0].Name == "PRINCIPAL", "cambiar solo mayúsculas");
            Check(g.Remove("vacio") && !g.Remove("vacio") && g.Items.Count == 1, "borrar");

            // Expandir el campo «Puntos» sobre puntos existentes (oráculo p15 de el programa de referencia)
            var p8 = ReadPointDump(P021("p8_renum_5_inc10.txt"));
            var w = new List<string>();
            Check(string.Join(", ", PointGroups.Expand("5-35", p8, w)) == "5, 15, 25, 35" && w.Count == 0, "5-35 → 5, 15, 25, 35 (p15)");
            var d = PointGroups.Expand("1000-1005,15", p8, w);
            Check(string.Join(",", d) == "15" && w.Count == 1, "los números que no existen se quitan y avisan (p15, primer intento)");
            Check(PointGroups.Expand("", p8).Count == 0 && PointGroups.Expand("35-5, 15", p8).Count == 4, "vacío y rango invertido con un repetido");
            var gg = new PointGroups();
            gg.TrySet("G1", PointGroups.Expand("5-35", p8), out err);
            Check(PointGroups.Describe(gg.Find("G1")) == "5, 15, 25, 35", "texto del grupo como el programa de referencia");
            // Usarlo como criterio de selección
            var sel = new PointQuery { GroupNames = gg.NamesOf("G1") }.Apply(p8);
            Check(Names(sel) == "5,15,25,35", "seleccionar por grupo: " + Names(sel));

            // Renumerar actualiza los grupos
            var gr = new PointGroups();
            gr.TrySet("A", new[] { "5", "15", "25" }, out err);
            gr.TrySet("B", new[] { "15", "99" }, out err);
            int ch = gr.RenamePoints(new Dictionary<string, string> { { "5", "1000" }, { "15", "1001" }, { "25", "25" } });
            Check(ch == 3 && string.Join(",", gr.Find("A").Points) == "1000,1001,25" && string.Join(",", gr.Find("B").Points) == "1001,99", "renumerar: " + string.Join(",", gr.Find("A").Points) + " | " + string.Join(",", gr.Find("B").Points));
            // Dos puntos que acaban con el mismo nombre no se repiten en el grupo
            var gd = new PointGroups();
            gd.TrySet("D", new[] { "1", "2" }, out err);
            gd.RenamePoints(new Dictionary<string, string> { { "1", "7" }, { "2", "7" } });
            Check(string.Join(",", gd.Find("D").Points) == "7", "sin repetidos tras renumerar");

            // Borrar puntos los quita de los grupos
            int q = gr.RemovePoints(new[] { "1001", "25", "nada" });
            Check(q == 3 && string.Join(",", gr.Find("A").Points) == "1000" && string.Join(",", gr.Find("B").Points) == "99", "borrar puntos: " + q);
            Check(gr.RemovePoints(null) == 0, "borrar sin lista");

            // Registros de texto (lo que va al diccionario del dibujo): ida y vuelta
            var src = new PointGroups();
            src.TrySet("G 1, con coma", new[] { "5", "A,7", "x y" }, out err);
            src.TrySet("Vacio", new string[0], out err);
            var recs = src.ToRecords();
            Check(recs.Count == 2 && recs[0][0] == "G 1, con coma" && recs[0].Count == 4 && recs[1].Count == 1, "registros: un grupo por registro");
            var back = PointGroups.FromRecords(recs.Cast<IList<string>>());
            Check(back.Items.Count == 2 && back.Find("g 1, con coma").Points.SequenceEqual(new[] { "5", "A,7", "x y" }) && back.Find("Vacio").Points.Count == 0 && back.Warnings.Count == 0, "ida y vuelta con nombres raros");
            // Registros malos: sin nombre, vacíos y repetidos
            var bad = PointGroups.FromRecords(new List<IList<string>> { new List<string>(), new List<string> { " ", "1" }, new List<string> { "A", "1" }, new List<string> { "a", "2" }, null });
            Check(bad.Items.Count == 1 && bad.Find("A").Points.Count == 1 && bad.Warnings.Count == 4, "registros no válidos se ignoran con aviso: " + bad.Warnings.Count);
            Check(PointGroups.FromRecords(null).Items.Count == 0, "sin registros");
        }
    }
}
