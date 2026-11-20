namespace IMTerra.Core
{
    /// <summary>Clasificación de una celda: sin volumen, desmonte (la primera superficie por encima) o terraplén.</summary>
    public enum VolumeClass
    {
        None = 0,
        Cut = 1,
        Fill = 2
    }

    /// <summary>Una celda evaluada (para el detalle celda a celda y el mapa).</summary>
    public struct VolumeCell
    {
        /// <summary>Centro de la celda.</summary>
        public double X, Y;
        /// <summary>Cota media de la celda en la primera y en la segunda superficie.</summary>
        public double Z1, Z2;
        /// <summary>Diferencia de cotas (primera menos segunda, ya con la tierra vegetal si la hay).</summary>
        public double Delta;
        public VolumeClass Class;
        /// <summary>Volumen de la celda (positivo) y área.</summary>
        public double Volume, Area;
    }

    /// <summary>Resultado de la cubicación: los siete valores y los datos del cálculo.</summary>
    public sealed class VolumeResult
    {
        /// <summary>Volúmenes finales de desmonte y de terraplén (calculado × factor + inicial).</summary>
        public double Cut, Fill;
        /// <summary>Volúmenes calculados, antes de aplicar factores y volúmenes iniciales.</summary>
        public double CutRaw, FillRaw;
        public double TopsoilVolume;
        public double CutArea, FillArea, NoVolumeArea;

        /// <summary>Desmonte menos terraplén.</summary>
        public double Difference => Cut - Fill;

        public VolumeMethod Method;
        public double CellSize;
        /// <summary>Celdas evaluadas (con las cuatro cotas en las dos superficies).</summary>
        public long CellsEvaluated;
    }
}
