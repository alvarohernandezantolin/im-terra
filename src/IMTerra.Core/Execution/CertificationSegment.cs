using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones de la certificación rápida de un segmento (spec 041, RF-8): intervalo de PK, distancia máxima de los puntos al eje y opciones del cálculo.</summary>
    public sealed class CertificationSegmentOptions
    {
        /// <summary>P.K. inicial y final (0 o menor en el final = el final del eje), intervalo (m) y puntos singulares, como en las mediciones de áreas.</summary>
        public double PkStart, PkEnd;
        public double Interval = 5;
        public bool Singular = true;
        /// <summary>Distancia máxima de un punto medido al eje (m).</summary>
        public double MaxDistance = MeasuredLevels.DefaultMaxDistance;
        public CertificationOptions Certification = new CertificationOptions();
    }

    /// <summary>Certificación rápida de un segmento propio: eje, rasante, sección tipo (<c>.ITSEC</c>), terreno original (<c>.TRA</c>) y puntos medidos sobre el eje (spec 041, RF-1 a RF-3 y RF-6).</summary>
    public static class CertificationSegment
    {
        /// <summary>
        /// Certificación del segmento con los puntos medidos. Los avisos (<c>info.Warnings</c>) incluyen los puntos descartados y los PK sin cota medida; si ningún punto sirve o ningún PK del
        /// intervalo queda dentro de los puntos se lanza <see cref="InvalidOperationException"/>.
        /// </summary>
        public static CertificationResult Certify(SegmentData d, IEnumerable<PointRecord> points, CertificationSegmentOptions o, out AreasProfiles info, out MeasuredLevels levels)
        {
            o = o ?? new CertificationSegmentOptions();
            if (points == null) throw new ArgumentNullException("points");
            var seg = new AreasSegmentOptions { PkStart = o.PkStart, PkEnd = o.PkEnd, Interval = o.Interval, Singular = o.Singular, Area = o.Certification.Area, Subgrade = o.Certification.Subgrade };
            info = AreasSegment.Build(d, seg, true);
            levels = MeasuredLevels.FromPoints(d.Axis, points, o.MaxDistance);
            if (levels.Samples.Count == 0)
                throw new InvalidOperationException("Ningún punto del fichero sirve: deben tener cota, quedar dentro del tramo del eje y a menos de " + o.MaxDistance.ToString("0.###", CultureInfo.InvariantCulture) + " m de él.");
            info.Warnings.AddRange(levels.Warnings);
            var res = CertificationWork.Build(info.Pks, info.Profiles, levels, o.Certification);
            if (res.Rows.Count == 0)
                throw new InvalidOperationException("Los puntos medidos (P.K. " + levels.FirstPk.ToString("0.###", CultureInfo.InvariantCulture) + " a " + levels.LastPk.ToString("0.###", CultureInfo.InvariantCulture) + ") no cubren ningún P.K. del intervalo.");
            info.Warnings.AddRange(res.Warnings);
            return res;
        }

        /// <summary>Listado de Superficies de la certificación del segmento.</summary>
        public static ExecutedTable Surfaces(SegmentData d, IEnumerable<PointRecord> points, CertificationSegmentOptions o, out AreasProfiles info, out CertificationResult result)
        {
            MeasuredLevels lv;
            result = Certify(d, points, o, out info, out lv);
            return CertificationTables.Surfaces(result);
        }

        /// <summary>Listado de Volúmenes de la certificación del segmento (hacen falta al menos dos P.K.).</summary>
        public static ExecutedTable Volumes(SegmentData d, IEnumerable<PointRecord> points, CertificationSegmentOptions o, out AreasProfiles info, out CertificationResult result)
        {
            MeasuredLevels lv;
            result = Certify(d, points, o, out info, out lv);
            if (result.Rows.Count < 2) throw new ArgumentException("Hacen falta al menos dos P.K. con cota medida; amplíe el intervalo.");
            return CertificationTables.Volumes(result);
        }

        /// <summary>
        /// Estado estimado como <c>.TRA</c> (spec 041, RF-6): un perfil por fila con la plataforma a la cota medida y el terreno original fuera del proyecto. Es el estado propio de IM-Terra
        /// (D-4), pensado para seguir con la obra ejecutada; no es el que guarda el programa de referencia.
        /// </summary>
        public static TraDocument EstimatedTra(AreasProfiles info, CertificationResult result, bool subgrade)
        {
            if (info == null) throw new ArgumentNullException("info");
            if (result == null) throw new ArgumentNullException("result");
            var doc = new TraDocument();
            foreach (var row in result.Rows)
            {
                int k = info.Pks.FindIndex(p => Math.Abs(p - row.Pk) < 1e-9);
                if (k < 0) continue;
                var p = info.Profiles[k];
                var poly = EstimatedState.Polyline(p, !subgrade, row.ZTheo, row.ZMeas);
                double x0 = poly[0][0], x1 = poly[poly.Count - 1][0];
                var pts = new List<double[]>();
                foreach (var t in p.TerrainLine()) if (t[0] < x0 - 1e-9 || t[0] > x1 + 1e-9) pts.Add(t);
                pts.AddRange(poly);
                pts.Sort((a, b) => a[0].CompareTo(b[0]));
                var prof = new TraProfile { Pk = row.Pk };
                foreach (var q in pts) prof.Points.Add(new TraPoint { Offset = q[0], Elevation = q[1] });
                doc.Profiles.Add(prof);
            }
            return doc;
        }
    }
}
