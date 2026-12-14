using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Anchura de un vector de la plataforma en un PK (spec 038, RF-7): en planta (horizontal) y desarrollada (a lo largo del vector, a la rasante).</summary>
    public sealed class PlatformWidth
    {
        /// <summary>Nombre del vector: tipo, lado y orden («Carril izq. 1»).</summary>
        public string Name;
        public PlatformKind Kind;
        /// <summary>−1 izquierda, +1 derecha.</summary>
        public int Side;
        public double Plan, Developed;
    }

    /// <summary>Medición de los vectores de la plataforma de un perfil de proyecto (spec 038, RF-7).</summary>
    public static class PlatformMeasure
    {
        /// <summary>Anchuras de los vectores de la plataforma, de izquierda a derecha.</summary>
        public static List<PlatformWidth> Widths(ProjectProfile p)
        {
            var res = new List<PlatformWidth>();
            for (int i = 0; i < p.StretchCount; i++)
            {
                var k = p.Kinds[i];
                if (k != StretchKind.Lane && k != StretchKind.Shoulder && k != StretchKind.Verge) continue;
                var a = p.Vertices[i]; var b = p.Vertices[i + 1];
                int side = (a.X + b.X) / 2 < 0 ? -1 : 1;
                double dx = b.X - a.X, dz = b.ZTop - a.ZTop;
                res.Add(new PlatformWidth { Kind = k == StretchKind.Lane ? PlatformKind.Lane : k == StretchKind.Shoulder ? PlatformKind.Shoulder : PlatformKind.Verge, Side = side, Plan = dx, Developed = Math.Sqrt(dx * dx + dz * dz) });
            }
            // nombres: orden de los vectores del eje hacia fuera en cada lado (a la izquierda la lista está de fuera hacia dentro)
            foreach (int side in new[] { -1, 1 })
                foreach (PlatformKind kind in new[] { PlatformKind.Lane, PlatformKind.Shoulder, PlatformKind.Verge })
                {
                    var same = res.Where(w => w.Side == side && w.Kind == kind).ToList();
                    if (side < 0) same.Reverse();
                    for (int j = 0; j < same.Count; j++) same[j].Name = KindName(kind) + (side < 0 ? " izq. " : " der. ") + (j + 1);
                }
            return res;
        }

        public static string KindName(PlatformKind k) { return k == PlatformKind.Lane ? "Carril" : k == PlatformKind.Shoulder ? "Arcén" : "Berma"; }
    }
}
