using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    // Spec 042: comparar superficies en perfiles. Oráculos de el programa de referencia en _pruebas\comparar_042 (§58, Ejemplo03).
    static partial class Program
    {
        static string K042(string file) { return Pruebas25(Path.Combine("comparar_042", file)); }

        /// <summary>T1.1 (RF-1): conjunto de superficies del trabajo.</summary>
        static void TestSurfaceSet()
        {
            var set = new SurfaceSet();
            Check(set.Items.Count == 0 && set.NextColor() == 3, "conjunto vacío: el primer color es el 3 de el programa de referencia");
            set.Add(new WorkSurface { Name = "Original", Origin = SurfaceOrigin.File, Path = @"C:\datos\inicial.SUP", Function = SurfaceFunction.Original, Color = 3 });
            Check(set.NextColor() == 13, "el segundo color es el 13 de el programa de referencia");
            set.Add(new WorkSurface { Name = "Final", Origin = SurfaceOrigin.Current, Function = SurfaceFunction.Project, Color = 13, Visible = false });
            bool dup = false, bad1 = false, bad2 = false, bad3 = false;
            try { set.Add(new WorkSurface { Name = "original" }); } catch (ArgumentException) { dup = true; }
            try { set.Add(new WorkSurface { Name = "" }); } catch (ArgumentException) { bad1 = true; }
            try { set.Add(new WorkSurface { Name = "con\ttab" }); } catch (ArgumentException) { bad2 = true; }
            try { set.Add(new WorkSurface { Name = "a/b" }); } catch (ArgumentException) { bad3 = true; }
            Check(dup && bad1 && bad2 && bad3 && set.Items.Count == 2, "se rechazan nombres repetidos (sin distinguir mayúsculas), vacíos y con tabulador o signos de capa");
            string text = set.ToText();
            var w = new List<string>();
            var back = SurfaceSet.Parse(text, w);
            Check(w.Count == 0 && back.Items.Count == 2 && back.Items[0].Name == "Original" && back.Items[0].Path == @"C:\datos\inicial.SUP" && back.Items[0].Function == SurfaceFunction.Original && back.Items[0].Color == 3 && back.Items[0].Visible
                && back.Items[1].Origin == SurfaceOrigin.Current && !back.Items[1].Visible && back.Items[1].Function == SurfaceFunction.Project && back.Items[1].Color == 13, "ida y vuelta del texto");
            var w2 = new List<string>();
            var rd = SurfaceSet.Parse("ITSUPCONJUNTO 1\nA\tFichero\tx.SUP\tOriginal\t3\t1\nmala línea\nB\tFichero\ty.SUP\tNada\t999\t1\nA\tFichero\tz.SUP\tOtra\t5\t1\n\nC\tDibujo\t\tActual\t5\t0\n", w2);
            Check(rd.Items.Count == 3 && rd.Items[1].Name == "B" && rd.Items[1].Function == SurfaceFunction.Other && rd.Items[1].Color == 3 + 10 && rd.Items.Last().Name == "C" && !rd.Items.Last().Visible, "lectura tolerante: la función o el color ilegibles pasan a «otra» y a un color nuevo: " + string.Join(" | ", w2));
            Check(w2.Count == 4 && w2.Any(m => m.Contains("mala")) && w2.Any(m => m.Contains("Nada")) && w2.Any(m => m.Contains("«A»")), "avisos: línea ilegible, función y color desconocidos y nombre repetido");
            Check(SurfaceSet.Parse("", null).Items.Count == 0 && SurfaceSet.Parse(null, null).Items.Count == 0, "texto vacío: conjunto vacío");
            // 30 superficies con colores distintos
            var many = new SurfaceSet();
            for (int i = 0; i < 30; i++) many.Add(new WorkSurface { Name = "S" + i, Color = many.NextColor() });
            Check(many.Items.Select(s => s.Color).Distinct().Count() == 30 && many.Items.All(s => s.Color > 0 && s.Color < 256 && s.Color != 7), "30 superficies con 30 colores distintos");
            // AddFile: nombre del fichero, único, siguiente color
            var af = new SurfaceSet();
            var s1 = af.AddFile(@"C:\x\topograficoInicial.SUP");
            var s2 = af.AddFile(@"D:\y\topograficoInicial.SUP");
            Check(s1.Name == "topograficoInicial" && s2.Name == "topograficoInicial 2" && s1.Origin == SurfaceOrigin.File && s1.Color == 3 && s2.Color == 13, "añadir ficheros: nombre del fichero, único y siguiente color");
            // mover y quitar
            af.AddFile(@"C:\x\c.SUP");
            af.Move(2, -1);
            Check(af.Items[1].Name == "c" && af.Items[2].Name == "topograficoInicial 2", "mover una posición arriba");
            Check(af.Move(0, -1) == false && af.Remove("c") && af.Items.Count == 2 && !af.Remove("nada") && af.Find("TOPOGRAFICOINICIAL") != null, "no se sale por arriba; quitar y buscar sin distinguir mayúsculas");
            // la primera visible es la de referencia por defecto
            var rf = new SurfaceSet();
            rf.Add(new WorkSurface { Name = "A", Visible = false, Color = 3 }); rf.Add(new WorkSurface { Name = "B", Color = 13 });
            Check(rf.Reference().Name == "B" && new SurfaceSet().Reference() == null, "la referencia es la primera superficie visible");
        }
    }
}
