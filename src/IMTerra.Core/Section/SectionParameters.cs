using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Peralte y sobreancho por PK y lado (spec 007, RF-2): bombeo fijo o los .PER y .SOB de el programa de referencia interpolados linealmente.</summary>
    public sealed class SectionParameters
    {
        /// <summary>Peralte de el programa de referencia (null = bombeo fijo).</summary>
        public PerDocument Per;
        /// <summary>Sobreancho de el programa de referencia (null = sin sobreancho).</summary>
        public SobDocument Sob;
        /// <summary>Pendiente de los vectores peraltables sin .PER (%, hacia fuera).</summary>
        public double Bombeo = -2;

        /// <summary>Pendiente de los vectores peraltables a la izquierda en el PK (%, hacia fuera; −2 baja un 2 %).</summary>
        public double LeftPercent(double pk)
        {
            if (Per == null || Per.Rows.Count == 0) return Bombeo;
            if (pk > Per.Rows[Per.Rows.Count - 1].Pk + 1e-9) return 0; // pasado el último PK del .PER, el programa de referencia deja la plataforma plana
            return Interp(Per.Rows.Count, i => Per.Rows[i].Pk, i => Per.Rows[i].Left, pk);
        }

        public double RightPercent(double pk)
        {
            if (Per == null || Per.Rows.Count == 0) return Bombeo;
            if (pk > Per.Rows[Per.Rows.Count - 1].Pk + 1e-9) return 0;
            return Interp(Per.Rows.Count, i => Per.Rows[i].Pk, i => Per.Rows[i].Right, pk);
        }

        /// <summary>Sobreancho a la izquierda en el PK (m).</summary>
        public double LeftWidening(double pk)
        {
            if (Sob == null || Sob.Rows.Count == 0) return 0;
            return Interp(Sob.Rows.Count, i => Sob.Rows[i].Pk, i => Sob.Rows[i].Left, pk);
        }

        public double RightWidening(double pk)
        {
            if (Sob == null || Sob.Rows.Count == 0) return 0;
            return Interp(Sob.Rows.Count, i => Sob.Rows[i].Pk, i => Sob.Rows[i].Right, pk);
        }

        /// <summary>Interpolación lineal por PK sobre filas ordenadas; fuera del rango toma el valor del extremo.</summary>
        static double Interp(int n, Func<int, double> pkAt, Func<int, double> valAt, double pk)
        {
            if (pk <= pkAt(0)) return valAt(0);
            if (pk >= pkAt(n - 1)) return valAt(n - 1);
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (pkAt(mid) <= pk) lo = mid; else hi = mid;
            }
            double p0 = pkAt(lo), p1 = pkAt(hi);
            if (p1 - p0 < 1e-12) return valAt(hi);
            return valAt(lo) + (valAt(hi) - valAt(lo)) * (pk - p0) / (p1 - p0);
        }
    }
}
