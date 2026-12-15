using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Perfil longitudinal de varias superficies (spec 042, RF-6 y RF-8): el eje se convierte en una <see cref="Alignment"/> (vértices cada <c>step</c> m y en los límites de elemento),
    /// cada superficie se muestrea a lo largo de ella con el código de <c>ITPERLON</c> y el relleno entre la de referencia y las demás sale de <see cref="CompareDraw.Regions"/>.
    /// </summary>
    public static class CompareLong
    {
        /// <summary>Alineación de muestreo de un eje (rectas, arcos y clotoides discretizados); la distancia 0 es el PK inicial del eje.</summary>
        public static Alignment ToAlignment(PlanAxis axis, double step = 1)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (!(step > 0)) throw new ArgumentException("El paso de discretización debe ser mayor que 0.");
            var pks = new SortedSet<double>();
            double p0 = axis.StartPk, p1 = axis.EndPk;
            foreach (var e in axis.Elements) pks.Add(Math.Round(e.Pk, 6));
            pks.Add(Math.Round(p1, 6));
            int n = (int)Math.Ceiling((p1 - p0) / step);
            for (int i = 0; i <= n; i++) pks.Add(Math.Round(Math.Min(p0 + i * step, p1), 6));
            var v = pks.Select(pk => { var a = AxisQuery.PointAt(axis, pk); return new XYZ(a.X, a.Y, 0); }).ToList();
            var al = new Alignment(v);
            al.KeyStations = axis.Elements.Select(e => e.Pk - p0).ToList();
            return al;
        }

        /// <summary>Un perfil por superficie a lo largo de la alineación (distancia, cota; NaN fuera de la superficie).</summary>
        public static List<List<ProfilePoint>> Sample(Alignment al, IList<ISurface> surfaces, double interval, bool includeBreaks)
        {
            if (al == null) throw new ArgumentNullException("al");
            if (surfaces == null || surfaces.Count == 0) throw new ArgumentException("Indique al menos una superficie.");
            return surfaces.Select(s => al.Sample(s, interval, includeBreaks)).ToList();
        }

        /// <summary>Regiones de desmonte y terraplén entre dos perfiles longitudinales (los tramos sin cota se saltan).</summary>
        public static List<CompareRegion> Regions(IList<ProfilePoint> reference, IList<ProfilePoint> other, double minArea = 0)
        {
            Func<IList<ProfilePoint>, List<TraPoint>> map = l => l.Where(p => !double.IsNaN(p.Z)).Select(p => new TraPoint { Offset = p.Dist, Elevation = p.Z }).ToList();
            return CompareDraw.Regions(map(reference), map(other), minArea);
        }

        /// <summary>Fichero <c>.LON</c> de un perfil: PK = PK inicial + distancia, cota y comentario «REF» (como los de el programa de referencia); cabecera de una línea con el eje.</summary>
        public static LonDocument ToLon(IList<ProfilePoint> prof, double startPk, string axisName)
        {
            if (string.IsNullOrWhiteSpace(axisName)) throw new ArgumentException("Falta el nombre del eje.");
            var doc = new LonDocument();
            doc.HeaderLines.Add("*" + axisName.Trim());
            foreach (var p in prof)
                if (!double.IsNaN(p.Z)) doc.Points.Add(new LonPoint { Pk = startPk + p.Dist, Elevation = p.Z, Comment = RefProgram.Code });
            return doc;
        }

        /// <summary>Escribe un <c>.LON</c> por superficie en <paramref name="folder"/> con el nombre del <c>.TRA</c> correspondiente; devuelve las rutas.</summary>
        public static List<string> WriteLon(IList<string> traFileNames, IList<List<ProfilePoint>> profiles, double startPk, string axisName, string folder)
        {
            if (traFileNames == null || profiles == null || traFileNames.Count != profiles.Count) throw new ArgumentException("Cada perfil necesita su nombre de fichero.");
            Directory.CreateDirectory(folder);
            var paths = new List<string>();
            for (int i = 0; i < profiles.Count; i++)
            {
                string path = Path.Combine(folder, CompareFiles.LonName(traFileNames[i]));
                LonFile.Write(ToLon(profiles[i], startPk, axisName), path, true);
                paths.Add(path);
            }
            return paths;
        }
    }
}
