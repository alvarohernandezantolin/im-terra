using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Bloque de desmonte (D) o de terraplén (T) del diagrama de bloques rectangulares (spec 044, RF-2).</summary>
    public sealed class MassBlock
    {
        /// <summary>D1, T1, T2… (numerados por tipo en el orden de la traza).</summary>
        public string Name;
        public bool IsCut;
        public double PkStart, PkEnd;
        /// <summary>Volumen del bloque (m³, positivo): suma de los tramos con su signo.</summary>
        public double Volume;
        /// <summary>Volumen que todavía no se ha movido (m³).</summary>
        public double Remaining;
        public double Width { get { return PkEnd - PkStart; } }
        public double Center { get { return (PkStart + PkEnd) / 2; } }
        /// <summary>Alto del rectángulo: volumen ÷ ancho, positivo en desmonte y negativo en terraplén.</summary>
        public double Height { get { return Width <= 0 ? 0 : (IsCut ? Volume : -Volume) / Width; } }
        /// <summary>Texto del bloque: «D1-1174 m3».</summary>
        public string Label { get { return LabelOf(Volume); } }

        /// <summary>Texto del bloque con un volumen dado: el entero **truncado** (el programa de referencia escribe 4 950,8 como «T1-4950 m3» y 1 174,7 como «D1-1174 m3»).</summary>
        public string LabelOf(double volume) { return Name + "-" + Math.Truncate(volume + 1e-9).ToString(System.Globalization.CultureInfo.InvariantCulture) + " m3"; }
    }

    /// <summary>Agrupa los tramos en bloques de signo constante como el diagrama de el programa de referencia (spec 044, RF-2) [APP §60, Ejemplo03].</summary>
    public static class MassBlocks
    {
        /// <summary>
        /// Cada bloque <b>acaba en el último perfil de su signo</b> y el siguiente empieza ahí; los perfiles de volumen neto cero se unen al bloque
        /// que sigue y los del final al último; el primero empieza en el P.K. del primer tramo (el segundo perfil). El volumen de un bloque es la suma
        /// del neto de sus tramos. Con Ejemplo03: T1 de 5 a 185, D1 de 185 a 320 y T2 de 320 a 421,096.
        /// </summary>
        public static List<MassBlock> Build(IList<MassStretch> stretches, double zeroTolerance = 1e-9)
        {
            var res = new List<MassBlock>();
            if (stretches == null || stretches.Count == 0) return res;
            MassBlock cur = null;
            double start = stretches[0].Pk;
            int nd = 0, nt = 0;
            double lastSigned = 0;
            foreach (var s in stretches)
            {
                double net = s.Net;
                if (Math.Abs(net) <= zeroTolerance) { if (cur != null) cur.Volume += net; continue; }
                bool cut = net > 0;
                if (cur == null || cur.IsCut != cut)
                {
                    if (cur != null) { cur.PkEnd = lastSigned; start = cur.PkEnd; }
                    cur = new MassBlock { IsCut = cut, PkStart = start, Name = (cut ? "D" : "T") + (cut ? ++nd : ++nt) };
                    res.Add(cur);
                }
                cur.Volume += net;
                lastSigned = s.Pk;
            }
            if (cur != null) cur.PkEnd = stretches[stretches.Count - 1].Pk;
            foreach (var b in res) { b.Volume = Math.Abs(b.Volume); b.Remaining = b.Volume; }
            return res;
        }
    }
}
