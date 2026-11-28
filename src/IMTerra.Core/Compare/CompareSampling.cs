using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Perfiles transversales de una superficie del trabajo, con el nombre del fichero <c>.TRA</c> que le corresponde.</summary>
    public sealed class CompareSurfaceProfiles
    {
        /// <summary>Nombre de la superficie del trabajo (y de su capa).</summary>
        public string Name;
        public ISurface Surface;
        public TraDocument Doc;
        /// <summary><c>&lt;superficie&gt;_&lt;eje&gt;.TRA</c> (con sufijo si se repite).</summary>
        public string FileName;
    }

    /// <summary>Perfiles de varias superficies con los mismos PK (spec 042, RF-2).</summary>
    public sealed class CompareSample
    {
        public PlanAxis Axis;
        public readonly List<CompareSurfaceProfiles> Surfaces = new List<CompareSurfaceProfiles>();
        /// <summary>PK que tienen todas las superficies, en orden.</summary>
        public readonly List<double> CommonPks = new List<double>();
        /// <summary>PK que faltan en alguna superficie (solo se quitan si se pidieron los comunes).</summary>
        public readonly List<double> OmittedPks = new List<double>();
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Muestreo común de varias superficies (spec 042, RF-2): llama a <see cref="CrossMulti.BySurfaces"/> (mismo eje y mismas opciones) y deja solo los PK
    /// que tienen todas ([APP §58]: «Solo PKs comunes»), avisando de los omitidos.
    /// </summary>
    public static class CompareSampling
    {
        public static CompareSample Sample(PlanAxis axis, IList<string> names, IList<ISurface> surfaces, CrossGenOptions o, bool commonOnly)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (surfaces == null || surfaces.Count == 0) throw new ArgumentException("Indique al menos una superficie.");
            if (names == null || names.Count != surfaces.Count) throw new ArgumentException("Cada superficie necesita su nombre.");
            var items = CrossMulti.BySurfaces(axis, surfaces, o);
            var res = new CompareSample { Axis = axis };
            for (int i = 0; i < items.Count; i++)
            {
                res.Surfaces.Add(new CompareSurfaceProfiles { Name = names[i], Surface = surfaces[i], Doc = items[i].Doc, FileName = items[i].FileName });
                if (items[i].Warning != null) res.Warnings.Add(items[i].Warning);
            }
            Func<double, long> key = pk => (long)Math.Round(pk * 1000);
            var sets = res.Surfaces.Select(s => new HashSet<long>(s.Doc.Profiles.Select(p => key(p.Pk)))).ToList();
            var all = new SortedSet<long>(sets.SelectMany(x => x));
            foreach (long k in all)
            {
                if (sets.All(x => x.Contains(k))) res.CommonPks.Add(k / 1000.0);
                else res.OmittedPks.Add(k / 1000.0);
            }
            if (res.OmittedPks.Count > 0)
            {
                var missing = new List<string>();
                for (int i = 0; i < sets.Count; i++)
                {
                    int n = all.Count(k => !sets[i].Contains(k));
                    if (n > 0) missing.Add("«" + res.Surfaces[i].Name + "» no cubre " + n + " P.K.");
                }
                res.Warnings.Add((commonOnly ? "Se omiten " : "Hay ") + res.OmittedPks.Count + " P.K. que no tienen todas las superficies: " + string.Join("; ", missing) + ".");
            }
            if (commonOnly)
            {
                var common = new HashSet<long>(res.CommonPks.Select(key));
                foreach (var s in res.Surfaces)
                {
                    var keep = s.Doc.Profiles.Where(p => common.Contains(key(p.Pk))).ToList();
                    s.Doc.Profiles.Clear();
                    s.Doc.Profiles.AddRange(keep);
                }
                if (res.CommonPks.Count == 0) res.Warnings.Add("Las superficies no tienen ningún P.K. en común sobre este eje.");
            }
            return res;
        }
    }

    /// <summary>Ficheros de una comparación (spec 042, RF-6): un <c>.TRA</c> y un <c>.LON</c> por superficie con los nombres de el programa de referencia.</summary>
    public static class CompareFiles
    {
        /// <summary>Nombre del <c>.LON</c> de una superficie: el del <c>.TRA</c> con la otra extensión.</summary>
        public static string LonName(string traFileName) { return Path.GetFileNameWithoutExtension(traFileName) + ".LON"; }

        /// <summary>Escribe un <c>.TRA</c> por superficie en <paramref name="folder"/>; devuelve las rutas escritas.</summary>
        public static List<string> WriteTra(CompareSample s, string folder)
        {
            if (s == null) throw new ArgumentNullException("s");
            Directory.CreateDirectory(folder);
            var paths = new List<string>();
            foreach (var p in s.Surfaces)
            {
                string path = Path.Combine(folder, p.FileName);
                TraFile.Write(p.Doc, path, true);
                paths.Add(path);
            }
            return paths;
        }
    }
}
