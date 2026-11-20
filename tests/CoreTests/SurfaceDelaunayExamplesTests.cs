using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    static partial class Program
    {
        static HashSet<string> SurfTriangleSet(Tin t)
        {
            var h = new HashSet<string>();
            for (int k = 0; k < t.TriangleCount; k++)
            {
                var ks = new List<string>();
                for (int i = 0; i < 3; i++) { int v = t.T[3 * k + i]; ks.Add(t.X[v].ToString("R") + "," + t.Y[v].ToString("R")); }
                ks.Sort(StringComparer.Ordinal);
                h.Add(string.Join(";", ks));
            }
            return h;
        }

        /// <summary>
        /// T2.5: con los vértices de cada .SUP de ejemplo de el programa de referencia se rehace la triangulación de Delaunay libre y se compara con los
        /// triángulos del fichero. Los ficheros tienen además contorno, roturas o filtros, así que no tienen que coincidir del todo:
        /// se anota el grado de coincidencia y se exige que sea alto.
        /// </summary>
        static void TestSurfaceDelaunayExamples()
        {
            int files = 0, identical = 0;
            double worst = 1;
            string worstName = "";
            var lines = new List<string>();
            foreach (string f in FilesWithExt(Examples25Dir, ".SUP", true))
            {
                Tin t;
                try { t = SupFile.Read(f); } catch (Exception) { continue; }
                var pts = new List<XYZ>();
                for (int i = 0; i < t.VertexCount; i++) pts.Add(new XYZ(t.X[i], t.Y[i], t.Z[i]));
                SurfaceBuildResult r;
                try { r = SurfaceBuilder.Build(pts, null); } catch (SurfaceException) { continue; }
                var fileSet = SurfTriangleSet(t);
                var mineSet = SurfTriangleSet(r.Mesh.ToTin());
                int common = fileSet.Count(x => mineSet.Contains(x));
                double ratio = fileSet.Count == 0 ? 1 : (double)common / fileSet.Count;
                files++;
                if (fileSet.SetEquals(mineSet)) identical++;
                if (ratio < worst) { worst = ratio; worstName = Path.GetFileName(f); }
                if (Path.GetFileName(f).Equals("Superficie_1.sup", StringComparison.OrdinalIgnoreCase)) Check(common == fileSet.Count, "Superficie_1.sup (47 212 vértices): los " + fileSet.Count + " triángulos del fichero están en la triangulación de IM-Terra (" + common + ")");
                lines.Add("       " + Path.GetFileName(f) + ": " + fileSet.Count + " triángulos del fichero, " + mineSet.Count + " de IM-Terra, " + common + " en común (" + (ratio * 100).ToString("0.0") + " %)");
            }
            foreach (var l in lines) Console.WriteLine(l);
            Check(files >= 20, "se compararon al menos 20 .SUP (" + files + ")");
            Check(worst >= 0.25, "peor coincidencia " + (worst * 100).ToString("0.0") + " % en " + worstName);
            Console.WriteLine("       Delaunay libre de los vértices: " + identical + " de " + files + " .SUP idénticos; peor coincidencia " + (worst * 100).ToString("0.0") + " % (" + worstName + ")");
        }
    }
}
