using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Sección y peralte de la bocina (spec 032d, RF-7; [REF cap.13 p.9; USU cap.14]): la sección por defecto del ejemplo (un carril de 2,5 m y un arcén exterior de 1,5 m, ambos
    /// peraltables, sin firme y con taludes solo en el lado exterior) y el peralte a lo largo del eje a partir de la polilínea 3D de referencia del vial principal: la plataforma toma la
    /// inclinación del plano que une el eje con la polilínea (regla propia, «Sólo en DX» de el programa de referencia sin observar).
    /// </summary>
    public static class JunctionSection
    {
        public const string NotThreeD = "La polilínea de referencia debe de encontrarse en 3D";
        public const string NoGrade = "El segmento debe de contener un fichero de rasante para poder generar la sección";
        public const string NoCrossing = "La polilínea de referencia no corta con el eje de la bocina";

        /// <summary>
        /// Sección tipo de la bocina: en el abanico izquierdo, carril a la derecha y arcén exterior a la izquierda con taludes solo a la izquierda; en el derecho, al revés.
        /// Sin firme (espesor 0: el pie del talud es el borde de la plataforma).
        /// </summary>
        public static TypicalSection Default(bool leftFan, double laneWidth = 2.5, double shoulderWidth = 1.5)
        {
            if (!(laneWidth > 0) || !(shoulderWidth > 0)) throw new ArgumentException("Las anchuras del carril y del arcén deben ser positivas.");
            var s = new TypicalSection { FirmThickness = 0, SubgradePercent = 0, SlopeSides = leftFan ? SlopeSide.Left : SlopeSide.Right };
            var lane = new PlatformVector { Kind = PlatformKind.Lane, Dx = laneWidth, SlopePercent = -2, Superelevated = true };
            var shoulder = new PlatformVector { Kind = PlatformKind.Shoulder, Dx = shoulderWidth, SlopePercent = -2, Superelevated = true };
            if (leftFan) { s.Right.Add(lane); s.Left.Add(shoulder); }
            else { s.Left.Add(lane); s.Right.Add(shoulder); }
            return s;
        }

        /// <summary>¿La polilínea está en 3D? (vértices con cota y no todas a cero).</summary>
        public static bool IsThreeD(IList<double[]> poly)
        {
            return poly != null && poly.Count >= 2 && poly.All(v => v != null && v.Length >= 3 && !double.IsNaN(v[2])) && poly.Any(v => Math.Abs(v[2]) > 1e-9);
        }

        /// <summary>
        /// Peralte de la bocina (una fila por <paramref name="step"/> metros más el final): el plano que une la rasante del eje con el punto de la polilínea de referencia que corta la
        /// normal al eje (la intersección más cercana, a cualquier lado, hasta <paramref name="reach"/> m); inclinación t (% creciente hacia la derecha), izquierda = −t y derecha = +t.
        /// Los PK donde la normal no corta la polilínea repiten el último valor (o el siguiente).
        /// </summary>
        /// <exception cref="ArgumentException">Sin rasante, polilínea no 3D o que no corta con el eje.</exception>
        public static PerDocument Superelevation(PlanAxis axis, GradeLine grade, IList<double[]> reference, double step = 1, double reach = 100)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje de la bocina no tiene elementos.");
            if (grade == null || grade.Vertices.Count == 0) throw new ArgumentException(NoGrade + ".");
            if (!IsThreeD(reference)) throw new ArgumentException(NotThreeD + ".");
            if (!(step > 0) || !(reach > 0)) throw new ArgumentException("El paso y el alcance deben ser positivos.");
            var pks = new List<double>();
            for (double s = axis.StartPk; s < axis.EndPk - 1e-9; s += step) pks.Add(s);
            pks.Add(axis.EndPk);
            var raw = new double?[pks.Count];
            for (int k = 0; k < pks.Count; k++)
            {
                double pk = pks[k];
                var p = AxisQuery.PointAt(axis, pk);
                double a = AxisMath.GonToRad(p.Azimuth), nx = Math.Cos(a), ny = -Math.Sin(a);
                double ax = p.X - reach * nx, ay = p.Y - reach * ny, bx = p.X + reach * nx, by = p.Y + reach * ny;
                double bestOff = double.NaN, bestZ = 0;
                for (int i = 0; i + 1 < reference.Count; i++)
                {
                    double cx = reference[i][0], cy = reference[i][1], dx = reference[i + 1][0], dy = reference[i + 1][1];
                    double rx = bx - ax, ry = by - ay, sx = dx - cx, sy = dy - cy;
                    double den = rx * sy - ry * sx;
                    if (Math.Abs(den) < 1e-12) continue;
                    double t = ((cx - ax) * sy - (cy - ay) * sx) / den, u = ((cx - ax) * ry - (cy - ay) * rx) / den;
                    if (t < 0 || t > 1 || u < 0 || u > 1) continue;
                    double off = -reach + t * 2 * reach;
                    if (Math.Abs(off) < 1e-3) continue;
                    if (double.IsNaN(bestOff) || Math.Abs(off) < Math.Abs(bestOff)) { bestOff = off; bestZ = reference[i][2] + u * (reference[i + 1][2] - reference[i][2]); }
                }
                if (double.IsNaN(bestOff)) continue;
                double zAxis = GradeQuery.ElevationAt(grade, Math.Min(Math.Max(pk, grade.StartPk), grade.EndPk));
                raw[k] = 100 * (bestZ - zAxis) / bestOff;
            }
            if (raw.All(v => !v.HasValue)) throw new ArgumentException(NoCrossing + ".");
            // rellena los huecos con el valor anterior (o el siguiente si es el principio)
            for (int k = 0; k < raw.Length; k++) if (!raw[k].HasValue) { int j = k - 1; while (j >= 0 && !raw[j].HasValue) j--; if (j >= 0) raw[k] = raw[j]; }
            for (int k = raw.Length - 1; k >= 0; k--) if (!raw[k].HasValue) { int j = k + 1; while (j < raw.Length && !raw[j].HasValue) j++; raw[k] = raw[j]; }
            var doc = new PerDocument { FileName = "" };
            for (int k = 0; k < pks.Count; k++) doc.Rows.Add(new PerRow { Pk = pks[k], Left = -raw[k].Value + 0.0, Right = raw[k].Value + 0.0 });
            return doc;
        }

        /// <summary>Escribe el <c>.ITSEC</c> y el <c>.PER</c> junto al segmento y los incorpora a él.</summary>
        public static RoadSegment Save(string segmentPath, TypicalSection section, PerDocument per)
        {
            if (section == null) throw new ArgumentException("Falta la sección.");
            section.Validate();
            string full = Path.GetFullPath(segmentPath);
            string folder = Path.GetDirectoryName(full), name = Path.GetFileNameWithoutExtension(full);
            string itsec = Path.Combine(folder, name + ".ITSEC");
            SectionFile.Write(itsec, section);
            var seg = JunctionSegment.SetComponent(full, SegmentComponentKind.Seccion, itsec);
            if (per != null)
            {
                string perPath = Path.Combine(folder, name + ".PER");
                PerFile.Write(per, perPath, true);
                seg = JunctionSegment.SetComponent(full, SegmentComponentKind.Peraltes, perPath);
            }
            return seg;
        }
    }
}
