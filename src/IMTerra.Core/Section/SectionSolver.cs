using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Cálculo de la sección de proyecto de un PK (spec 007, RF-3 a RF-6).</summary>
    public static class SectionSolver
    {
        /// <summary>
        /// Sección de proyecto en un PK: plataforma desde la cota de rasante <paramref name="z0"/>, subrasante, pie de firme y taludes hasta el terreno.
        /// </summary>
        /// <param name="leftPercent">Pendiente de los vectores peraltables a la izquierda (% hacia fuera; −2 = baja un 2 %).</param>
        /// <param name="rightPercent">Ídem a la derecha.</param>
        /// <param name="leftWidening">Sobreancho a la izquierda (se suma al carril).</param>
        /// <param name="rightWidening">Ídem a la derecha.</param>
        /// <param name="terrain">Transversal del terreno (desplazamiento, cota) de izquierda a derecha.</param>
        /// <param name="subgradeLevel">true = nivel de la subrasante (terreno modificado «Tierra»): el firme en vez de la plataforma.</param>
        public static ProjectSection Solve(TypicalSection section, double pk, double z0, double leftPercent, double rightPercent,
            double leftWidening, double rightWidening, IList<TraPoint> terrain, bool subgradeLevel)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>Lista de PK de una sección de proyecto (spec 007, RF-7).</summary>
    public static class SectionPks
    {
        /// <summary>PK de cada múltiplo del intervalo, los inicios de elemento del eje y el final (sin repetidos).</summary>
        public static List<double> Build(PlanAxis axis, double interval)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("el eje no tiene elementos");
            if (!(interval > 0)) throw new ArgumentException("el intervalo debe ser positivo");
            double a = axis.StartPk, b = axis.EndPk;
            if ((b - a) / interval > 200000) throw new ArgumentException("demasiadas secciones: aumente el intervalo");
            var all = new List<double> { a, b };
            for (double pk = Math.Ceiling(a / interval - 1e-9) * interval; pk <= b + 1e-9; pk += interval) all.Add(pk);
            foreach (var e in axis.Elements) all.Add(e.Pk);
            all.Sort();
            var res = new List<double>();
            foreach (double pk in all)
            {
                if (pk < a - 1e-9 || pk > b + 1e-9) continue;
                if (res.Count > 0 && pk - res[res.Count - 1] < 1e-6) continue;
                res.Add(Math.Min(Math.Max(pk, a), b));
            }
            return res;
        }
    }
}
