using System;

namespace IMTerra.Core
{
    /// <summary>Método de cálculo de la cubicación entre dos superficies.</summary>
    public enum VolumeMethod
    {
        /// <summary>Por mallas, como el programa de referencia: celdas de cuatro nodos con la cota media.</summary>
        Grid = 0,
        /// <summary>Integral exacta de la diferencia entre dos triangulaciones.</summary>
        ExactTin = 1
    }

    /// <summary>Error de la cubicación (entradas no válidas, sin zona común, cancelación...). El mensaje va en castellano.</summary>
    public sealed class VolumeException : Exception
    {
        /// <summary>Verdadero si el cálculo se interrumpió a petición del usuario (no hay resultado parcial).</summary>
        public bool Cancelled { get; }

        public VolumeException(string message) : base(message) { }

        public VolumeException(string message, bool cancelled) : base(message) { Cancelled = cancelled; }
    }

    /// <summary>Parámetros de la cubicación entre dos superficies.</summary>
    public sealed class VolumeOptions
    {
        /// <summary>Número máximo de celdas que se aceptan en un cálculo (protege el tiempo, no la memoria).</summary>
        public const long MaxCells = 200000000L;

        public VolumeMethod Method = VolumeMethod.Grid;

        /// <summary>
        /// Dimensión de celda (m). NaN = sin indicar: se usa la de las mallas si las dos tienen la misma cuadrícula;
        /// en otro caso hay que indicarla.
        /// </summary>
        public double CellSize = double.NaN;

        /// <summary>Diferencia mínima de cotas (m): por debajo, la celda cuenta como «sin volumen».</summary>
        public double MinDifference = 0.010;

        /// <summary>Lanza <see cref="VolumeException"/> si algún valor no es admisible.</summary>
        public void Validate()
        {
            if (!double.IsNaN(CellSize) && (double.IsInfinity(CellSize) || CellSize <= 0))
                throw new VolumeException("La dimensión de celda debe ser un número mayor que 0.");
            if (double.IsNaN(MinDifference) || double.IsInfinity(MinDifference) || MinDifference < 0)
                throw new VolumeException("La diferencia mínima de cotas debe ser un número mayor o igual que 0.");
        }
    }
}
