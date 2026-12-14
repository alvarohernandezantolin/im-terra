using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Listados de texto de un eje en planta (spec 006a, RF-6). Números con punto decimal y 3 decimales (azimut con 4).</summary>
    public static class AxisReport
    {
        /// <summary>Número máximo de puntos de un listado por intervalo (evita listados de millones de líneas).</summary>
        public const int MaxPoints = 200000;

        static string F(double v, int dec) { return v.ToString("F" + dec, CultureInfo.InvariantCulture); }

        /// <summary>Cabecera del eje y una línea por elemento: tipo, PK inicial y final, longitud, azimut inicial y final, radio y coordenadas iniciales.</summary>
        public static string Elements(PlanAxis axis)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            var sb = new StringBuilder();
            sb.Append("Eje ").Append(axis.Name).Append(" · categoría ").Append(axis.Category).Append(" · velocidad ").Append(F(axis.Speed, 0))
              .Append(" km/h · PK ").Append(F(axis.StartPk, 3)).Append(" a ").Append(F(axis.EndPk, 3)).Append(" · longitud ").Append(F(axis.Length, 3)).Append(" m\r\n");
            sb.Append("  Nº  Tipo    PK inicial     PK final   Longitud  Azimut ini  Azimut fin        Radio           X ini           Y ini           Parámetro A\r\n");
            for (int i = 0; i < axis.Elements.Count; i++)
            {
                var e = axis.Elements[i];
                sb.Append(Pad((i + 1).ToString(CultureInfo.InvariantCulture), 4)).Append("  ").Append(e.Kind == AxisKind.Line ? "Recta" : e.Kind == AxisKind.Arc ? "Arco " : "Clot.").Append(' ')
                  .Append(Pad(F(e.Pk, 3), 11)).Append(Pad(F(e.EndPk, 3), 13)).Append(Pad(F(e.Length, 3), 11))
                  .Append(Pad(F(e.Azimuth, 4), 12)).Append(Pad(F(e.EndAzimuth, 4), 12))
                  .Append(Pad(e.Kind == AxisKind.Line ? "-" : F(e.Radius, 3), 13)).Append(Pad(F(e.X, 3), 16)).Append(Pad(F(e.Y, 3), 16))
                  .Append(Pad(e.Kind == AxisKind.Clothoid ? F(e.ClothoidA, 3) + (e.IsBetweenRadii ? " (entre radios " + F(e.Entering ? e.Radius2 : e.Radius, 3) + " y " + F(e.Entering ? e.Radius : e.Radius2, 3) + ")" : e.Entering ? " (entrada)" : " (salida)") : "-", 22)).Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>
        /// Puntos del eje entre dos PK: el inicial, uno cada <paramref name="step"/> m, los inicios de elemento intermedios y el final.
        /// Columnas PK, X, Y, azimut (gon), radio y, en los inicios de elemento, el punto singular (TS: recta → clotoide; SC: clotoide → arco; CS: arco → clotoide; ST: clotoide → recta).
        /// </summary>
        public static string Points(PlanAxis axis, double pk1, double pk2, double step)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            if (!(step > 0)) throw new ArgumentException("el intervalo debe ser positivo");
            if (double.IsNaN(pk1) || double.IsNaN(pk2) || double.IsInfinity(pk1) || double.IsInfinity(pk2)) throw new ArgumentException("PK no finito");
            if (pk2 < pk1) { double t = pk1; pk1 = pk2; pk2 = t; }
            if (pk1 < axis.StartPk - 1e-9 || pk2 > axis.EndPk + 1e-9)
                throw new ArgumentException("el intervalo [" + F(pk1, 3) + ", " + F(pk2, 3) + "] sale del eje [" + F(axis.StartPk, 3) + ", " + F(axis.EndPk, 3) + "]");
            if ((pk2 - pk1) / step > MaxPoints) throw new ArgumentException("demasiados puntos (máximo " + MaxPoints + "): aumente el intervalo");
            var pks = new SortedSet<double>();
            int n = (int)Math.Floor((pk2 - pk1) / step + 1e-9);
            for (int i = 0; i <= n; i++) pks.Add(pk1 + i * step);
            pks.Add(pk1); pks.Add(pk2);
            foreach (var e in axis.Elements) if (e.Pk > pk1 + 1e-9 && e.Pk < pk2 - 1e-9) pks.Add(e.Pk);
            var sb = new StringBuilder();
            sb.Append("          PK              X              Y   Azimut (gon)          Radio  Punto\r\n");
            foreach (double pk in pks)
            {
                var p = AxisQuery.PointAt(axis, Math.Min(Math.Max(pk, axis.StartPk), axis.EndPk));
                sb.Append(Pad(F(pk, 3), 12)).Append(Pad(F(p.X, 3), 15)).Append(Pad(F(p.Y, 3), 15)).Append(Pad(F(p.Azimuth, 4), 15))
                  .Append(Pad(p.Radius == 0 ? "-" : F(p.Radius, 3), 15)).Append("  ").Append(SingularLabel(axis, pk)).Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>Punto singular en el PK si es el inicio de un elemento entre una recta, una clotoide o un arco ("" si no).</summary>
        static string SingularLabel(PlanAxis axis, double pk)
        {
            for (int i = 1; i < axis.Elements.Count; i++)
            {
                var a = axis.Elements[i - 1]; var b = axis.Elements[i];
                if (Math.Abs(b.Pk - pk) > 1e-9) continue;
                if (a.Kind == AxisKind.Line && b.Kind == AxisKind.Clothoid && b.Entering) return "TS";
                if (a.Kind == AxisKind.Clothoid && a.Entering && b.Kind == AxisKind.Arc) return "SC";
                if (a.Kind == AxisKind.Arc && b.Kind == AxisKind.Clothoid && !b.Entering) return "CS";
                if (a.Kind == AxisKind.Clothoid && a.Entering && b.Kind == AxisKind.Clothoid && !b.Entering) return "SC=CS";
                if (a.Kind == AxisKind.Clothoid && !a.Entering && b.Kind == AxisKind.Line) return "ST";
            }
            return "";
        }

        /// <summary>Listado de las alineaciones tipadas del eje: número, tipo, radio, A1, A2, puntos y retranqueo (o punto de paso y distancia).</summary>
        public static string Alignments(PlanAxis axis)
        {
            if (axis == null || axis.Alignments.Count == 0) throw new ArgumentException("el eje no tiene alineaciones");
            var sb = new StringBuilder();
            sb.Append("Alineaciones del eje ").Append(axis.Name).Append(": ").Append(axis.Alignments.Count).Append("\r\n");
            sb.Append("  Nº  Tipo         Radio         A1         A2          X1            Y1            X2            Y2   Retranqueo/Distancia\r\n");
            for (int i = 0; i < axis.Alignments.Count; i++)
            {
                var a = axis.Alignments[i];
                string tipo = a.Kind == AlignmentKind.Fixed ? (a.Radius == 0 ? "Fija recta" : "Fija 2P1R") : a.Kind == AlignmentKind.Rotating ? "Giratoria" : a.Kind == AlignmentKind.Mobile ? "Móvil" : "Desconocida";
                sb.Append(Pad((i + 1).ToString(CultureInfo.InvariantCulture), 4)).Append("  ").Append(tipo.PadRight(12));
                if (a.Kind == AlignmentKind.Unknown) { sb.Append(" ").Append(a.RawLine).Append("\r\n"); continue; }
                bool pt = a.Kind != AlignmentKind.Mobile, two = a.Kind == AlignmentKind.Fixed;
                sb.Append(Pad(a.Radius == 0 ? "-" : F(a.Radius, 3), 10)).Append(Pad(F(a.A1, 3), 11)).Append(Pad(F(a.A2, 3), 11))
                  .Append(Pad(pt ? F(a.X1, 3) : "-", 14)).Append(Pad(pt ? F(a.Y1, 3) : "-", 14)).Append(Pad(two ? F(a.X2, 3) : "-", 14)).Append(Pad(two ? F(a.Y2, 3) : "-", 14))
                  .Append(Pad(a.Kind == AlignmentKind.Mobile ? "-" : F(a.Offset, 3), 12)).Append("\r\n");
            }
            return sb.ToString();
        }

        static string Pad(string s, int w) { return s.Length >= w ? s : new string(' ', w - s.Length) + s; }
    }
}
